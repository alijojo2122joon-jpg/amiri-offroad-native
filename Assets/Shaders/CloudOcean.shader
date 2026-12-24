Shader "Amiri/CloudOcean" {
 Properties {
  _Detail("Existing weather noise",2D)="gray" {}
  _CloudTint("Cloud tint",Color)=(1,1,1,1)
  _CloudQuality("Cloud detail",Range(0,2))=1
  _Layer("Upper transparent layer",Float)=0
  [HideInInspector] _DepthWrite("Depth write",Float)=1
  [HideInInspector] _SrcBlend("Source blend",Float)=1
  [HideInInspector] _DstBlend("Destination blend",Float)=0
 }
 SubShader {
 Tags {"Queue"="Geometry+11" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"}
 ZWrite [_DepthWrite] ZTest LEqual Cull Off Blend [_SrcBlend] [_DstBlend]
 Pass {
 Tags {"LightMode"="UniversalForward"}
 HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "WorldLighting.hlsl"
 TEXTURE2D(_Detail);SAMPLER(sampler_Detail);
 CBUFFER_START(UnityPerMaterial)
 half4 _CloudTint;half _CloudQuality,_Layer;
 CBUFFER_END
 struct A{float4 pos:POSITION;float2 uv:TEXCOORD0;float2 meta:TEXCOORD1;};
 struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;float2 uv:TEXCOORD1;half2 meta:TEXCOORD2;half fog:TEXCOORD3;};
 float2 CloudUV(float3 world){return world.xz*.0032+float2(_Time.y*.00061,-_Time.y*.00032)+_Layer*float2(.37,.21);}
 V vert(A i){
   V o;o.world=TransformObjectToWorld(i.pos.xyz);o.uv=i.uv;o.meta=i.meta;
   if(i.meta.x<.5){
      // Low frequency cloud field displaces actual vertices, not just shading.
      // Base stays +3..16 m above requested sea altitude; upper sheet is
      // +8..20 m total. Banks are constructed at +5..20 m in world space.
      half mound=SAMPLE_TEXTURE2D_LOD(_Detail,sampler_Detail,CloudUV(o.world),4).g;
      o.world.y+=_Layer<.5?3+smoothstep(.19,.78,mound)*13:smoothstep(.22,.80,mound)*12;
   }
   o.pos=TransformWorldToHClip(o.world);o.fog=ComputeFogFactor(o.pos.z);return o;
 }
 half4 frag(V i):SV_Target {
   float dist=distance(_WorldSpaceCameraPos.xyz,i.world);
   float2 q=CloudUV(i.world);
   half coarse=SAMPLE_TEXTURE2D_LOD(_Detail,sampler_Detail,q,4).g;
   half body=coarse;
   if(_CloudQuality>.5){
     half lobe=SAMPLE_TEXTURE2D_LOD(_Detail,sampler_Detail,q*3.1+float2(.13,.74)-_Time.y*float2(.0002,.0004),2).r;
     body=coarse*.76+lobe*.24;
   }
   half sunSide=0;
   if(_CloudQuality>1.5){
     float2 azimuth=normalize(_AmiriSunDirection.xz+float2(.001,.001));
     half offset=SAMPLE_TEXTURE2D_LOD(_Detail,sampler_Detail,q+azimuth*.031,4).g;
     sunSide=(coarse-offset)*1.25;
   }
   half illumination=saturate(smoothstep(.15,.83,body)+sunSide);
   half day=lerp(1,saturate(_AmiriGrade.y),saturate(_AmiriGrade.w));
   half warm=_AmiriGrade.x,overcast=_AmiriGrade.z;
   half3 shade=lerp(half3(.09,.15,.23),half3(.49,.65,.76),day);
   half3 top=lerp(half3(.20,.29,.42),half3(.96,.98,1),day);
   shade=lerp(shade,half3(.38,.57,.67),warm*.75);
   top=lerp(top,half3(1,.87,.69),warm*.70);
   top*=1-overcast*.16;
   shade=lerp(shade,_AmiriSkyMist.rgb*.84,_AmiriSkyMist.w*.9);
   top=lerp(top,_AmiriSkyMist.rgb*1.13,_AmiriSkyMist.w*.9);
   half3 col=lerp(shade,top,illumination)*_CloudTint.rgb;
   // Aerial scattering at the bright sun edge: no extra light or raymarch.
   float3 look=normalize(i.world-_WorldSpaceCameraPos.xyz+float3(.0001,.0001,.0001));
   half glow=smoothstep(.66,.993,dot(look,_AmiriSunDirection.xyz))*_AmiriSunDirection.w;
   col=lerp(col,_AmiriShaftColor.rgb,glow*.16);
   half alpha=1;
   if(_Layer>.5){
      half fade=1-smoothstep(420,930,dist);
      half density=smoothstep(.46,.79,body);
      if(i.meta.x>.5){
         // Two crossed vertical cloud banks have elliptical fade, providing
         // actual depth cues above the rolling opaque layer.
         half2 p=(i.uv-.5)*2;
         half shape=1-smoothstep(.26,1,length(p));
         alpha=shape*(.38+.62*density)*fade*.58;
         half topLit=smoothstep(.26,.92,i.uv.y);
         col=lerp(shade,top,illumination*.55+topLit*.42)*_CloudTint.rgb;
      }else{
         alpha=density*fade*.40;
         col=lerp(col,top,.26);
      }
      alpha*=smoothstep(8,24,dist);
      clip(alpha-.004);
   }
   // The base is deliberately never clipped or transparent. The visible sea
   // of cloud is the only geometry underneath the floating islands; it has
   // no collider. Sky's lower hemisphere hook fills angles beyond far clip.
   return half4(AmiriColorGrade(MixFog(col,i.fog)),saturate(alpha));
 }
 ENDHLSL
 }
 }
}
