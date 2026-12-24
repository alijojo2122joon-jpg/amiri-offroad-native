Shader "Amiri/MobileContactShadow" {
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent"} Pass {
  Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off Offset -1,-1
  HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  struct A {float4 pos:POSITION;float2 uv:TEXCOORD0;}; struct V{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
  V vert(A i){V o;o.pos=TransformObjectToHClip(i.pos.xyz);o.uv=i.uv;return o;}
  half4 frag(V i):SV_Target{half2 p=(i.uv-.5)*2;half box=max(abs(p.x),abs(p.y));half a=(1-smoothstep(.48,1,box))*(1-smoothstep(.75,1.27,length(p)));return half4(.035,.045,.04,a*.62);}
  ENDHLSL
 }}
}
