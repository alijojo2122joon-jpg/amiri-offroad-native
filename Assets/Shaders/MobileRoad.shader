Shader "Amiri/MobileRoad" {
 Properties { _Tint("Tint", Color)=(.45,.37,.25,1) }
 SubShader { Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"} Pass {
  Tags {"LightMode"="UniversalForward"} HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #pragma multi_compile_fog
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  struct A {float4 pos:POSITION;};struct V {float4 pos:SV_POSITION;half fog:TEXCOORD0;};
  CBUFFER_START(UnityPerMaterial) half4 _Tint; CBUFFER_END
  V vert(A i){V o;o.pos=TransformObjectToHClip(i.pos.xyz);o.fog=ComputeFogFactor(o.pos.z);return o;} half4 frag(V i):SV_Target{return half4(MixFog(_Tint.rgb,i.fog),_Tint.a);}
  ENDHLSL
 }}
}
