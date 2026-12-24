Shader "Amiri/CoastalLimestone" {
 Properties {
  _Tint("Limestone tint",Color)=(.92,.93,.91,1)
  _Rock("Original stone",2D)="gray"{}
  _Grass("Original grass",2D)="gray"{}
 }
 SubShader {
 Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
 Pass {
 Tags {"LightMode"="UniversalForward"}
 Cull Back ZWrite On
 HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "WorldLighting.hlsl"
 TEXTURE2D(_Rock);SAMPLER(sampler_Rock);
 TEXTURE2D(_Grass);SAMPLER(sampler_Grass);
 CBUFFER_START(UnityPerMaterial)
 half4 _Tint;
 CBUFFER_END
 struct A{float4 pos:POSITION;float3 normal:NORMAL;half4 color:COLOR;};
 struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;half3 norm:TEXCOORD1;half4 color:COLOR;half fog:TEXCOORD2;};
 V vert(A i){V o;o.world=TransformObjectToWorld(i.pos.xyz);o.pos=TransformWorldToHClip(o.world);o.norm=TransformObjectToWorldNormal(i.normal);o.color=i.color;o.fog=ComputeFogFactor(o.pos.z);return o;}
 half4 frag(V i):SV_Target {
   half3 n=normalize(i.norm);half3 ax=abs(n);ax*=ax;ax*=ax;ax/=max(.001,dot(ax,half3(1,1,1)));
   float3 q=i.world*.25;half stone=0;
   if(ax.x>.025)stone+=ax.x*dot(SAMPLE_TEXTURE2D(_Rock,sampler_Rock,q.zy).rgb,half3(.52,.35,.13));
   if(ax.y>.025)stone+=ax.y*dot(SAMPLE_TEXTURE2D(_Rock,sampler_Rock,q.xz).rgb,half3(.52,.35,.13));
   if(ax.z>.025)stone+=ax.z*dot(SAMPLE_TEXTURE2D(_Rock,sampler_Rock,q.xy).rgb,half3(.52,.35,.13));
   stone/=max(.001,dot(ax,step(.025,ax)));
   // Limestone is cool chalky stone rather than brown sandstone. Neutralize
   // the original rock image's warm hue while preserving texture relief.
   half relief=saturate(stone*1.65+.21);
   float strata=(sin(i.world.y*2.1+sin(i.world.x*.13+i.world.z*.07)*1.0)*.5+.5);
   half band=smoothstep(.57,.84,strata);
   half3 rock=lerp(half3(.32,.33,.32),half3(.76,.735,.665),relief)*lerp(.83,1.07,i.color.r)*(1-.14*band);
   half green=saturate(i.color.g*smoothstep(.18,.70,n.y)*1.3);
   half grass=dot(SAMPLE_TEXTURE2D(_Grass,sampler_Grass,i.world.xz*.19).rgb,half3(.299,.587,.114));
   half3 cap=lerp(half3(.068,.135,.062),half3(.31,.43,.13),saturate(grass*2+i.color.b*.18));
   half3 albedo=lerp(rock,cap,green);
   // Damp basal band naturally joins the sea plane; no separate foam pass.
   half waveHeight=sin(i.world.x*.61+i.world.z*.47+_Time.y*1.7)*.22;
   half damp=1-smoothstep(-.4,2.1,i.world.y-waveHeight);
   albedo=lerp(albedo,albedo*half3(.42,.56,.58),damp*.74);
   half3 color=albedo*_Tint.rgb*AmiriWorldLight(n);
   return half4(AmiriWorldFog(color,i.fog,i.world),1);
 }
 ENDHLSL
 }
 }
}
