Shader "Amiri/VolumeSnow" {
 Properties {
  _MudMode("Cohesive earth",Float)=0
  _MudSoil("Original earth texture",2D)="gray"{}
  _MudGravel("Original stone texture",2D)="gray"{}
  _MudNormal("Original earth normal",2D)="gray"{}
 }
 SubShader{Tags{"Queue"="Transparent-15" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}Pass{
 Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Back Offset -1,-1
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 #include "VehicleLighting.hlsl"
 #include "WorldLighting.hlsl"
 TEXTURE2D(_MudSoil);SAMPLER(sampler_MudSoil);TEXTURE2D(_MudGravel);SAMPLER(sampler_MudGravel);TEXTURE2D(_MudNormal);SAMPLER(sampler_MudNormal);
 float _MudMode;
 struct A{float4 p:POSITION;float3 n:NORMAL;half4 c:COLOR;};struct V{float4 p:SV_POSITION;half3 n:TEXCOORD0;float3 world:TEXCOORD1;half fog:TEXCOORD2;half4 c:COLOR;};
 V vert(A i){V o;o.p=TransformObjectToHClip(i.p.xyz);o.n=TransformObjectToWorldNormal(i.n);o.world=TransformObjectToWorld(i.p.xyz);o.c=i.c;o.fog=ComputeFogFactor(o.p.z);return o;}
 half4 frag(V i):SV_Target{
  clip(i.c.a-.015);half3 n=normalize(i.n);
  half grain=frac(sin(dot(floor(i.world*9),float3(127.1,311.7,74.7)))*43758.5453);
  half3 col=i.c.rgb*(.91+.09*grain)*AmiriWorldLight(n);col+=i.c.rgb*AmiriHeadlamps(i.world,n);
  if(_MudMode>.5){
   float2 uv=i.world.xz*.88;
   half3 soil=SAMPLE_TEXTURE2D(_MudSoil,sampler_MudSoil,uv).rgb;
   half3 gravel=SAMPLE_TEXTURE2D(_MudGravel,sampler_MudGravel,uv*1.75).rgb;
   half2 grainN=SAMPLE_TEXTURE2D(_MudNormal,sampler_MudNormal,uv*1.25).rg*2-1;
   half rock=smoothstep(.68,.90,grain)*.27;
   half3 albedo=i.c.rgb*lerp(half3(.52,.56,.55),soil*1.24+half3(.23,.18,.12),.76);
   albedo=lerp(albedo,gravel*half3(.33,.30,.25),rock);
   n=normalize(n+half3(grainN.x*.15,0,grainN.y*.15));
   half3 view=normalize(_WorldSpaceCameraPos.xyz-i.world);
   half gloss=pow(saturate(dot(n,normalize(view+_AmiriLightDirection.xyz))),29);
   half fresnel=pow(1-saturate(dot(n,view)),5);
   col=albedo*AmiriWorldLight(n)+albedo*AmiriHeadlamps(i.world,n);
   col+=_AmiriShaftColor.rgb*gloss*.21+fresnel*half3(.055,.062,.065);
  }
  return half4(AmiriWorldFog(col,i.fog,i.world),i.c.a);
 }
 ENDHLSL
 }}
}
