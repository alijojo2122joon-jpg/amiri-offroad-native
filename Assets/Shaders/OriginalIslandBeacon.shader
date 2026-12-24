Shader "Amiri/OriginalIslandBeacon" {
 Properties {_Tint("Gold discovery beacon",Color)=(1,.79,.29,.3)}
 SubShader {Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
 Cull Off ZWrite Off Blend SrcAlpha One
 Pass {HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 half4 _Tint;
 CBUFFER_END
 struct A{float4 pos:POSITION;float2 uv:TEXCOORD0;};struct V{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
 V vert(A i){V o;o.pos=TransformObjectToHClip(i.pos.xyz);o.uv=i.uv;return o;}
 half4 frag(V i):SV_Target {half fade=smoothstep(0,.06,i.uv.y)*(1-smoothstep(.72,1,i.uv.y));return half4(_Tint.rgb,_Tint.a*fade);}
 ENDHLSL}
 }
}
