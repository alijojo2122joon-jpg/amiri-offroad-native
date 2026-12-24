Shader "Amiri/VolumeSnow" {
 SubShader{Tags{"Queue"="Transparent-15" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}Pass{
 Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Back Offset -1,-1
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 #include "VehicleLighting.hlsl"
 struct A{float4 p:POSITION;float3 n:NORMAL;half4 c:COLOR;};struct V{float4 p:SV_POSITION;half3 n:TEXCOORD0;float3 world:TEXCOORD1;half fog:TEXCOORD2;half4 c:COLOR;};
 V vert(A i){V o;o.p=TransformObjectToHClip(i.p.xyz);o.n=TransformObjectToWorldNormal(i.n);o.world=TransformObjectToWorld(i.p.xyz);o.c=i.c;o.fog=ComputeFogFactor(o.p.z);return o;}
 half4 frag(V i):SV_Target{
  clip(i.c.a-.015);half3 n=normalize(i.n);Light sun=GetMainLight();half l=.43+.57*saturate(dot(n,sun.direction));
  half grain=frac(sin(dot(floor(i.world*9),float3(127.1,311.7,74.7)))*43758.5453);
  half3 col=i.c.rgb*(.91+.09*grain)*l*max(sun.color,half3(.22,.28,.39));col+=i.c.rgb*AmiriHeadlamps(i.world,n);
  return half4(MixFog(col,i.fog),i.c.a);
 }
 ENDHLSL
 }}
}
