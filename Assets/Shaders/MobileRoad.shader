Shader "Amiri/MobileRoad" {
 Properties { _Tint("Tint",Color)=(.45,.37,.25,1) _Detail("Surface detail",2D)="gray" {} _RoadDetail("Gravel amount",Range(0,1))=0 }
 SubShader { Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"} Pass {
  Tags {"LightMode"="UniversalForward"} HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #pragma multi_compile_fog
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  struct A {float4 pos:POSITION;float2 uv:TEXCOORD0;float3 normal:NORMAL;};
  struct V {float4 pos:SV_POSITION;half fog:TEXCOORD0;float2 world:TEXCOORD1;float2 uv:TEXCOORD2;half3 norm:TEXCOORD3;};
  TEXTURE2D(_Detail); SAMPLER(sampler_Detail);
  CBUFFER_START(UnityPerMaterial) half4 _Tint; half _RoadDetail; CBUFFER_END
  V vert(A i){V o;o.pos=TransformObjectToHClip(i.pos.xyz);o.world=TransformObjectToWorld(i.pos.xyz).xz;o.uv=i.uv;o.norm=TransformObjectToWorldNormal(i.normal);o.fog=ComputeFogFactor(o.pos.z);return o;}
  half4 frag(V i):SV_Target{
    half3 grain=SAMPLE_TEXTURE2D(_Detail,sampler_Detail,i.world*.72).rgb;
    half macro=SAMPLE_TEXTURE2D(_Detail,sampler_Detail,i.world*.075).g;
    // Two worn wheel strips, soft edges and a gravel shoulder; UVs run continuously along trail.
    half rut=1-smoothstep(.055,.12,min(abs(i.uv.x-.375),abs(i.uv.x-.625)));
    half shoulder=smoothstep(.38,.5,abs(i.uv.x-.5));
    half l=.71+.29*saturate(dot(normalize(i.norm),normalize(half3(-.42,.82,.32))));
    half factor=lerp(1,(lerp(.68,1.28,grain.b)*lerp(.88,1.12,macro))*(1-.14*rut+.08*shoulder)*l,_RoadDetail);
    return half4(MixFog(_Tint.rgb*factor,i.fog),_Tint.a);
  }
  ENDHLSL
 }}
}
