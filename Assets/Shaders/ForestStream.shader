Shader "Amiri/ForestStream" {
 Properties {
  _Tint("Stream water",Color)=(.19,.47,.44,1)
  _Detail("Existing wave detail",2D)="gray"{}
  _CausticFoam("Seamless water and foam",2D)="gray"{}
 }
 SubShader {
 Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+8"}
 Pass{
 Tags{"LightMode"="UniversalForward"}
 Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "WorldLighting.hlsl"
 TEXTURE2D(_Detail);SAMPLER(sampler_Detail);TEXTURE2D(_CausticFoam);SAMPLER(sampler_CausticFoam);
 CBUFFER_START(UnityPerMaterial)
 half4 _Tint;
 CBUFFER_END
 struct A{float4 pos:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;half4 color:COLOR;};
 struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;half3 n:TEXCOORD1;float2 uv:TEXCOORD2;half4 color:COLOR;half fog:TEXCOORD3;};
 V vert(A i){V o;o.world=TransformObjectToWorld(i.pos.xyz);o.pos=TransformWorldToHClip(o.world);o.n=TransformObjectToWorldNormal(i.normal);o.uv=i.uv;o.color=i.color;o.fog=ComputeFogFactor(o.pos.z);return o;}
 half4 frag(V i):SV_Target{
   half pool=step(.5,i.color.r),shore=i.color.b;
   half day=saturate(_AmiriAtmosphere.z);float t=_Time.y;
   float2 q=pool>.5?i.uv+float2(-t*.08,t*.11):float2(i.uv.x*4,i.uv.y-t*.72);
   half3 a=SAMPLE_TEXTURE2D(_Detail,sampler_Detail,q).rgb;
   half3 b=SAMPLE_TEXTURE2D(_Detail,sampler_Detail,q*1.9+float2(t*.06,-t*.08)).rgb;
   half3 n=normalize(i.n);n*=n.y<0?-1:1;
   n=normalize(n+half3(a.r-b.g,0,a.b-b.r)*.21);
   half3 view=normalize(_WorldSpaceCameraPos.xyz-i.world);
   half fresnel=pow(1-saturate(dot(view,n)),3);
   half foam=pool>.5?smoothstep(.55,.82,a.g)*(.8-.65*shore):smoothstep(.42,.81,a.g*.62+b.b*.38)*i.color.g;
   half edge=pool>.5?1:1-smoothstep(.35,.5,abs(i.uv.x-.5));
   half3 bottom=lerp(half3(.055,.105,.11),_Tint.rgb,day*.80)*(pool>.5?lerp(.78,.44,shore):.85);
   half3 sky=lerp(half3(.10,.18,.24),half3(.36,.57,.60),day);
   float2 cell=i.world.xz*.19+float2(t*.038,-t*.027)+half2(a.r,b.g)*.13;
   half3 caustic=SAMPLE_TEXTURE2D(_CausticFoam,sampler_CausticFoam,cell).rgb;
   bottom+=half3(.15,.23,.18)*caustic.r*day*(1-fresnel)*(.70+.30*pool);
   foam*=lerp(.52,1,caustic.g);
   half3 c=lerp(bottom,sky,fresnel*.68);
   c=lerp(c,lerp(half3(.20,.29,.31),half3(.82,.93,.92),day),foam*.80);
   half glint=pow(saturate(dot(normalize(view+_AmiriLightDirection.xyz),n)),46);
   c+=glint*_AmiriDirectLight.rgb*.28;
   return half4(AmiriWorldFog(c,i.fog,i.world),i.color.a*edge*(.42+.48*fresnel+.18*foam));
 }
 ENDHLSL
 }
 }
}
