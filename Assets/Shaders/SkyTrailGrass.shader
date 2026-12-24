Shader "Amiri/SkyTrailGrass" {
 SubShader {
 Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+5"}
 Cull Off ZWrite On
 Pass {
 Tags{"LightMode"="UniversalForward"} HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "WorldLighting.hlsl"
 struct A{float4 pos:POSITION;half3 n:NORMAL;half4 color:COLOR;};
 struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;half3 n:TEXCOORD1;half4 color:COLOR;half fog:TEXCOORD2;};
 V vert(A i){
  V o;float3 p=TransformObjectToWorld(i.pos.xyz);
  // Only tips sway. Roots stay exactly on the sampled terrain.
  float wind=sin(p.x*.8+p.z*.55+_Time.y*1.7)*.024;
  p.xz+=float2(wind,wind*.67)*i.color.a;
  o.world=p;o.pos=TransformWorldToHClip(p);o.n=TransformObjectToWorldNormal(i.n);o.color=i.color;o.fog=ComputeFogFactor(o.pos.z);return o;
 }
 half4 frag(V i):SV_Target{
  half3 n=normalize(i.n);half3 col=i.color.rgb*AmiriWorldLight(n);
  col+=i.color.rgb*_AmiriDirectLight.rgb*i.color.a*.18;
  return half4(AmiriWorldFog(col,i.fog,i.world),1);
 }
 ENDHLSL
 }
 }
}
