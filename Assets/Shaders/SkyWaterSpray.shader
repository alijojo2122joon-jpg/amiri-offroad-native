Shader "Amiri/SkyWaterSpray" {
 SubShader {
 Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+17"}
 Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
 Pass{Tags{"LightMode"="UniversalForward"} HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "WorldLighting.hlsl"
 struct A{float4 pos:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
 struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;float2 uv:TEXCOORD1;half4 color:COLOR;half fog:TEXCOORD2;};
 V vert(A i){V o;o.world=TransformObjectToWorld(i.pos.xyz);o.pos=TransformWorldToHClip(o.world);o.uv=i.uv;o.color=i.color;o.fog=ComputeFogFactor(o.pos.z);return o;}
 half4 frag(V i):SV_Target {
  half2 p=(i.uv-.5)*2;half edge=1-smoothstep(.23,.98,length(p));
  half glint=1-smoothstep(.0,.42,length(p-half2(-.21,.20)));
  half alpha=edge*i.color.a;clip(alpha-.009);
  half day=saturate(_AmiriAtmosphere.z);
  half3 c=i.color.rgb*(.43+.52*day)+glint*_AmiriShaftColor.rgb*.14;
  return half4(AmiriWorldFog(c,i.fog,i.world),alpha);
 }
 ENDHLSL
 }
 }
}
