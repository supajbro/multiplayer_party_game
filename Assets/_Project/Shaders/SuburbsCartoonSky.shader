Shader "Couch Guys/Suburbs Cartoon Sky"
{
    Properties
    {
        [NoScaleOffset] _CloudMap ("Cloud shapes (R coverage, G shade)", 2D) = "black" {}
        _ZenithColor ("Blue overhead", Color) = (0.13,0.49,0.88,1)
        _HorizonColor ("Blue horizon", Color) = (0.68,0.85,0.96,1)
        _GroundColor ("Below horizon", Color) = (0.52,0.67,0.74,1)
        _CloudColor ("Cloud sunlight", Color) = (1,0.98,0.93,1)
        _CloudShadow ("Cloud underside", Color) = (0.65,0.76,0.91,1)
        [IntRange] _CloudScale ("Cloud repeats around horizon", Range(1,6)) = 4
        _CloudOpacity ("Cloud opacity", Range(0,1)) = 1
        _Wind ("Wind UV per second (XY)", Vector) = (0.002,0.0007,0,0)
        _CloudOffset ("Cloud starting offset (XY)", Vector) = (0.13,0.08,0,0)
        _HorizonFade ("Cloud horizon fade", Range(0.02,0.5)) = 0.08
        _Exposure ("Exposure", Range(0.2,2)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_CloudMap); SAMPLER(sampler_CloudMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor, _HorizonColor, _GroundColor, _CloudColor, _CloudShadow;
                float4 _Wind, _CloudOffset;
                float _CloudScale;
                half _CloudOpacity, _HorizonFade, _Exposure;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION; float3 direction:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }
            half4 Frag(Varyings input):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 direction = normalize(input.direction);
                half height = saturate(direction.y);
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, sqrt(height));
                sky = lerp(_GroundColor.rgb, sky, smoothstep(-0.15,0.015,direction.y));
                // Longitude keeps the puffs upright instead of stretching a flat plane into rows.
                // Whole repeats close the longitude seam. Clear poles avoid pinching the artwork.
                float repeats = max(1.0, floor(_CloudScale + 0.5));
                float2 uv = float2(atan2(direction.z,direction.x) * (0.5 / PI) * repeats, -height * 1.1);
                // frac keeps the wind offset small during long sessions. Repeat sampler is seamless.
                uv += frac(_Time.y * _Wind.xy) + _CloudOffset.xy;
                // Correct longitude derivatives before mip selection: no blurry meridian stripe.
                float2 uvDx = ddx(uv), uvDy = ddy(uv);
                uvDx.x -= round(uvDx.x / repeats) * repeats;
                uvDy.x -= round(uvDy.x / repeats) * repeats;
                half2 cloud = SAMPLE_TEXTURE2D_GRAD(_CloudMap,sampler_CloudMap,uv,uvDx,uvDy).rg;
                half coverage = cloud.r * smoothstep(0.015,_HorizonFade,direction.y)
                    * (1.0h-smoothstep(0.60h,0.82h,height)) * _CloudOpacity;
                half3 cloudColor = lerp(_CloudColor.rgb,_CloudShadow.rgb,cloud.g);
                return half4(lerp(sky,cloudColor,coverage) * _Exposure,1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
