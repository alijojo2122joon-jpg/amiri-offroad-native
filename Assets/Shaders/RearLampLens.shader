Shader "Amiri/RearLampLens" {
 Properties { _Color("Light colour",Color)=(1,.02,.01,1) }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
 Pass {
  Name "RearLens" Tags { "LightMode"="UniversalForward" }
  // A tiny depth-buffer bias avoids coplanar fighting, not a world-space shift.
  Cull Off ZWrite Off ZTest LEqual Offset -1, -1
  HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  CBUFFER_START(UnityPerMaterial)
  half4 _Color;
  CBUFFER_END
  struct Attributes {float4 positionOS:POSITION;};
  struct Varyings {float4 positionCS:SV_POSITION;};
  Varyings vert(Attributes i){Varyings o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);return o;}
  half4 frag(Varyings i):SV_Target {return half4(_Color.rgb,1);}
  ENDHLSL
 }
 }
}
