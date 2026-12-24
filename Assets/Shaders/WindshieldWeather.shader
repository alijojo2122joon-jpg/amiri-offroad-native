Shader "Amiri/WindshieldWeather" {
 Properties { _Accumulation("Accumulation on glass",2D)="black"{} _GlassRect("Glass bounds",Vector)=(-.8,1.1,1.6,.5) }
 SubShader{Tags{"Queue"="Transparent+12" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}Pass{
  Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off Offset -1,-1
  HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  TEXTURE2D(_Accumulation);SAMPLER(sampler_Accumulation);
  CBUFFER_START(UnityPerMaterial)
   float4 _GlassRect;
  CBUFFER_END
  float4x4 _AmiriCarWorldToLocal;
  struct A{float4 p:POSITION;};struct V{float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
  V vert(A i){V o;o.p=TransformObjectToHClip(i.p.xyz);float3 local=mul(_AmiriCarWorldToLocal,float4(TransformObjectToWorld(i.p.xyz),1)).xyz;o.uv=(local.xy-_GlassRect.xy)/max(_GlassRect.zw,.001);return o;}
  float hash(float2 q){return frac(sin(dot(q,float2(127.1,311.7)))*43758.5453);}
  half4 frag(V i):SV_Target{
   float2 uv=saturate(i.uv);half3 m=SAMPLE_TEXTURE2D(_Accumulation,sampler_Accumulation,uv).rgb;
   float2 p=uv*float2(130,64);half flecks=hash(floor(p));
   half snow=saturate(m.r*1.45)*smoothstep(.19,.58,m.r+flecks*.40);
   float2 drop=frac(uv*float2(48,24)+float2(hash(floor(uv*float2(48,24)))*.2,_Time.y*.09))-.5;
   half droplets=(1-smoothstep(.08,.24,length(drop*float2(1,.65))))*m.g*.40;
   half3 c=lerp(half3(.65,.77,.83),half3(.92,.94,.96),snow);
   return half4(c,saturate(snow*.95+droplets*(1-snow)));
  }
  ENDHLSL
 }}
}
