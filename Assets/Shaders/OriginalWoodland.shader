Shader "Amiri/OriginalWoodland" {
 Properties { _MainTex("Original bark and foliage",2D)="white" {} _Cutoff("Leaf cutout",Range(.2,.65))=.40 _SnowAmount("Island snow",Range(0,1))=0 }
 SubShader { Tags {"Queue"="AlphaTest" "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline"} Cull Off ZWrite On
 Pass { Tags {"LightMode"="UniversalForward"} HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 #include "VehicleLighting.hlsl"
 #include "WorldLighting.hlsl"
 TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
 CBUFFER_START(UnityPerMaterial)
 half _Cutoff;half _SnowAmount;
 CBUFFER_END
 struct A {float4 pos:POSITION; float3 norm:NORMAL; float2 uv:TEXCOORD0; half4 color:COLOR;};
 struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half3 norm:TEXCOORD1; half4 color:COLOR; half fog:TEXCOORD2; float3 world:TEXCOORD3;};
 V vert(A i){
   V o;float3 p=TransformObjectToWorld(i.pos.xyz);o.color=i.color;
   // Moving leaves, fixed trunk and physical collision geometry. Seasonal
   // accents are computed per vertex, with no extra texture or varying.
   if(_AmiriSkyMist.w>.5&&i.color.a>.5){
     float stage=floor((p.z+150.0)/300.0);
     float breeze=sin(p.x*.13+p.z*.07+_Time.y*1.65);
     p.xz+=float2(breeze,breeze*.46)*(.038-.016*_SnowAmount);
     if(stage>=16){
       half season=smoothstep(.12,.90,frac(stage*.381966));
       half3 palette=lerp(half3(.91,1.055,.95),half3(1.095,.96,.76),season);
       o.color.rgb*=lerp(half3(1,1,1),palette,(1-_SnowAmount)*.72);
     }
   }
   o.world=p;o.pos=TransformWorldToHClip(p);o.norm=TransformObjectToWorldNormal(i.norm);o.uv=i.uv;o.fog=ComputeFogFactor(o.pos.z);return o;
 }
 half4 frag(V i):SV_Target {
   half4 leaf=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);clip(leaf.a-_Cutoff);
   half3 n=normalize(i.norm);
   half foliage=saturate(i.color.a),sunSide=saturate(dot(n,_AmiriLightDirection.xyz));
   half3 albedo=leaf.rgb*i.color.rgb;
   // Deep green cool understory and a warm, backlit upper canopy; bark
   // gets no leaf translucency. Use the existing atlas, no extra samples.
   half dapple=smoothstep(.64,1.08,i.color.r);
   half3 leafTint=lerp(half3(.76,.91,.80),half3(1.05,1.08,.86),sunSide*dapple);
   albedo*=lerp(half3(1,1,1),leafTint,foliage);
   if(_AmiriSkyMist.w>.5){
     // Dark bark and rich emerald leaves, with luminous sun-facing tips.
     half3 mossTint=lerp(half3(.63,.78,.66),half3(1.06,1.13,.85),sunSide*dapple);
     albedo*=lerp(half3(.80,.86,.83),mossTint,foliage);
   }
   // Each streamed island supplies its own snow parameter. Bark remains dark.
   half snowDust=saturate(_SnowAmount*foliage*smoothstep(.17,.67,leaf.g)*.82);
   albedo=lerp(albedo,half3(.77,.84,.88)*(.86+.14*dapple),snowDust);
   half3 col=albedo*AmiriWorldLight(n);
   half transmission=saturate(-dot(n,_AmiriLightDirection.xyz))*(.08+.13*dapple);
   col+=albedo*_AmiriDirectLight.rgb*transmission*foliage*(1+_AmiriSkyMist.w*.85);
   col+=leaf.rgb*i.color.rgb*AmiriHeadlamps(i.world,normalize(i.norm));
   return half4(AmiriWorldFog(col,i.fog,i.world),1);
 }
 ENDHLSL }
 }
}
