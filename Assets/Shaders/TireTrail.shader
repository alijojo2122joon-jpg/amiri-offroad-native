Shader "Amiri/TireTrail" {
 SubShader { Tags {"Queue"="Transparent-5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"} Pass {
 Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha Offset -1,-1
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct A{float4 pos:POSITION;float2 uv:TEXCOORD0;float2 birth:TEXCOORD1;half4 color:COLOR;};
 struct V{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float birth:TEXCOORD1;half4 color:COLOR;half fog:TEXCOORD2;};
 V vert(A i){V o;o.pos=TransformObjectToHClip(i.pos.xyz);o.uv=i.uv;o.birth=i.birth.x;o.color=i.color;o.fog=ComputeFogFactor(o.pos.z);return o;}
 half4 frag(V i):SV_Target{
   half edge=smoothstep(0,.16,i.uv.x)*smoothstep(0,.16,1-i.uv.x);
   half age=1-smoothstep(15,40,max(0,_Time.y-i.birth));
   half tread=lerp(.78,1,smoothstep(.24,.50,abs(frac(i.uv.y*4+i.uv.x*.7)-.5)));
   return half4(MixFog(i.color.rgb,i.fog),i.color.a*edge*age*tread);
 }
 ENDHLSL
 }}
}
