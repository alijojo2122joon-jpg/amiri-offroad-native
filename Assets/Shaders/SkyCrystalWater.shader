Shader "Amiri/SkyCrystalWater" {
 Properties {
  _Tint("Water tint",Color)=(1,1,1,1)
  _Ripples("Existing normal texture",2D)="gray" {}
  _CausticFoam("Packed caustic and foam",2D)="gray" {}
  _PhotoQuality("Water detail",Range(0,2))=1
  _Wet("Storm roughness",Range(0,1))=0
 }
 SubShader {
 Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+6"}
 Cull Back ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
 Pass {
 Tags{"LightMode"="UniversalForward"} HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "WorldLighting.hlsl"
 TEXTURE2D(_Ripples); SAMPLER(sampler_Ripples);
 TEXTURE2D(_CausticFoam); SAMPLER(sampler_CausticFoam);
 TEXTURE2D(_AmiriCarWaterField); SAMPLER(sampler_AmiriCarWaterField);
 float4 _AmiriCarWaterRegion; // world min X/Z, inverse extent, water level
 float4 CarWater(float3 world){
   if(_AmiriCarWaterRegion.z<=0||abs(world.y-_AmiriCarWaterRegion.w)>.9)return 0;
   float2 uv=(world.xz-_AmiriCarWaterRegion.xy)*_AmiriCarWaterRegion.z;
   if(any(uv<0)||any(uv>1))return 0;
   float border=smoothstep(0,.075,min(min(uv.x,1-uv.x),min(uv.y,1-uv.y)));
   float4 field=SAMPLE_TEXTURE2D_LOD(_AmiriCarWaterField,sampler_AmiriCarWaterField,uv,0);
   // 128 is the exact neutral byte; channels share the CPU field's units.
   return float4((field.r*255-128)*(.36/127),(field.g*255-128)*(1.25/127),(field.b*255-128)*(1.25/127),field.a)*border;
 }
 CBUFFER_START(UnityPerMaterial)
 half4 _Tint;half _PhotoQuality,_Wet;
 CBUFFER_END
 struct A{float4 pos:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
 struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;float2 uv:TEXCOORD1;half depth:TEXCOORD2;half fog:TEXCOORD3;half river:TEXCOORD4;};
 V vert(A i){
  V o;float3 p=i.pos.xyz;
  float t=_Time.y;
  // Two small smooth waves, zero displacement at the mesh's exact shoreline.
  float swell=(sin(p.x*.62+p.z*.26-t*1.36)*.021+sin(p.x*.34-p.z*.72+t*1.12)*.013);
  float bathymetry=i.color.r*6;
  float3 flatWorld=TransformObjectToWorld(p);
  float4 disturbance=CarWater(flatWorld);
  float bank=smoothstep(.012,.095,bathymetry);
  p.y+=swell*lerp(1,.31,i.color.b)*smoothstep(.012,.35,bathymetry)+clamp(disturbance.x,-bathymetry*.76,.28)*bank;
  o.world=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.world);o.depth=i.color.r*6;o.uv=i.uv;o.river=i.color.b;
  o.fog=ComputeFogFactor(o.pos.z);return o;
 }
 half4 frag(V i):SV_Target {
  float t=_Time.y;float depth=max(0,i.depth);
  float3 toEye=_WorldSpaceCameraPos.xyz-i.world;
  float dist=length(toEye);float3 view=toEye/max(dist,.001);
  half close=1-smoothstep(42,120,dist);
  float idle=lerp(1,.20,i.river);
  float2 q=i.uv*.083;
  half2 a=SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,q+float2(t*.038,-t*.023)*idle).rg*2-1;
  half2 b=SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,q*1.87+float2(-t*.032,t*.026)*idle).rg*2-1;
  half2 micro=0;
  if(_PhotoQuality>1.5&&close>.02)micro=(SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,q*5.2+float2(t*.061,t*.045)*idle).rg*2-1)*close;
  float4 disturbance=CarWater(i.world);
  half slopeEnergy=saturate(length(disturbance.gb)*.90);
  half agitation=saturate(disturbance.a*.72+abs(disturbance.x)*2.1+slopeEnergy*.28);
  // At a breaking crest the physical gradient dominates, not the repeating normal texture.
  half2 ambientSlopes=(a*.72+b*.48+micro*.25)*(1+.55*_Wet)*(1-agitation*.58);
  // The ford is calm, dark standing water. Its visible moving ridges come
  // from the wheel solver, never a baked repeating photograph of ripples.
  half2 slopes=ambientSlopes*lerp(1,.16,i.river)+disturbance.gb*1.40;
  // Aeration changes both the normal and floor refraction where tires pass.
  slopes+=(a-b)*agitation*lerp(.32,.13,i.river);
  half3 normal=normalize(half3(-slopes.x,1,-slopes.y));
  half nv=saturate(dot(view,normal)),fresnel=.022+.978*pow(1-nv,5);
  half day=saturate(_AmiriAtmosphere.z);
  half sunny=saturate(_AmiriSunDirection.w+.18*day);
  float3 halfway=normalize(view+_AmiriLightDirection.xyz+float3(.0001,.0001,.0001));
  float highlight=saturate(dot(halfway,normal));
  half broad=pow(highlight,lerp(42,19,_Wet))*.12;
  float aa=clamp(fwidth(highlight)*1.3,.0005,.009);
  half sparkle=smoothstep(.994-aa,.999+aa,highlight)*(.85-.45*_Wet)*close;
  // View-refracted floor coordinates: distinct from the moving surface normal.
  // Caustics distort and drift over the real visible pebble terrain below.
  float2 floorUV=(i.uv-view.xz*depth*.33/max(.35,view.y)+slopes*depth*.50)*.136;
  float2 bend=half2(a.x,b.y)*.18;
  half3 cellA=SAMPLE_TEXTURE2D(_CausticFoam,sampler_CausticFoam,floorUV+bend+float2(t*.033,-t*.021)).rgb;
  half caustic=cellA.r;
  if(_PhotoQuality>.5){
   half cellB=SAMPLE_TEXTURE2D(_CausticFoam,sampler_CausticFoam,floorUV*1.37-bend+float2(-t*.025,t*.030)).r;
   caustic=max(caustic*.86,cellB*.62);
  }
  half floorLight=exp(-depth*.44)*sunny*(1-fresnel)*(.62+.38*close)*(1-agitation*.60)*lerp(1,.035,i.river);
  // Depth controls absorption and transmission; the actual terrain is visible
  // through the shallow part, not just a painted ocean color.
  half3 shallow=lerp(half3(.13,.21,.23),half3(.52,.81,.74),day);
  half3 turquoise=lerp(half3(.025,.105,.15),half3(.055,.57,.60),day);
  half3 deep=lerp(half3(.016,.039,.068),half3(.025,.205,.33),day);
  half3 color=lerp(lerp(shallow,turquoise,smoothstep(.15,1.75,depth)),deep,smoothstep(1.8,5.5,depth));
  color*=lerp(half3(.69,.77,.79),AmiriWorldLight(normal),.42);
  half3 still=lerp(half3(.018,.035,.045),half3(.055,.145,.205),day);
  color=lerp(color,still,i.river);
  color+=caustic*floorLight*half3(.66,.80,.62);
  // Fine ripples reflect the sky only at grazing angle. No reflection camera.
  half3 reflected=lerp(half3(.19,.28,.34),_AmiriSkyMist.rgb,day*.87);
  float3 reflDir=reflect(-view,normal);
  half horizon=pow(1-saturate(reflDir.y),1.55);
  // Reference: dark blue, smooth glossy water, broad alternating sky and
  // shoreline tones on the actual changing curvature.
  half3 stillReflection=lerp(half3(.28,.44,.55),half3(.06,.12,.15),horizon);
  stillReflection=lerp(stillReflection,reflected,.15+.28*day);
  reflected=lerp(reflected,stillReflection,i.river);
  color=lerp(color,reflected,lerp(fresnel*.87,saturate(.16+fresnel*.89),i.river));
  half sunBand=pow(saturate(dot(reflDir,_AmiriLightDirection.xyz)),18);
  color+=i.river*sunBand*_AmiriShaftColor.rgb*.24*sunny;
  color+=_AmiriShaftColor.rgb*(broad+sparkle)*sunny;
  // Shore foam uses signed interpolated bathymetry. Crests advance toward the
  // bank, break into cellular lace, and disappear at very shallow water.
  float foamPhase=frac(depth*.78+t*.26*idle+cellA.b*.36+a.y*.45);
  float width=clamp(.05+fwidth(depth)*.17,.05,.18);
  half crest=1-smoothstep(width*.4,width,abs(foamPhase-.48));
  half nearBank=1-smoothstep(.22,1.25,depth);
  half thinLine=(1-smoothstep(.018,.11,depth))*.50;
  half foam=saturate((thinLine+crest*nearBank*(.20+.62*cellA.g))*lerp(.62+.38*_Wet,.10,i.river));
  // Foam belongs to the same moving surface as the actual trough,
  // distributed tire wakes and expanding breaking crest, not a flat overlay.
  half movingFoam=disturbance.a*(.31+.69*smoothstep(.25,.83,cellA.g));
  foam=saturate(foam+movingFoam+smoothstep(.12,.26,disturbance.x)*agitation*.22);
  color=lerp(color,color*half3(.78,.85,.88)+half3(.11,.13,.11),agitation*.42);
  half3 foamColor=lerp(half3(.38,.47,.51),half3(.91,.97,.94),day);
  color=lerp(color,foamColor,foam*.93);
  half alpha=lerp(lerp(.19,.91,smoothstep(.05,4.7,depth)),.84,i.river);
  alpha=lerp(alpha,.985,saturate(fresnel*.94+foam*.85+caustic*floorLight*.30+sparkle*sunny*.50));
  alpha=lerp(alpha,.94,saturate(agitation*.75+slopeEnergy*.24));
  alpha*=smoothstep(-.003,.018,depth+.005);
  return half4(AmiriWorldFog(color*_Tint.rgb,i.fog,i.world),alpha);
 }
 ENDHLSL
 }
 }
}

