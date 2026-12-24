Shader "Amiri/MobileVertexColor" {
 Properties { _Tint("Tint", Color)=(1,1,1,1) _Detail("Packed grass, dirt and stone grain",2D)="gray" {} }
 SubShader { Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"} Pass {
  Tags {"LightMode"="UniversalForward"} HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #pragma multi_compile_fog
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  struct A {float4 pos:POSITION;float3 normal:NORMAL;float4 color:COLOR;};
  struct V {float4 pos:SV_POSITION;half4 color:COLOR;half3 norm:TEXCOORD0;half fog:TEXCOORD1;float2 world:TEXCOORD2;};
  TEXTURE2D(_Detail); SAMPLER(sampler_Detail);
  CBUFFER_START(UnityPerMaterial) half4 _Tint; CBUFFER_END
  V vert(A i){V o;o.pos=TransformObjectToHClip(i.pos.xyz);o.norm=TransformObjectToWorldNormal(i.normal);o.color=i.color;o.world=TransformObjectToWorld(i.pos.xyz).xz;o.fog=ComputeFogFactor(o.pos.z);return o;}
  half4 frag(V i):SV_Target{
    half3 n=normalize(i.norm);half l=.63+.37*saturate(dot(n,normalize(half3(-.42,.82,.32))));
    half3 fine=SAMPLE_TEXTURE2D(_Detail,sampler_Detail,i.world*.48).rgb;
    half3 broad=SAMPLE_TEXTURE2D(_Detail,sampler_Detail,i.world*.065).rgb;
    half grass=saturate((i.color.g-i.color.r)*6+.2);half stone=saturate((.87-n.y)*4);
    half grain=lerp(lerp(fine.g,fine.r,grass),fine.b,stone);
    half contrast=lerp(.79,1.22,grain)*lerp(.88,1.12,broad.g);
    half detail=lerp(1,contrast,i.color.a);
    return half4(MixFog(i.color.rgb*_Tint.rgb*l*detail,i.fog),1);
  }
  ENDHLSL
 }} Fallback "Unlit/Color"
}
