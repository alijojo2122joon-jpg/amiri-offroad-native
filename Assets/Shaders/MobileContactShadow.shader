Shader "Amiri/MobileContactShadow" {
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent"} Pass {
  Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off Offset -1,-1
  HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  struct A {float4 pos:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;}; struct V{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half opacity:TEXCOORD1;};
  V vert(A i){V o;o.pos=TransformObjectToHClip(i.pos.xyz);o.uv=i.uv;o.opacity=i.color.a;return o;}
  half4 frag(V i):SV_Target{half2 p=(i.uv-.5)*2;half box=max(abs(p.x),abs(p.y));half a=(1-smoothstep(.45,1,box))*(1-smoothstep(.63,1.30,length(p)));return half4(.035,.045,.058,a*i.opacity);}
  ENDHLSL
 }}
}
