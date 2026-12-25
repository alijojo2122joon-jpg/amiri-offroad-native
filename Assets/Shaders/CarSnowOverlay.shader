Shader "Amiri/CarSnowOverlay" {
 Properties { _Cover("Snow cover",Range(0,1))=0 _Depth("Snow depth",Float)=.005 _ExteriorMask("Exterior only",Float)=0 _ExteriorLimits("Exterior limits",Vector)=(1.2,.65,.92,0) }
 SubShader {Tags{"Queue"="Transparent+5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}Pass{
 Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Back Offset -1,-1
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 CBUFFER_START(UnityPerMaterial)
 half _Cover;float _Depth;float _ExteriorMask;float4 _ExteriorLimits;
 CBUFFER_END
 float4x4 _AmiriCarWorldToLocal;
 struct A{float4 p:POSITION;float3 n:NORMAL;};struct V{float4 p:SV_POSITION;float3 local:TEXCOORD0;half3 normal:TEXCOORD1;half up:TEXCOORD2;};
 V vert(A i){V o;float3 wp=TransformObjectToWorld(i.p.xyz),n=normalize(TransformObjectToWorldNormal(i.n));o.local=mul(_AmiriCarWorldToLocal,float4(wp,1)).xyz;half3 ln=normalize(mul((float3x3)_AmiriCarWorldToLocal,n));o.up=ln.y;wp+=n*_Depth*smoothstep(.58,.94,ln.y);o.p=TransformWorldToHClip(wp);o.normal=n;return o;}
 half4 frag(V i):SV_Target{
  clip(i.up-.58);if(_ExteriorMask>.5)clip(max(i.local.y-_ExteriorLimits.x,min(i.local.y-_ExteriorLimits.y,i.local.z-_ExteriorLimits.z)));else clip(i.local.y-.85);clip(_Cover-.025);
  half noise=frac(sin(dot(floor(i.local*23),float3(127.1,311.7,74.7)))*43758.5453);
  half alpha=smoothstep(.15,.60,_Cover+noise*.16)*smoothstep(.58,.79,i.up);
  Light sun=GetMainLight();half l=.43+.57*saturate(dot(normalize(i.normal),sun.direction));
  half3 col=half3(.93,.96,1)*(.95+.05*noise)*l*max(sun.color,half3(.23,.29,.37));
  return half4(col,alpha);
 }
 ENDHLSL
 }}
}
