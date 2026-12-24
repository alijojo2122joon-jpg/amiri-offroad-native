Shader "Amiri/MobileRoad" {
 Properties { _Tint("Tint",Color)=(.45,.37,.25,1) _Detail("Surface detail",2D)="gray" {} _Gravel("Original gravel",2D)="gray" {} _RoadDetail("Gravel amount",Range(0,1))=0 _Wet("Wetness",Range(0,1))=0 _SnowAmount("Snow cover",Range(0,1))=0 }
 SubShader {Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"} Pass {
  Tags {"LightMode"="UniversalForward"} HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #pragma multi_compile_fog
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 #include "VehicleLighting.hlsl"
  struct A {float4 pos:POSITION;float2 uv:TEXCOORD0;float3 normal:NORMAL;};struct V{float4 pos:SV_POSITION;half fog:TEXCOORD0;float3 world:TEXCOORD1;float2 uv:TEXCOORD2;half3 norm:TEXCOORD3;};
  TEXTURE2D(_Detail);SAMPLER(sampler_Detail);TEXTURE2D(_Gravel);SAMPLER(sampler_Gravel);
  CBUFFER_START(UnityPerMaterial) half4 _Tint;half _RoadDetail;half _Wet;half _SnowAmount;CBUFFER_END
  V vert(A i){V o;o.pos=TransformObjectToHClip(i.pos.xyz);o.world=TransformObjectToWorld(i.pos.xyz);o.uv=i.uv;o.norm=TransformObjectToWorldNormal(i.normal);o.fog=ComputeFogFactor(o.pos.z);return o;}
  half4 frag(V i):SV_Target{
   if(_RoadDetail<.5)return half4(MixFog(_Tint.rgb,i.fog),_Tint.a);
   half closeWeight=1-smoothstep(30,170,distance(i.world,_WorldSpaceCameraPos.xyz));float2 uv=i.world.xz*.273,farUv=i.world.xz*.061;
   half3 tex=lerp(SAMPLE_TEXTURE2D(_Gravel,sampler_Gravel,farUv).rgb,SAMPLE_TEXTURE2D(_Gravel,sampler_Gravel,uv).rgb,closeWeight*.62);
   #if defined(UNITY_COLORSPACE_GAMMA)
    half3 rel=tex/half3(.532,.519,.486);
   #else
    half3 rel=tex/half3(.277,.263,.231);
   #endif
   half rut=1-smoothstep(.055,.12,min(abs(i.uv.x-.375),abs(i.uv.x-.625)));
   half shoulder=smoothstep(.38,.5,abs(i.uv.x-.5));Light sun=GetMainLight();
   half l=.45+.55*saturate(dot(normalize(i.norm),sun.direction));half3 tint=lerp(_Tint.rgb,half3(.7,.73,.76),_SnowAmount*(1-.5*rut));
   half3 col=tint*clamp(rel,.42,2.1)*(1-.14*rut+.08*shoulder)*l*max(sun.color,.25)*(1-.3*_Wet);
   col+=tint*clamp(rel,.42,2.1)*AmiriHeadlamps(i.world,normalize(i.norm));
   return half4(MixFog(col,i.fog),1);
  } ENDHLSL
 }}
}
