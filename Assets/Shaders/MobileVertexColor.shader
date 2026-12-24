Shader "Amiri/MobileVertexColor" {
 Properties {
  _Tint("Tint",Color)=(1,1,1,1) _Detail("Macro detail",2D)="gray" {}
  _Grass("Original grass",2D)="gray" {} _Soil("Original soil",2D)="gray" {} _Gravel("Original gravel",2D)="gray" {} _Rock("Original rock",2D)="gray" {} _Snow("Original snow",2D)="gray" {}
  _NGrass("Original grass normal",2D)="bump" {} _NSoil("Original soil normal",2D)="bump" {} _NGravel("Original gravel normal",2D)="bump" {} _NRock("Original rock normal",2D)="bump" {}
  _PhotoQuality("Photo detail level",Range(0,2))=1 _Wet("Wetness",Range(0,1))=0 _SnowAmount("Snow cover",Range(0,1))=0
 }
 SubShader {Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"} Pass {
  Tags {"LightMode"="UniversalForward"} HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #pragma multi_compile_fog
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
  TEXTURE2D(_Detail);SAMPLER(sampler_Detail);
  TEXTURE2D(_Grass);SAMPLER(sampler_Grass);
  TEXTURE2D(_Soil);SAMPLER(sampler_Soil);
  TEXTURE2D(_Gravel);SAMPLER(sampler_Gravel);
  TEXTURE2D(_Rock);SAMPLER(sampler_Rock);
  TEXTURE2D(_Snow);SAMPLER(sampler_Snow);
  TEXTURE2D(_NGrass);SAMPLER(sampler_NGrass);
  TEXTURE2D(_NSoil);SAMPLER(sampler_NSoil);
  TEXTURE2D(_NGravel);SAMPLER(sampler_NGravel);
  TEXTURE2D(_NRock);SAMPLER(sampler_NRock);
  CBUFFER_START(UnityPerMaterial)
   half4 _Tint;half _PhotoQuality;half _Wet;half _SnowAmount;
  CBUFFER_END
  struct A{float4 pos:POSITION;float3 normal:NORMAL;float4 color:COLOR;};
  struct V{float4 pos:SV_POSITION;half4 color:COLOR;half3 norm:TEXCOORD0;half fog:TEXCOORD1;float3 world:TEXCOORD2;};
  V vert(A i){V o;o.pos=TransformObjectToHClip(i.pos.xyz);o.norm=TransformObjectToWorldNormal(i.normal);o.color=i.color;o.world=TransformObjectToWorld(i.pos.xyz);o.fog=ComputeFogFactor(o.pos.z);return o;}
  // The exact original game's measured photo means. Unity sRGB sampling is linear in linear projects.
  half3 calibrated(half3 value,half3 gammaMean,half3 linearMean){
   #if defined(UNITY_COLORSPACE_GAMMA)
    return clamp(value/gammaMean,0.42,2.25);
   #else
    return clamp(value/linearMean,0.42,2.25);
   #endif
  }
  half4 frag(V i):SV_Target{
   half3 n=normalize(i.norm),dc=i.color.rgb;
   float2 a=i.world.xz*.21,b=i.world.xz*.047+.31;
   half3 macro=SAMPLE_TEXTURE2D(_Detail,sampler_Detail,i.world.xz*.019).rgb;
   half nearWeight=1-smoothstep(30,170,distance(i.world,_WorldSpaceCameraPos.xyz));
   half green=saturate((dc.g-(dc.r+dc.b)*.5)*14);
   half rock=saturate((.86-n.y)/.26);
   half hi=max(dc.r,max(dc.g,dc.b)),lo=min(dc.r,min(dc.g,dc.b));
   half snow=saturate(smoothstep(.45,.7,hi)*(1-smoothstep(.05,.14,hi-lo))*(1-green)+_SnowAmount*smoothstep(.55,.88,n.y));
   half wr=rock,ws=snow*(1-wr),wg=green*(1-wr)*(1-ws),wv=smoothstep(.42,.66,macro.b)*(1-wr)*(1-ws)*(1-wg)*.85;
   half wo=max(0,1-wr-ws-wg-wv);
   half3 rel=half3(1,1,1);
   if(i.color.a>.5){
    // Low-quality keeps original coarse photo; near detail uses original scale as well.
    float2 uv=lerp(b,a,nearWeight*step(.5,_PhotoQuality));
    rel=0;
    if(wg>.01)rel+=wg*calibrated(SAMPLE_TEXTURE2D(_Grass,sampler_Grass,uv).rgb,half3(.365,.339,.238),half3(.125,.107,.059));
    if(wo>.01)rel+=wo*calibrated(SAMPLE_TEXTURE2D(_Soil,sampler_Soil,uv).rgb,half3(.492,.432,.345),half3(.212,.161,.102));
    if(wv>.01)rel+=wv*calibrated(SAMPLE_TEXTURE2D(_Gravel,sampler_Gravel,uv*1.3).rgb,half3(.532,.519,.486),half3(.277,.263,.231));
    if(ws>.01)rel+=ws*calibrated(SAMPLE_TEXTURE2D(_Snow,sampler_Snow,uv*.7).rgb,half3(.452,.452,.454),half3(.173,.173,.174));
    if(wr>.01){float2 ruv=(abs(n.x)>abs(n.z)?i.world.zy:i.world.xy)*lerp(.028,.11,nearWeight);rel+=wr*calibrated(SAMPLE_TEXTURE2D(_Rock,sampler_Rock,ruv).rgb,half3(.475,.316,.189),half3(.204,.088,.033));}
    if(_PhotoQuality>1.5&&nearWeight>.05){
     half3 bump=0;
     if(wg>.025)bump+=wg*(SAMPLE_TEXTURE2D(_NGrass,sampler_NGrass,a).rgb*2-1);
     if(wo>.025)bump+=wo*(SAMPLE_TEXTURE2D(_NSoil,sampler_NSoil,a).rgb*2-1);
     if(wv>.025)bump+=wv*(SAMPLE_TEXTURE2D(_NGravel,sampler_NGravel,a*1.3).rgb*2-1);
     if(wr>.025)bump+=wr*(SAMPLE_TEXTURE2D(_NRock,sampler_NRock,i.world.xz*.11).rgb*2-1);
     n=normalize(n+half3(bump.x,0,bump.y)*.26*nearWeight);
    }
    dc=lerp(dc,half3(.78,.83,.86),_SnowAmount*smoothstep(.55,.88,n.y));
   }
   Light sun=GetMainLight();half l=.43+.57*saturate(dot(n,sun.direction));half3 lit=lerp(half3(.24,.29,.39),sun.color,saturate(l));
   half3 col=dc*rel*_Tint.rgb*(.8*l+.20)*max(lit,.21)*(1-.30*_Wet*i.color.a);
   return half4(MixFog(col,i.fog),1);
  }
  ENDHLSL
 }} Fallback "Unlit/Color"
}
