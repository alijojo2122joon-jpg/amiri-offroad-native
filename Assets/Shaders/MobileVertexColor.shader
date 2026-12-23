Shader "Amiri/MobileVertexColor" {
 Properties { _Tint("Tint", Color)=(1,1,1,1) _Detail("Surface detail",2D)="gray" {} }
 SubShader { Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"} Pass {
  Tags {"LightMode"="UniversalForward"}
  HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #pragma multi_compile_fog
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  struct A {float4 pos:POSITION;float3 normal:NORMAL;float4 color:COLOR;};
  struct V {float4 pos:SV_POSITION;half4 color:COLOR;half3 norm:TEXCOORD0;half fog:TEXCOORD1;float2 world:TEXCOORD2;};
  TEXTURE2D(_Detail); SAMPLER(sampler_Detail);
  CBUFFER_START(UnityPerMaterial) half4 _Tint; CBUFFER_END
  V vert(A i){V o;o.pos=TransformObjectToHClip(i.pos.xyz);o.norm=TransformObjectToWorldNormal(i.normal);o.color=i.color;o.world=TransformObjectToWorld(i.pos.xyz).xz;o.fog=ComputeFogFactor(o.pos.z);return o;}
  half4 frag(V i):SV_Target{half l=0.58+0.42*saturate(dot(normalize(i.norm),normalize(half3(.35,.85,.3))));half detail=SAMPLE_TEXTURE2D(_Detail,sampler_Detail,i.world*.19).r;half fine=lerp(.83,1.15,detail);return half4(MixFog(i.color.rgb*_Tint.rgb*l*fine,i.fog),1);}
  ENDHLSL
 }}
 Fallback "Unlit/Color"
}
