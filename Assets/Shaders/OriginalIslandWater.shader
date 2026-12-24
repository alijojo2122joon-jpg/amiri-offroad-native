Shader "Amiri/OriginalIslandWater" {
 Properties {
   _Tint("Water color", Color)=(.122,.372,.478,.86)
   _Ripples("Original water ripples",2D)="gray" {}
   _SkyHorizon("Sky horizon",Color)=(.8,.87,.89,1)
   _SkyMid("Sky middle",Color)=(.6,.75,.86,1)
   _PhotoQuality("Ripple quality",Range(0,2))=1
 }
 SubShader {
 Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
 Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 Pass {
 Tags {"LightMode"="UniversalForward"}
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 TEXTURE2D(_Ripples); SAMPLER(sampler_Ripples);
 CBUFFER_START(UnityPerMaterial)
 half4 _Tint,_SkyHorizon,_SkyMid;half _PhotoQuality;
 CBUFFER_END
 struct A{float4 pos:POSITION;};
 struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;half fog:TEXCOORD1;};
 V vert(A i){V o;o.pos=TransformObjectToHClip(i.pos.xyz);o.world=TransformObjectToWorld(i.pos.xyz);o.fog=ComputeFogFactor(o.pos.z);return o;}
 half4 frag(V i):SV_Target {
   float2 q=i.world.xz*.045;float t=_Time.y;
   half2 a=SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,q+float2(t*.021,t*.013)).rg*2-1;
   half2 b=SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,q*1.93+float2(-t*.017,t*.024)).rg*2-1;
   half2 c=half2(0,0);
   if(_PhotoQuality>.5)c=SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,q*.31+float2(t*.006,-t*.004)).rg*2-1;
   half2 slope=(a+b*.55+c*.9)*.42;half3 n=normalize(half3(-slope.x,1,-slope.y));
   half3 view=normalize(_WorldSpaceCameraPos.xyz-i.world);Light sun=GetMainLight();
   half3 sky=lerp(_SkyHorizon.rgb,_SkyMid.rgb,.35)*.92;
   half fresnel=pow(1-saturate(dot(view,n)),4);
   half spec=pow(saturate(dot(normalize(view+sun.direction),n)),90)*.6;
   half3 base=_Tint.rgb*(.42+.58*saturate(dot(n,sun.direction)))*max(sun.color,half3(.19,.21,.26));
   half3 color=lerp(base,sky,fresnel*.85)+spec*sun.color;
   half alpha=lerp(_Tint.a,1,fresnel*.7);
   return half4(MixFog(color,i.fog),alpha);
 }
 ENDHLSL
 }
 }
}
