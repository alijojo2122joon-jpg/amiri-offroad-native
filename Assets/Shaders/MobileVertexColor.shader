Shader "Amiri/MobileVertexColor" {
 Properties {
  _Tint("Tint",Color)=(1,1,1,1) _Detail("Macro detail",2D)="gray" {}
  _Grass("Original grass",2D)="gray" {} _Soil("Original soil",2D)="gray" {} _Gravel("Original gravel",2D)="gray" {} _Rock("Original rock",2D)="gray" {} _Snow("Original snow",2D)="gray" {}
  _NGrass("Original grass normal",2D)="bump" {} _NSoil("Original soil normal",2D)="bump" {} _NGravel("Original gravel normal",2D)="bump" {} _NRock("Original rock normal",2D)="bump" {}
  _SkyPebbles("Rounded wet trail stones",2D)="gray"{} _SkyPebbleNormal("Stone relief",2D)="bump"{}
  _SkyTrailMaskSize("Trail mask size",Float)=194 _RedCanyon("Red Canyon palette",Range(0,1))=0
  _SkyTimber("Weathered timber",Float)=0 _SkyWood("Timber grain",2D)="gray"{}
  _RoadMask("Road mask",2D)="black"{} _PhotoQuality("Photo detail level",Range(0,2))=1 _Wet("Wetness",Range(0,1))=0 _SnowAmount("Snow cover",Range(0,1))=0 _SkyMasonry("Sky bridge stone",Float)=0
 }
 SubShader {Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"} Pass {
  Tags {"LightMode"="UniversalForward"} HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #pragma multi_compile_fog
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 #include "VehicleLighting.hlsl"
 #include "WorldLighting.hlsl"
  TEXTURE2D(_Detail);SAMPLER(sampler_Detail);TEXTURE2D(_RoadMask);SAMPLER(sampler_RoadMask);
  TEXTURE2D(_SkyPebbles);SAMPLER(sampler_SkyPebbles);TEXTURE2D(_SkyPebbleNormal);SAMPLER(sampler_SkyPebbleNormal);TEXTURE2D(_SkyWood);SAMPLER(sampler_SkyWood);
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
   half4 _Tint;half _PhotoQuality;half _Wet;half _SnowAmount;half _SkyMasonry;float _SkyTrailMaskSize;half _SkyTimber;half _RedCanyon;
  CBUFFER_END
  struct A{float4 pos:POSITION;float3 normal:NORMAL;float4 color:COLOR;float2 uv:TEXCOORD0;};
  struct V{float4 pos:SV_POSITION;half4 color:COLOR;half3 norm:TEXCOORD0;half fog:TEXCOORD1;float3 world:TEXCOORD2;float2 uv:TEXCOORD3;};
  V vert(A i){V o;o.pos=TransformObjectToHClip(i.pos.xyz);o.norm=TransformObjectToWorldNormal(i.normal);o.color=i.color;o.uv=i.uv;o.world=TransformObjectToWorld(i.pos.xyz);o.fog=ComputeFogFactor(o.pos.z);return o;}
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
   half rock=smoothstep(.18,.69,1-n.y);
   half hi=max(dc.r,max(dc.g,dc.b)),lo=min(dc.r,min(dc.g,dc.b));
   half snow=saturate(smoothstep(.45,.7,hi)*(1-smoothstep(.05,.14,hi-lo))*(1-green)+_SnowAmount*smoothstep(.55,.88,n.y));
   half wr=rock,ws=snow*(1-wr),wg=green*(1-wr)*(1-ws),wv=smoothstep(.42,.66,macro.b)*(1-wr)*(1-ws)*(1-wg)*.85;
   half wo=max(0,1-wr-ws-wg-wv);
   half3 rel=half3(1,1,1),rockBump=0;
   if(i.color.a>.5){
    // Low-quality keeps original coarse photo; near detail uses original scale as well.
    float2 uv=_PhotoQuality<.5?b:a;
    rel=0;
    if(wg>.01)rel+=wg*calibrated(SAMPLE_TEXTURE2D(_Grass,sampler_Grass,uv).rgb,half3(.365,.339,.238),half3(.125,.107,.059));
    if(wo>.01)rel+=wo*calibrated(SAMPLE_TEXTURE2D(_Soil,sampler_Soil,uv).rgb,half3(.492,.432,.345),half3(.212,.161,.102));
    if(wv>.01)rel+=wv*calibrated(SAMPLE_TEXTURE2D(_Gravel,sampler_Gravel,uv*1.3).rgb,half3(.532,.519,.486),half3(.277,.263,.231));
    if(ws>.01)rel+=ws*calibrated(SAMPLE_TEXTURE2D(_Snow,sampler_Snow,uv*.7).rgb,half3(.452,.452,.454),half3(.173,.173,.174));
    if(wr>.01){
     // Triplanar blend: no hard X/Z seam, stretched vertical cliffs, or camera-dependent UV swimming.
     half3 axis=abs(n);axis=axis*axis;axis=axis*axis;axis/=max(dot(axis,half3(1,1,1)),.001);
     float3 q=i.world*.115;half3 sampleRock=0;
     if(axis.x>.015)sampleRock+=axis.x*SAMPLE_TEXTURE2D(_Rock,sampler_Rock,q.zy).rgb;
     if(axis.y>.015)sampleRock+=axis.y*SAMPLE_TEXTURE2D(_Rock,sampler_Rock,q.xz).rgb;
     if(axis.z>.015)sampleRock+=axis.z*SAMPLE_TEXTURE2D(_Rock,sampler_Rock,q.xy).rgb;
     sampleRock/=max(dot(axis,step(.015,axis)),.001);
     // Proper triplanar rock normal projection: tangent vectors follow each
     // rock face rather than stretching the top-down normal up a cliff.
     if((_PhotoQuality>1.5||(_AmiriSkyMist.w>.5&&_PhotoQuality>.5))&&nearWeight>.12){
       half3 px=0,py=0,pz=0;
       if(axis.x>.015){half3 t=SAMPLE_TEXTURE2D(_NRock,sampler_NRock,q.zy).rgb*2-1;px=half3(0,t.y,t.x)*axis.x;}
       if(axis.y>.015){half3 t=SAMPLE_TEXTURE2D(_NRock,sampler_NRock,q.xz).rgb*2-1;py=half3(t.x,0,t.y)*axis.y;}
       if(axis.z>.015){half3 t=SAMPLE_TEXTURE2D(_NRock,sampler_NRock,q.xy).rgb*2-1;pz=half3(t.x,t.y,0)*axis.z;}
       rockBump=px+py+pz;rockBump-=n*dot(rockBump,n);
     }
     rel+=wr*calibrated(sampleRock,half3(.475,.316,.189),half3(.204,.088,.033));
     dc=lerp(dc,lerp(half3(.36,.32,.27),half3(.55,.50,.43),macro.r),wr*.75);
    }
    if((_PhotoQuality>1.5||(_AmiriSkyMist.w>.5&&_PhotoQuality>.5))&&nearWeight>.12){
     half3 bump=0;
     if(wg>.025)bump+=wg*(SAMPLE_TEXTURE2D(_NGrass,sampler_NGrass,a).rgb*2-1);
     if(wo>.025)bump+=wo*(SAMPLE_TEXTURE2D(_NSoil,sampler_NSoil,a).rgb*2-1);
     if(wv>.025)bump+=wv*(SAMPLE_TEXTURE2D(_NGravel,sampler_NGravel,a*1.3).rgb*2-1);
     // The rock normal must not use top projection on steep slopes; keep geometric lighting there.
     n=normalize(n+half3(bump.x,0,bump.y)*.26*nearWeight*(1-wr)+rockBump*lerp(.24,.43,_AmiriSkyMist.w)*nearWeight*wr);
    }
    rel=lerp(half3(1,1,1),rel,lerp(.48,1,nearWeight));dc=lerp(dc,half3(.78,.83,.86),_SnowAmount*smoothstep(.55,.88,n.y));
    // Pale coastal beach / limestone, derived from actual geography and
    // terrain slope rather than an extra texture or full-screen filter.
    half coastal=smoothstep(1150,1720,max(abs(i.world.x),-i.world.z));
    half beach=coastal*(1-smoothstep(2.2,8.5,i.world.y))*smoothstep(.72,.94,n.y)*(1-_SnowAmount);
    half wetSand=1-smoothstep(.15,2.1,i.world.y);
    half3 cream=lerp(half3(.72,.64,.48),half3(.91,.855,.71),1-wetSand);
    half grain=lerp(.94,1.05,macro.g);
    dc=lerp(dc,cream,beach);rel=lerp(rel,grain.xxx,beach*.88);
    half limestone=coastal*(1-smoothstep(100,185,i.world.y))*wr*(1-_SnowAmount*.60);
    half strata=.93+.07*sin(i.world.y*1.7+macro.r*5.2);
    half3 chalk=lerp(half3(.48,.49,.45),half3(.76,.71,.60),macro.r)*strata;
    dc=lerp(dc,chalk,limestone*.76);
    // Interior forest floor: moss-covered rock, damp organic soil and
    // patchy leaf litter beneath actual geometry. No extra texture fetch.
    half forest=(1-smoothstep(1420,1920,abs(i.world.x)))*smoothstep(-130,100,i.world.z)*(1-smoothstep(930,1240,i.world.z));
    forest*=smoothstep(13,35,i.world.y)*(1-smoothstep(185,250,i.world.y))*(1-_SnowAmount);
    half moss=forest*smoothstep(.35,.70,macro.g)*smoothstep(.24,.80,n.y);
    half leaf=forest*(1-rock)*smoothstep(.31,.72,macro.r)*.36;
    dc=lerp(dc,half3(.18,.29,.15),moss*.54);
    dc=lerp(dc,half3(.30,.24,.15),leaf);
    rel=lerp(rel,rel*.78,forest*(.30+.30*_Wet));
    float size=_AmiriSkyMist.w>.5?_SkyTrailMaskSize:194.0;
    half4 pathMask=SAMPLE_TEXTURE2D(_RoadMask,sampler_RoadMask,(i.uv*(size-2.0)+1.0)/size);
    half roadMask=pathMask.r;
    half roadMix=smoothstep(.08,.29,roadMask);
    if(roadMix>.005){
      half3 roadTex=calibrated(SAMPLE_TEXTURE2D(_Gravel,sampler_Gravel,i.world.xz*.273).rgb,half3(.532,.519,.486),half3(.277,.263,.231));
      half rut=1-smoothstep(.045,.095,abs(roadMask-.69));
      half3 roadColor=lerp(half3(.48,.39,.28),half3(.74,.77,.80),_SnowAmount*(1-.55*rut));
      dc=lerp(dc,roadColor,roadMix);rel=lerp(rel,roadTex*(1-.15*rut),roadMix);
    }
    if(_AmiriSkyMist.w>.5){
      
      // Vertical fractured slate: original photographic rock is already projected
      // triplanarly. Vary large strata and micro-grain without another atlas.
      half layer=.79+.21*sin(i.world.y*2.1+macro.g*5.4);
      half rockLuma=dot(rel,half3(.22,.68,.10));
      half grainRock=clamp(rockLuma,.46,1.65);
      half3 slate=lerp(half3(.115,.135,.145),half3(.38,.405,.425),macro.r)*layer;
      // Moist moss occupies upward-facing crevices. Stone is never flat green.
      half crevice=smoothstep(.39,.73,macro.g)*smoothstep(.20,.70,n.y)*(1-_SnowAmount);
      slate=lerp(slate,half3(.19,.295,.13)*(.69+.31*macro.r),crevice*.64);
      dc=lerp(dc,slate,wr*.95);rel=lerp(rel,grainRock.xxx,wr*.82);
      
      // No asphalt: two native irregular pebble tracks with green center and
      // shoulders. The mesh remains the exact original drive surface.
      if(roadMix>.005){
        half grassStrip=saturate(pathMask.g+(.5-macro.g)*.19);
        half stoneMix=roadMix*(1-grassStrip)*(1-_SnowAmount);
        half grassMix=roadMix*grassStrip*(1-_SnowAmount);
        float2 pebbleUV=i.world.xz*.61;
        half3 pebble=calibrated(SAMPLE_TEXTURE2D(_SkyPebbles,sampler_SkyPebbles,pebbleUV).rgb,half3(.314,.325,.316),half3(.091,.098,.092));
        half3 gravelMicro=calibrated(SAMPLE_TEXTURE2D(_Gravel,sampler_Gravel,i.world.xz*1.23).rgb,half3(.532,.519,.486),half3(.277,.263,.231));
        if(_PhotoQuality>.5&&nearWeight>.10){
          half3 bump=SAMPLE_TEXTURE2D(_SkyPebbleNormal,sampler_SkyPebbleNormal,pebbleUV).rgb*2-1;
          n=normalize(n+half3(bump.x,0,bump.y)*.45*stoneMix*nearWeight);
        }
        half glint=pow(saturate(dot(reflect(-normalize(_AmiriLightDirection.xyz),n),normalize(_WorldSpaceCameraPos.xyz-i.world))),22);
        half3 wetStone=half3(.305,.335,.35)*pebble*lerp(half3(1,1,1),gravelMicro,.23)+glint*(.025+.055*_Wet);
        half3 grassPhoto=calibrated(SAMPLE_TEXTURE2D(_Grass,sampler_Grass,i.world.xz*.70).rgb,half3(.365,.339,.238),half3(.125,.107,.059));
        dc=lerp(dc,wetStone,stoneMix);dc=lerp(dc,half3(.12,.27,.078)*grassPhoto,grassMix);
        rel=lerp(rel,half3(1,1,1),saturate(stoneMix+grassMix));
      }
      half litter=smoothstep(.45,.76,macro.r)*(1-roadMix)*(1-wr)*(1-_SnowAmount);
      dc=lerp(dc,dc*half3(.81,.96,.76),litter*.44);
    }
   }
   if(_SkyMasonry>.5){
     // Staggered mortar joints follow top or vertical projection. Existing rock
     // photograph supplies grain; the actual bridge arch is a separate mesh.
     float2 rockuv=abs(n.y)>.65?i.world.xz:(abs(n.x)>abs(n.z)?i.world.zy:i.world.xy);
     float2 tile=rockuv*float2(.80,1.85);
     tile.x+=floor(tile.y)*.5;
     float2 brick=frac(tile);
     half joint=smoothstep(.018,.075,min(min(brick.x,1-brick.x),min(brick.y,1-brick.y)));
     half mottled=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,rockuv*.23).g;
     half mossLine=(1-smoothstep(.15,.80,joint))*smoothstep(.26,.64,mottled);
     half3 mortar=lerp(half3(.070,.088,.087),half3(.13,.25,.085),mossLine);
     half mossFace=smoothstep(.58,.84,mottled)*smoothstep(.12,.75,n.y);
     half3 blockTone=lerp(dc*(.66+.78*mottled),half3(.14,.25,.09),mossFace*.44);
     dc=lerp(mortar,blockTone,joint);
   }
   if(_SkyTimber>.5){
     float2 boardUV=float2(i.world.x*.31,i.world.z*.94);
     half3 grain=calibrated(SAMPLE_TEXTURE2D(_SkyWood,sampler_SkyWood,boardUV).rgb,half3(.577,.412,.299),half3(.295,.150,.080));
     half dampGloss=pow(saturate(dot(reflect(-normalize(_AmiriLightDirection.xyz),n),normalize(_WorldSpaceCameraPos.xyz-i.world))),24);
     dc=dc*grain*.73+dampGloss*.026;rel=half3(1,1,1);
   }
   if(_RedCanyon>.001&&i.color.a>.5){
    // Original #c4875a / #9a5a3a soil and #b2603a / #86452c rock,
    // keeping the existing triplanar texture and actual triangle topology.
    half band=.84+.16*sin(i.world.y*.74+macro.r*2.6);
    half3 earth=lerp(half3(.604,.353,.227),half3(.769,.529,.353),macro.r);
    half3 canyonRock=lerp(half3(.525,.271,.173),half3(.698,.376,.227),macro.g)*band;
    half3 canyon=lerp(earth,canyonRock,wr);
    float canyonMaskSize=_SkyTrailMaskSize;
    half canyonRoad=smoothstep(.08,.29,SAMPLE_TEXTURE2D(_RoadMask,sampler_RoadMask,(i.uv*(canyonMaskSize-2.0)+1.0)/canyonMaskSize).r);
    canyon=lerp(canyon,half3(.65,.38,.23)*(.82+.18*macro.r),canyonRoad);
    half canyonGrain=clamp(dot(rel,half3(.25,.60,.15)),.52,1.55);
    dc=lerp(dc,canyon,_RedCanyon);rel=lerp(rel,canyonGrain.xxx,_RedCanyon*.85);
   }
   half3 col=dc*rel*_Tint.rgb*AmiriWorldLight(n)*(1-.30*_Wet*i.color.a);
   col+=dc*rel*_Tint.rgb*AmiriHeadlamps(i.world,n);
   return half4(AmiriWorldFog(col,i.fog,i.world),1);
  }
  ENDHLSL
 }} Fallback "Unlit/Color"
}
