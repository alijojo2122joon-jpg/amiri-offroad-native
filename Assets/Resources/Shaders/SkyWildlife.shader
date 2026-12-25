Shader "Amiri/SkyWildlife" {
    SubShader {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass {
            Name "WildlifeDiffuse"
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Shaders/VehicleLighting.hlsl"
            #include "Assets/Shaders/WorldLighting.hlsl"
            struct Attributes {
                float4 positionOS:POSITION;
                float3 normalOS:NORMAL;
                half4 color:COLOR;
            };
            struct Varyings {
                float4 positionCS:SV_POSITION;
                half3 color:COLOR;
                half3 normalWS:TEXCOORD0;
                float3 world:TEXCOORD1;
                half fog:TEXCOORD2;
            };
            Varyings vert(Attributes i) {
                Varyings o;
                o.positionCS=TransformObjectToHClip(i.positionOS.xyz);
                o.world=TransformObjectToWorld(i.positionOS.xyz);
                o.normalWS=TransformObjectToWorldNormal(i.normalOS);
                o.color=i.color.rgb;
                o.fog=ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(Varyings i):SV_Target {
                half3 n=normalize(i.normalWS);
                half3 scene=max(AmiriWorldLight(n),half3(0,0,0));
                // Preserve ambient/sun intensity (including real darkness at
                // night) while reducing the terrain's green/grey hue cast on fur.
                // A small native scene tint remains, not an emissive material.
                half energy=dot(scene,half3(.2126,.7152,.0722));
                half3 diffuse=lerp(energy.xxx,scene,.18);
                half3 color=i.color*(diffuse+AmiriHeadlamps(i.world,n));
                return half4(AmiriWorldFog(color,i.fog,i.world),1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
