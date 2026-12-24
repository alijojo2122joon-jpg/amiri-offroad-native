Shader "Amiri/IslandWaterfall" {
 Properties {
  _Tint("Water tint", Color)=(.66,.86,.91,1)
  _Detail("Existing surface noise",2D)="gray"{}
  _CausticFoam("Seamless flow and foam",2D)="gray"{}
  _Mist("Spray sheet",Float)=0
 }
 SubShader {
 Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+15"}
 Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 Pass {
 Tags {"LightMode"="UniversalForward"}
 HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "WorldLighting.hlsl"
 TEXTURE2D(_Detail);SAMPLER(sampler_Detail);TEXTURE2D(_CausticFoam);SAMPLER(sampler_CausticFoam);
 CBUFFER_START(UnityPerMaterial)
 half4 _Tint;half _Mist;
 CBUFFER_END
 struct A{float4 pos:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
 struct V{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;half fog:TEXCOORD2;half4 color:COLOR;};
 V vert(A i){V o;o.world=TransformObjectToWorld(i.pos.xyz);o.pos=TransformWorldToHClip(o.world);o.uv=i.uv;o.color=i.color;o.fog=ComputeFogFactor(o.pos.z);return o;}
 half4 frag(V i):SV_Target {
   float t=_Time.y;
   half day=saturate(_AmiriAtmosphere.z);
   if(_Mist>.5){
     float2 q=i.uv*2.7+float2(t*.026,-t*.04);
     half n=SAMPLE_TEXTURE2D(_Detail,sampler_Detail,q).b;
     half2 p=(i.uv-half2(.5,.34))*half2(2.1,1.58);
     half mask=(1-smoothstep(.35,1,length(p)))*smoothstep(0,.15,i.uv.y)*(1-smoothstep(.56,1,i.uv.y));
     half3 color=lerp(half3(.12,.22,.29),half3(.72,.86,.88),day);
     return half4(AmiriWorldFog(color,i.fog,i.world),mask*(.16+.15*n)*i.color.a);
   }
   float2 q=float2(i.uv.x*9.4,i.uv.y-t*1.95);
   half n=SAMPLE_TEXTURE2D(_Detail,sampler_Detail,q).r;
   half n2=SAMPLE_TEXTURE2D(_Detail,sampler_Detail,q*float2(2.7,.58)+float2(.37,-t*.70)).b;
   half streak=smoothstep(.26,.65,n*.7+n2*.3);
   half detail=sin((i.uv.x+sin(i.uv.y*8-t*3)*.008)*94)*.5+.5;
   half width=1-smoothstep(.34,.50,abs(i.uv.x-.5));
   // Acceleration is encoded by the lengthwise UV. Layer irregular
   // aerated filaments over dark blue-green water, not a solid white sheet.
   float2 flowUV=float2(i.uv.x*1.65,i.uv.y*.19-t*.42);
   half3 filament=SAMPLE_TEXTURE2D(_CausticFoam,sampler_CausticFoam,flowUV+float2(n2*.10,0)).rgb;
   half foam=saturate(streak*.48+detail*.13+filament.g*.44+i.color.r*.16);
   foam=lerp(foam,1,smoothstep(.55,.95,i.color.r)*.18);
   half3 dark=lerp(half3(.045,.095,.135),half3(.12,.38,.43),day);
   half3 white=lerp(half3(.21,.32,.40),half3(.94,.98,1),day);
   half3 color=lerp(dark,white,foam);
   return half4(AmiriWorldFog(color,i.fog,i.world),width*i.color.a*(.55+foam*.43));
 }
 ENDHLSL
 }
 }
}
