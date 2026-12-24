Shader "Amiri/MobileSky" {
 Properties { _Detail("Cloud noise",2D)="gray" {} _Tint("Tint",Color)=(1,1,1,1) }
 SubShader { Tags {"Queue"="Background" "RenderType"="Background" "RenderPipeline"="UniversalPipeline"} Pass {
  Cull Off ZWrite Off
  HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  struct A {float4 pos:POSITION;};struct V{float4 pos:SV_POSITION;float3 ray:TEXCOORD0;};
  TEXTURE2D(_Detail);SAMPLER(sampler_Detail);
  V vert(A i){V o;o.pos=TransformObjectToHClip(i.pos.xyz);o.ray=i.pos.xyz;return o;}
  half4 frag(V i):SV_Target{float3 d=normalize(i.ray);half y=saturate(d.y);
    half3 horizon=half3(.61,.72,.80),zenith=half3(.18,.40,.66);
    half3 col=lerp(horizon,zenith,smoothstep(0,.85,y));
    float2 uv=d.xz/max(.16,d.y)*.17;half cloud=SAMPLE_TEXTURE2D(_Detail,sampler_Detail,uv).g;
    half air=smoothstep(.48,.75,cloud)*smoothstep(.08,.30,y)*.38;
    col=lerp(col,half3(.92,.94,.95),air);
    half sun=pow(saturate(dot(d,normalize(float3(-.42,.82,.32)))),42);
    return half4(col+sun*half3(.17,.12,.06),1);
  }
  ENDHLSL
 }}
}
