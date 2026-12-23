Shader "Amiri/MobileRoad" {
 Properties { _Tint("Tint", Color)=(.45,.37,.25,1) _Detail("Surface detail",2D)="gray" {} _RoadDetail("Gravel amount",Range(0,1))=0 }
 SubShader { Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"} Pass {
  Tags {"LightMode"="UniversalForward"} HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #pragma multi_compile_fog
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  struct A {float4 pos:POSITION;};struct V {float4 pos:SV_POSITION;half fog:TEXCOORD0;float2 world:TEXCOORD1;};
  TEXTURE2D(_Detail); SAMPLER(sampler_Detail);
  CBUFFER_START(UnityPerMaterial) half4 _Tint; half _RoadDetail; CBUFFER_END
  V vert(A i){V o;o.pos=TransformObjectToHClip(i.pos.xyz);o.world=TransformObjectToWorld(i.pos.xyz).xz;o.fog=ComputeFogFactor(o.pos.z);return o;} half4 frag(V i):SV_Target{half grit=SAMPLE_TEXTURE2D(_Detail,sampler_Detail,i.world*.33).r;half factor=lerp(1,lerp(.74,1.24,grit),_RoadDetail);return half4(MixFog(_Tint.rgb*factor,i.fog),_Tint.a);}
  ENDHLSL
 }}
}
