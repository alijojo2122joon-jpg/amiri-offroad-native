Shader "Amiri/OriginalWoodland" {
 Properties { _MainTex("Original bark and foliage",2D)="white" {} _Cutoff("Leaf cutout",Range(.2,.65))=.40 }
 SubShader { Tags {"Queue"="AlphaTest" "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline"} Cull Off ZWrite On
 Pass { Tags {"LightMode"="UniversalForward"} HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 #include "VehicleLighting.hlsl"
 TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
 CBUFFER_START(UnityPerMaterial)
 half _Cutoff;
 CBUFFER_END
 struct A {float4 pos:POSITION; float3 norm:NORMAL; float2 uv:TEXCOORD0; half4 color:COLOR;};
 struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half3 norm:TEXCOORD1; half4 color:COLOR; half fog:TEXCOORD2; float3 world:TEXCOORD3;};
 V vert(A i){V o;o.pos=TransformObjectToHClip(i.pos.xyz);o.norm=TransformObjectToWorldNormal(i.norm);o.world=TransformObjectToWorld(i.pos.xyz);o.uv=i.uv;o.color=i.color;o.fog=ComputeFogFactor(o.pos.z);return o;}
 half4 frag(V i):SV_Target {
   half4 leaf=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);clip(leaf.a-_Cutoff);
   Light sun=GetMainLight();half nd=.4+.6*saturate(dot(normalize(i.norm),sun.direction));
   half3 col=leaf.rgb*i.color.rgb*(.35+.65*nd)*max(sun.color,half3(.19,.23,.30));
   col+=leaf.rgb*i.color.rgb*AmiriHeadlamps(i.world,normalize(i.norm));
   return half4(MixFog(col,i.fog),1);
 }
 ENDHLSL }
 }
}
