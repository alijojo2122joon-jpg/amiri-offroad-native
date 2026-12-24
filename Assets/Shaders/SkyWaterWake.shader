Shader "Amiri/SkyWaterWake" {
 Properties{_CausticFoam("Fluid foam lace",2D)="gray"{}}
 SubShader {
 Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+13"}
 Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
 Pass{Tags{"LightMode"="UniversalForward"} HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "WorldLighting.hlsl"
 TEXTURE2D(_CausticFoam);SAMPLER(sampler_CausticFoam);
 struct A{float4 pos:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
 struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;float2 uv:TEXCOORD1;half4 color:COLOR;half fog:TEXCOORD2;};
 V vert(A i){V o;o.world=TransformObjectToWorld(i.pos.xyz);o.pos=TransformWorldToHClip(o.world);o.uv=i.uv;o.color=i.color;o.fog=ComputeFogFactor(o.pos.z);return o;}
 half4 frag(V i):SV_Target{
  float2 q=i.world.xz*.31+float2(-_Time.y*.053,_Time.y*.017);
  half3 cell=SAMPLE_TEXTURE2D(_CausticFoam,sampler_CausticFoam,q).rgb;
  half shape=1-smoothstep(.22,1,abs(i.uv.x*2-1));
  half lace=smoothstep(.16,.76,cell.g);
  half alpha=i.color.a*shape*(.36+.64*lace);
  half day=saturate(_AmiriAtmosphere.z);half3 col=lerp(half3(.33,.47,.54),half3(.88,.96,.96),day)*i.color.rgb;
  clip(alpha-.005);return half4(AmiriWorldFog(col,i.fog,i.world),alpha);
 }
 ENDHLSL
 }
 }
}
