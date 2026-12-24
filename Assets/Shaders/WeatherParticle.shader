Shader "Amiri/WeatherParticle" {
 SubShader{Tags{"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}Pass{
 Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct A{float4 p:POSITION;float2 uv:TEXCOORD0;half4 c:COLOR;};struct V{float4 p:SV_POSITION;float2 uv:TEXCOORD0;half4 c:COLOR;float3 world:TEXCOORD1;};
 float4x4 _AmiriCarWorldToLocal;float _AmiriCabinClip;
 V vert(A i){V o;o.p=TransformObjectToHClip(i.p.xyz);o.world=TransformObjectToWorld(i.p.xyz);o.uv=i.uv;o.c=i.c;return o;}
 half4 frag(V i):SV_Target{
  if(_AmiriCabinClip>.5){
   float3 q=mul(_AmiriCarWorldToLocal,float4(i.world,1)).xyz;
   // Conservative exclusion around the original Cruiser's glass/roof volume.
   // World-space flakes remain visible outside; no particles inside the cabin.
   if(abs(q.x)<1.10&&q.y>.32&&q.y<2.04&&q.z>-2.25&&q.z<1.30)clip(-1);
  }
  half2 p=(i.uv-.5)*2;return half4(i.c.rgb,i.c.a*(1-smoothstep(.32,1,length(p))));}
 ENDHLSL
 }}
}
