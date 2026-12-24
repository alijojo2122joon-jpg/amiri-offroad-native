Shader "Amiri/MobileSky" {
 Properties{_Detail("Cloud noise",2D)="gray"{} _Top("Sky top",Color)=(.18,.4,.66,1) _Mid("Mid",Color)=(.49,.66,.8,1) _Horizon("Horizon",Color)=(.61,.72,.8,1) _SunDirection("Sun direction",Vector)=(.42,.82,.32,0) _SunVisible("Sun visible",Range(0,1))=1}
 SubShader {Tags{"Queue"="Background" "RenderType"="Background" "RenderPipeline"="UniversalPipeline"}Pass{
 Cull Off ZWrite Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct A{float4 pos:POSITION;};struct V{float4 pos:SV_POSITION;float3 ray:TEXCOORD0;};
 TEXTURE2D(_Detail);SAMPLER(sampler_Detail);
 CBUFFER_START(UnityPerMaterial) half4 _Top,_Mid,_Horizon;float4 _SunDirection;half _SunVisible;CBUFFER_END
 V vert(A i){V o;o.pos=TransformObjectToHClip(i.pos.xyz);o.ray=i.pos.xyz;return o;}
 half4 frag(V i):SV_Target{float3 p=normalize(i.ray);half h=saturate(p.y);half3 c=lerp(_Horizon.rgb,_Mid.rgb,smoothstep(0,.2,h));c=lerp(c,_Top.rgb,smoothstep(.2,.8,h));half s=saturate(dot(p,normalize(_SunDirection.xyz)));c+=_SunVisible*(half3(1,.86,.62)*pow(s,350)*1.2+half3(1,.75,.45)*pow(s,9)*.23);if(p.y<0)c=lerp(_Horizon.rgb,_Horizon.rgb*.6,saturate(-p.y*3));return half4(c,1);}
 ENDHLSL
 }}
}
