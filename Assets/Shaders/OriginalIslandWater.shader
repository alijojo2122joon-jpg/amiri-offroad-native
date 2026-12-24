Shader "Amiri/OriginalIslandWater" {
 Properties {
   _Tint("Water color", Color)=(.122,.372,.478,.86)
   _Ripples("Original water ripples",2D)="gray" {}
   _SkyHorizon("Sky horizon",Color)=(.8,.87,.89,1)
   _SkyMid("Sky middle",Color)=(.6,.75,.86,1)
   _PhotoQuality("Ripple quality",Range(0,2))=1
   _WaterRoughness("Weather ripple strength",Range(0,1))=0
 }
 SubShader {
 Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
 Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 Pass {
 Tags {"LightMode"="UniversalForward"}
 HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "WorldLighting.hlsl"
 TEXTURE2D(_Ripples); SAMPLER(sampler_Ripples);
 CBUFFER_START(UnityPerMaterial)
 half4 _Tint,_SkyHorizon,_SkyMid;half _PhotoQuality,_WaterRoughness;
 CBUFFER_END
 struct A{float4 pos:POSITION;};
 struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;half fog:TEXCOORD1;};
 V vert(A i){V o;o.pos=TransformObjectToHClip(i.pos.xyz);o.world=TransformObjectToWorld(i.pos.xyz);o.fog=ComputeFogFactor(o.pos.z);return o;}
 half4 frag(V i):SV_Target {
   float2 q=i.world.xz*.045;float t=_Time.y;
   half2 a=SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,q+float2(t*.021,t*.013)).rg*2-1;
   half2 b=SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,q*1.93+float2(-t*.017,t*.024)).rg*2-1;
   half2 c=0,micro=0;
   if(_PhotoQuality>.5)c=SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,q*.31+float2(t*.006,-t*.004)).rg*2-1;
   float3 fromWater=_WorldSpaceCameraPos.xyz-i.world;
   float distanceToView=length(fromWater);
   half close=1-smoothstep(80,270,distanceToView);
   if(_PhotoQuality>1.5&&close>.01)micro=(SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,q*7.7+float2(t*.063,-t*.052)).rg*2-1)*close;
   // The original normal texture has only ~3.5% channel deviation;
   // restore visibly sloped wavelets without moving any shoreline geometry.
   half2 slope=(a*1.85+b*1.35+c*.94)*(1+_WaterRoughness*.58)+micro*.96;
   float3 n=normalize(float3(-slope.x,1,-slope.y));
   float3 view=fromWater/max(distanceToView,.001);
   half nv=saturate(dot(view,n));
   half fresnel=.022+.978*pow(1-nv,5);
   float3 h=normalize(view+_AmiriLightDirection.xyz+float3(.00001,.00001,.00001));
   float glossDot=saturate(dot(h,n));
   // Broad soft glow + fine, irregular glints. Derivative widening prevents
   // sub-pixel glitter flicker in the distance; the fine sample is high only.
   half broad=pow(glossDot,lerp(36,15,_WaterRoughness))*.10;
   float aa=min(.003,fwidth(glossDot)*1.5);
   half sparkle=smoothstep(.9965-aa,.9995+aa,glossDot)*(1-_WaterRoughness*.58);
   half spec=broad+sparkle*.85;
   half ocean=1-smoothstep(.1,2.50,abs(i.world.y));
   half3 deep=lerp(_Tint.rgb*.74,half3(.048,.205,.285),ocean*.76);
   half3 base=deep*lerp(half3(.64,.71,.76),AmiriWorldLight(n),.78);
   half3 sky=lerp(_SkyHorizon.rgb,_SkyMid.rgb,saturate(nv*.7+.18));
   // Dark teal body, stronger cool reflections at grazing angles, and sunlight
   // only from the same world direction and weather as the mountain highlights.
   half3 color=lerp(base,sky*.67,fresnel*.86)+spec*_AmiriDirectLight.rgb;
   half alpha=lerp(max(.90,_Tint.a),1,fresnel*.40);
   return half4(AmiriWorldFog(color,i.fog,i.world),alpha);
 }
 ENDHLSL
 }
 }
}
