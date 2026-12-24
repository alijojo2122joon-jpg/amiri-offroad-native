Shader "Amiri/MobileSky" {
 Properties {
  _Detail("Cloud noise",2D)="gray"{} _Top("Sky top",Color)=(.18,.4,.66,1) _Mid("Mid",Color)=(.49,.66,.8,1) _Horizon("Horizon",Color)=(.61,.72,.8,1)
  _SunDirection("Sun direction",Vector)=(.42,.82,.32,0) _SunVisible("Sun visible",Range(0,1))=1 _MoonVisible("Moon visible",Range(0,1))=0
  _SunTint("Sun tint",Color)=(1,.86,.62,1) _CloudLight("Cloud light",Color)=(.92,.94,.96,1) _CloudShade("Cloud shade",Color)=(.50,.65,.76,1)
  _CloudCoverage("Cloud coverage",Range(0,1))=.32 _SkyQuality("Sky quality",Range(0,2))=1
 }
 SubShader {Tags{"Queue"="Background" "RenderType"="Background" "RenderPipeline"="UniversalPipeline"}Pass{
 Cull Off ZWrite Off
 HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "WorldLighting.hlsl"
 struct A{float4 pos:POSITION;};struct V{float4 pos:SV_POSITION;float3 ray:TEXCOORD0;};
 TEXTURE2D(_Detail);SAMPLER(sampler_Detail);
 float4 _AmiriCloudSeaSky;
 CBUFFER_START(UnityPerMaterial)
 half4 _Top,_Mid,_Horizon,_SunTint,_CloudLight,_CloudShade;
 float4 _SunDirection;half _SunVisible,_MoonVisible,_CloudCoverage,_SkyQuality;
 CBUFFER_END
 V vert(A i){V o;o.pos=TransformObjectToHClip(i.pos.xyz);o.ray=i.pos.xyz;return o;}
 half4 frag(V i):SV_Target{
  float3 p=normalize(i.ray);
  if(p.y<0){half3 lower=lerp(_Horizon.rgb,_Horizon.rgb*.60,saturate(-p.y*3));half3 cloudLower=lerp(_Horizon.rgb,_AmiriCloudSeaSky.rgb,smoothstep(0,.085,-p.y));return half4(AmiriColorGrade(lerp(lower,cloudLower,saturate(_AmiriCloudSeaSky.w))),1);}
  half h=saturate(p.y);
  half3 c=lerp(_Horizon.rgb,_Mid.rgb,smoothstep(0,.23,h));c=lerp(c,_Top.rgb,smoothstep(.20,.86,h));
  float s=dot(p,normalize(_SunDirection.xyz));
  // Float precision is deliberate: half cannot distinguish the solar disc threshold near 1.0.
  float disc=smoothstep(.99948,.99987,s);
  half aura=pow(saturate(s),16)*.16+pow(saturate(s),180)*.22;
  // Large coherent cumulus forms from the existing cloud-noise green channel.
  // Distinct detail frequency creates lobes; one more directional sample only
  // on high quality adds a sun-facing silver rim and the cool dense underside.
  float2 q=p.xz/(p.y+.22)*.19+_Time.y*float2(.00105,.00056);
  half coarse=SAMPLE_TEXTURE2D_LOD(_Detail,sampler_Detail,q,4).g;
  half shape=coarse;
  if(_SkyQuality>.5){
   half billow=SAMPLE_TEXTURE2D_LOD(_Detail,sampler_Detail,q*2.9+float2(.29,.64)-_Time.y*float2(.0003,.0005),2).r;
   shape=coarse*.76+billow*.24;
  }
  half edge=lerp(.60,.34,_CloudCoverage);
  half density=smoothstep(edge-.025,edge+.102,shape);
  half cloud=density*smoothstep(.018,.12,h);
  half topLight=smoothstep(edge+.04,edge+.22,shape);
  half lighting=lerp(.22,.96,topLight)*lerp(.50,1,smoothstep(.04,.40,h));
  float2 sunHorizontal=normalize(_SunDirection.xz+float2(.00001,.00001));
  if(_SkyQuality>1.5){
   half shadow=SAMPLE_TEXTURE2D_LOD(_Detail,sampler_Detail,q+sunHorizontal*.027,4).g;
   lighting=saturate(lighting+(coarse-shadow)*2.1);
  }
  half3 cloudColor=lerp(_CloudShade.rgb,_CloudLight.rgb,lighting);
  half forwardGlint=smoothstep(.74,.999,s)*_SunVisible;
  half rim=(1-smoothstep(.06,.68,density))*smoothstep(.01,.20,density);
  cloudColor+=_SunTint.rgb*forwardGlint*(.08+rim*.30);
  c+=_SunTint.rgb*_SunVisible*(disc*.95+aura)*(1-cloud*.96);
  if(_SkyQuality>.5){
   half rays=AmiriRadiantBands(p)*smoothstep(.70,.995,s)*(1-disc)*(1-cloud)*_AmiriSunDirection.w;
   c+=_SunTint.rgb*rays*.11;
  }
  c=lerp(c,cloudColor,cloud*.93);
  float lunar=smoothstep(.9993,.99975,-s);
  c+=half3(.67,.78,.92)*_MoonVisible*lunar*.55*(1-cloud);
  return half4(AmiriColorGrade(c),1);
 }
 ENDHLSL
 }}
}
