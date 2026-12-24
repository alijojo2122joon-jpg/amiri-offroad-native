Shader "Amiri/OriginalIslandWater" {
 Properties {
   _Tint("Water color", Color)=(.122,.372,.478,.86)
   _Ripples("Original water ripples",2D)="gray" {}
   _SkyHorizon("Sky horizon",Color)=(.8,.87,.89,1)
   _SkyMid("Sky middle",Color)=(.6,.75,.86,1)
   _PhotoQuality("Ripple quality",Range(0,2))=1
   _WaterRoughness("Weather ripple strength",Range(0,1))=0
   _CoastDepth("World coast signed depth",2D)="white" {}
   _CoastBounds("Depth origin and inverse extent",Vector)=(0,0,1,1)
   _CoastTexel("Depth pixel size",Vector)=(.001,.001,0,0)
   _CoastValid("Prebaked depth available",Float)=0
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
 TEXTURE2D(_CoastDepth); SAMPLER(sampler_CoastDepth);
 CBUFFER_START(UnityPerMaterial)
 half4 _Tint,_SkyHorizon,_SkyMid;half _PhotoQuality,_WaterRoughness,_CoastValid;
 float4 _CoastBounds,_CoastTexel;
 CBUFFER_END
 struct A{float4 pos:POSITION;};
 struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;half fog:TEXCOORD1;};
 V vert(A i){V o;o.pos=TransformObjectToHClip(i.pos.xyz);o.world=TransformObjectToWorld(i.pos.xyz);o.fog=ComputeFogFactor(o.pos.z);return o;}
 // One world-space depth sample, no camera buffers. Correct half-pixel
 // addressing aligns encoded values with the actual terrain-grid vertices.
 float CoastDepth(float2 world){
   if(_CoastValid<.5)return 26;
   float2 uv=(world-_CoastBounds.xy)*_CoastBounds.zw;
   float inside=step(0,uv.x)*step(uv.x,1)*step(0,uv.y)*step(uv.y,1);
   if(inside<.5)return 26;
   uv=uv*(1-_CoastTexel.xy)+.5*_CoastTexel.xy;
   return SAMPLE_TEXTURE2D(_CoastDepth,sampler_CoastDepth,uv).r*32-6;
 }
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
   float signedDepth=CoastDepth(i.world.xz),depth=max(0,signedDepth);
   half sandy=1-smoothstep(.22,3.8,depth);
   half shelf=1-smoothstep(2.2,15.0,depth);
   // Warm pale seabed seen through the shallows; vivid teal at a few metres,
   // progressively deeper blue outside the reef/shelf. Inland lakes remain
   // quieter and blue-green, not bright tropical ocean.
   half3 abyss=lerp(_Tint.rgb*.74,half3(.035,.145,.245),ocean);
   half3 shoal=lerp(half3(.16,.42,.46),half3(.055,.64,.65),ocean);
   half3 sandTint=lerp(half3(.38,.57,.53),half3(.60,.86,.75),ocean);
   half3 pigment=lerp(lerp(abyss,shoal,shelf),sandTint,sandy*.80);
   // Subtle projected sun ripples (existing normal texture only).
   half caustic=(1-smoothstep(.005,.040,abs(a.x-b.y)))*(1-smoothstep(.7,4.2,depth));
   half sunlit=saturate(max(_AmiriDirectLight.r,max(_AmiriDirectLight.g,_AmiriDirectLight.b)));
   pigment+=half3(.06,.085,.065)*caustic*sunlit*(.35+.65*ocean);
   half3 base=pigment*lerp(half3(.61,.68,.72),AmiriWorldLight(n),.78);
   half3 sky=lerp(_SkyHorizon.rgb,_SkyMid.rgb,saturate(nv*.7+.18));
   half3 color=lerp(base,sky*.67,fresnel*.86)+spec*_AmiriDirectLight.rgb;
   // Soft white waterline and incoming wave contours. The phase increases
   // with time, so crests travel toward shallower depth. Bilinear signed
   // depth and derivative-based widths prevent flickering at coastline distance.
   float aaDepth=clamp(fwidth(signedDepth)*.24,.045,.30);
   half shoreline=1-smoothstep(.12-aaDepth,.42+aaDepth,abs(signedDepth));
   float phase=frac(depth*.64+t*(.24+_WaterRoughness*.12)+a.x*2.7+b.y*1.1);
   float crestWidth=clamp(.055+aaDepth*.28,.055,.15);
   half crest=1-smoothstep(crestWidth*.35,crestWidth,abs(phase-.50));
   half foamRange=(1-smoothstep(1.0,4.8,depth))*smoothstep(-.40,-.05,signedDepth);
   half lace=smoothstep(.028,.070,abs(a.x-b.y)+abs(a.y+b.x)*.40);
   half foam=saturate(shoreline*.64+crest*foamRange*(.36+lace*.46));
   foam*=lerp(.19,.92,ocean)*smoothstep(0,.5,_CoastValid);
   half3 foamColor=lerp(half3(.65,.78,.79),half3(.94,.97,.92),sunlit);
   color=lerp(color,foamColor*lerp(.45,1,sunlit),foam);
   // Let the actual terrain show through clear shallow water; deeper
   // water is opaque so the bottom never appears in the open ocean.
   half alpha=lerp(.49,.975,smoothstep(.15,8.5,depth));
   alpha=lerp(alpha,1,saturate(fresnel*.69+foam*.66));
   if(_CoastValid<.5)alpha=lerp(max(.90,_Tint.a),1,fresnel*.40);
   return half4(AmiriWorldFog(color,i.fog,i.world),alpha);
 }
 ENDHLSL
 }
 }
}
