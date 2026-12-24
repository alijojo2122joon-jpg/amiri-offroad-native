Shader "Amiri/SkyWaterWake" {
 Properties{_CausticFoam("Fluid foam lace",2D)="gray"{}}
 SubShader {
 Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+13"}
 Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
 Pass{Tags{"LightMode"="UniversalForward"} HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "WorldLighting.hlsl"
 TEXTURE2D(_CausticFoam);SAMPLER(sampler_CausticFoam);
 struct A{float4 pos:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;half4 color:COLOR;};
 struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;float2 uv:TEXCOORD1;half4 color:TEXCOORD2;half fog:TEXCOORD3;half3 normal:TEXCOORD4;};
 V vert(A i){V o;o.world=TransformObjectToWorld(i.pos.xyz);o.pos=TransformWorldToHClip(o.world);o.uv=i.uv;o.color=i.color;o.fog=ComputeFogFactor(o.pos.z);o.normal=TransformObjectToWorldNormal(i.normal);return o;}
 half4 frag(V i):SV_Target{
  float t=_Time.y;
  float2 q=i.uv*float2(2.5,4.1)+i.world.xz*.13+float2(-t*.65,t*.14);
  half3 cell=SAMPLE_TEXTURE2D(_CausticFoam,sampler_CausticFoam,q).rgb;
  half air=saturate((i.color.r-.30)/.70);
  half lace=smoothstep(.26,.73,cell.g+air*.16);
  half3 view=normalize(_WorldSpaceCameraPos.xyz-i.world);
  half3 n=normalize(i.normal+half3(cell.b-.5,.13,cell.g-.5)*.45);
  if(dot(view,n)<0)n=-n;
  half fresnel=.035+.965*pow(1-saturate(dot(n,view)),4.0);
  half day=saturate(_AmiriAtmosphere.z);
  half3 liquid=lerp(half3(.025,.055,.072),half3(.08,.19,.25),day);
  half3 reflected=lerp(half3(.18,.29,.37),_AmiriSkyMist.rgb,day*.65);
  half3 color=lerp(liquid,reflected,fresnel*.86);
  half spec=pow(saturate(dot(normalize(view+_AmiriLightDirection.xyz),n)),30);
  color+=spec*_AmiriShaftColor.rgb*.32+cell.r*.08;
  half foam=saturate(air*lace*.78+fresnel*air*.20);
  color=lerp(color,lerp(half3(.32,.45,.51),half3(.91,.97,.96),day),foam);
  half alpha=i.color.a*(.71+.19*fresnel+.10*foam);
  // Only the top, aerated rim breaks into irregular spray strands.
  alpha*=lerp(1,smoothstep(.06,.48,cell.g),air*air*.65);
  clip(alpha-.006);return half4(AmiriWorldFog(color,i.fog,i.world),alpha);
 }
 ENDHLSL
 }
 }
}
