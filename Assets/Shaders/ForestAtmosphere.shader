Shader "Amiri/ForestAtmosphere" {
 Properties {
  _Detail("Existing weather noise",2D)="gray" {}
  _MistGain("Forest mist density",Range(0,1))=.5
  _ShaftGain("Sun shaft visibility",Range(0,1))=0
  _MistRange("Forest mist fade distance",Float)=112
  _SkyCanopyMode("Sky canopy shafts",Float)=0
 }
 SubShader {
 Tags {"Queue"="Transparent+25" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
 ZWrite Off ZTest LEqual Cull Off Blend SrcAlpha OneMinusSrcAlpha
 Pass {
 Tags {"LightMode"="UniversalForward"}
 HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "WorldLighting.hlsl"
 TEXTURE2D(_Detail);SAMPLER(sampler_Detail);
 CBUFFER_START(UnityPerMaterial)
 half _MistGain,_ShaftGain,_SkyCanopyMode;float _MistRange;
 CBUFFER_END
 struct A{float4 pos:POSITION;float2 uv:TEXCOORD0;float2 meta:TEXCOORD1;half4 color:COLOR;};
 struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;float2 uv:TEXCOORD1;half2 meta:TEXCOORD2;half4 color:COLOR;half fog:TEXCOORD3;};
 V vert(A i){V o;o.world=TransformObjectToWorld(i.pos.xyz);o.pos=TransformWorldToHClip(o.world);o.uv=i.uv;o.meta=i.meta;o.color=i.color;o.fog=ComputeFogFactor(o.pos.z);return o;}
 half4 frag(V i):SV_Target {
   float dist=distance(_WorldSpaceCameraPos.xyz,i.world);
   half fade=smoothstep(2.5,12,dist)*(1-smoothstep(_MistRange*.65,_MistRange,dist));
   clip(fade-.001);
   // Slow drifting coarse weather texture. One prefiltered sample (no
   // framebuffer fetch or depth texture) breaks the edge of every sheet.
   float2 q=i.world.xz*.014+i.world.y*.008+float2(_Time.y*.008,-_Time.y*.005)+i.meta.y;
   half noise=SAMPLE_TEXTURE2D_LOD(_Detail,sampler_Detail,q,3).g;
   half alpha;half3 col;
   if(i.meta.x<.5){
      half x=abs(i.uv.x*2-1);
      half body=(1-smoothstep(.32,1,x))*smoothstep(0,.16,i.uv.y)*(1-smoothstep(.34,1,i.uv.y));
      body*=lerp(.55,1,smoothstep(.22,.74,noise));
      alpha=i.color.a*body*fade*_MistGain;
      // Wet, cool shadow hue from the surrounding world; sunlight lifts only
      // the top edge of the bank rather than making it a uniform gray box.
      half3 mist=lerp(_AmiriHazeColor.rgb,half3(.34,.55,.57),.22*_AmiriGrade.y);
      half lit=smoothstep(.28,.92,i.uv.y)*_AmiriSunDirection.w;
      col=lerp(mist,_AmiriShaftColor.rgb,lit*.13);
   } else if(i.meta.x>1.5){
      half disc=1-smoothstep(.12,.95,length(i.uv*2-1));
      alpha=i.color.a*disc*disc*fade*_ShaftGain*_AmiriSunDirection.w;
      col=_AmiriShaftColor.rgb*1.12;
   } else {
      half lateral=1-smoothstep(.10,.96,abs(i.uv.x*2-1));
      half along=smoothstep(0,.19,i.uv.y)*(1-smoothstep(.67,1,i.uv.y));
      alpha=i.color.a*lateral*lateral*along*fade*_ShaftGain*_AmiriSunDirection.w*lerp(.60,1,noise);
      col=lerp(_AmiriHazeColor.rgb,_AmiriShaftColor.rgb,.77)*1.07;
      if(_SkyCanopyMode>.5){
        alpha*=1.16;col=lerp(_AmiriSkyMist.rgb,_AmiriShaftColor.rgb,.91)*1.20;
      }
   }
   clip(alpha-.004);
   return half4(AmiriColorGrade(MixFog(col,i.fog)),saturate(alpha));
 }
 ENDHLSL
 }
 }
}
