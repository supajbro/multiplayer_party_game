Shader "Couch Guys/Suburbs Soft Cumulus Sky"
{
    Properties
    {
        [NoScaleOffset] _CloudMap ("Authored cloud panorama (RGBA)", 2D) = "black" {}
        _ZenithColor ("Blue overhead", Color) = (0.025,0.36,0.80,1)
        _HorizonColor ("Blue horizon", Color) = (0.47,0.70,0.94,1)
        _GroundColor ("Below horizon", Color) = (0.52,0.67,0.74,1)
        _CloudTint ("Cloud colour tint", Color) = (1,1,1,1)
        _CloudBrightness ("Cloud brightness", Range(0.5,2)) = 1.18
        _CloudContrast ("Cloud volume contrast", Range(0.8,1.5)) = 1.12
        _CloudOpacity ("Cloud opacity", Range(0,1)) = 1
        [IntRange] _CloudRepeats ("Cloud distribution wraps", Range(1,2)) = 2
        _Rotation ("Cloud starting rotation (degrees)", Range(-180,180)) = -20
        _WindSpeed ("Cloud drift (turns per second)", Range(-0.001,0.001)) = 0.00015
        _CloudLatitudeScale ("Cloud vertical sizing", Range(0.5,3)) = 1.35
        _CloudLatitudeOffset ("Cloud vertical placement", Range(-0.2,0.6)) = 0.08
        _DistantOpacity ("Distant cloud haze", Range(0,0.6)) = 0.16
        _Exposure ("Sky exposure", Range(0.2,2)) = 1.1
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
                half4 _ZenithColor, _HorizonColor, _GroundColor, _CloudTint;
                float _Rotation, _WindSpeed, _CloudLatitudeScale, _CloudLatitudeOffset, _CloudRepeats;
                half _CloudBrightness, _CloudContrast, _CloudOpacity, _DistantOpacity, _Exposure;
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
            // Longitude wraps but mip gradients must not jump by a whole texture at its meridian.
            half4 ReadCloud(float2 uv)
            {
                float2 dx = ddx(uv), dy = ddy(uv);
                dx.x -= round(dx.x); dy.x -= round(dy.x);
                half4 cloud = SAMPLE_TEXTURE2D_GRAD(_CloudMap,sampler_CloudMap,uv,dx,dy);
                // The authoring margins are transparent. Fade their last texels as a further guard
                // against tiny generated alpha residue and clamped top/bottom mip bleed.
                float u = frac(uv.x);
                cloud.a *= smoothstep(0,0.02,u) * smoothstep(0,0.02,1-u)
                    * smoothstep(0,0.025,uv.y) * (1-smoothstep(0.975,1,uv.y));
                return cloud;
            }
            half4 Frag(Varyings input):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 direction = normalize(input.direction);
                float height = saturate(direction.y);
                float latitude = asin(clamp(direction.y,-1,1)) * (2.0 / PI);
                float longitude = 0.5 - atan2(direction.z,direction.x) * (0.5 / PI);
                float drift = frac(_Time.y * _WindSpeed);
                float repeats = clamp(floor(_CloudRepeats+0.5),1,2);
                float u = (longitude + _Rotation / 360.0 + drift) * repeats;
                half3 sky = lerp(_HorizonColor.rgb,_ZenithColor.rgb,sqrt(height));
                sky = lerp(_GroundColor.rgb,sky,smoothstep(-0.15,0.015,direction.y));
                half horizon = smoothstep(0.0,0.04,direction.y);
                // Small distant formations soften into the existing region fog at the horizon.
                half4 distant = ReadCloud(float2(longitude*2 + 0.37 + drift*0.6,latitude*7 + 0.2));
                half3 distantColour = lerp(_HorizonColor.rgb,distant.rgb * _CloudBrightness,0.45h);
                sky = lerp(sky,distantColour,distant.a * _DistantOpacity * horizon);
                // Broad authored banks span two half-domes to retain the source-art proportions.
                half4 cloud = ReadCloud(float2(u,latitude*_CloudLatitudeScale + _CloudLatitudeOffset));
                half3 colour = max(0,(cloud.rgb-0.35h)*_CloudContrast+0.35h) * _CloudTint.rgb * _CloudBrightness;
                return half4(lerp(sky,colour,cloud.a * _CloudOpacity * horizon) * _Exposure,1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
