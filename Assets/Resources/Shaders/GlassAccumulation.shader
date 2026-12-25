Shader "Amiri/GlassAccumulation" {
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
  half3 waterDrop(float2 uv,float2 scale,float phase){
   float2 q=uv*scale;float column=floor(q.x);q.y+=_Time.y*(.10+.16*hash(float2(column,phase)))+phase;
   float2 id=floor(q),p=frac(q)-.5;float chance=hash(id+phase);
   p.x-=(hash(id+float2(11,5))-.5)*.38;
   p.y-=(hash(id+float2(2,17))-.5)*.20;
   float size=.11+.13*chance;float d=length(p*float2(1,.73));
   half core=1-smoothstep(size*.68,size,d);
   half rim=smoothstep(size*.52,size*.80,d)*(1-smoothstep(size*.80,size,d));
   half highlight=rim*saturate(.5-p.y*7);
   half trail=(1-smoothstep(.015,.045,abs(p.x)))*smoothstep(.05,.19,p.y)*(1-smoothstep(.19,.48,p.y));
   return half3(core*.38+rim*.32,highlight,trail*.20)*step(.30,chance);
  }
  half4 frag(V i):SV_Target{
   float2 uv=saturate(i.uv);half3 m=SAMPLE_TEXTURE2D(_Accumulation,sampler_Accumulation,uv).rgb;
   float2 p=uv*float2(130,64);half flecks=hash(floor(p));
   half snow=saturate(m.r*1.35)*smoothstep(.06,.46,m.r+flecks*.20);
   half3 a=waterDrop(uv,float2(39,18),.11),b=waterDrop(uv,float2(77,37),2.71);
   half droplets=saturate(a.x+b.x*.34+a.z+b.z*.28)*m.g;
   half glint=saturate(a.y+b.y*.27)*m.g;
   half3 waterColor=lerp(half3(.31,.43,.50),half3(.92,.96,1),glint);
   half3 c=lerp(waterColor,half3(.92,.94,.96),snow);
   return half4(c,saturate(snow*.95+droplets*.60*(1-snow)+glint*.21*(1-snow)));
  }
  ENDHLSL
 }}
}
