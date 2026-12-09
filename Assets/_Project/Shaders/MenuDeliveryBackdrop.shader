Shader "Couch Guys/UI/Delivery Backdrop"
{
    Properties
    {
        _PatternTex ("Delivery icon pattern", 2D) = "black" {}
        _EdgeColor ("Navy edges", Color) = (0.025, 0.105, 0.18, 1)
        _CenterColor ("Teal center", Color) = (0.055, 0.40, 0.47, 1)
        _BandColor ("Sweeping curves", Color) = (0.08, 0.36, 0.46, 1)
        _PatternColor ("Icon outlines", Color) = (0.26, 0.47, 0.57, 1)
        _AccentColor ("Delivery arrows", Color) = (0.48, 0.40, 0.15, 1)
        _PatternOpacity ("Icon opacity", Range(0, 1)) = 0.32
        _BandOpacity ("Curve opacity", Range(0, 1)) = 0.25
        _PatternScale ("Icon pattern scale", Range(0.3, 3)) = 1
        _DriftSpeed ("Icon drift XY", Vector) = (0.003, 0.0015, 0, 0)
        _PulseStrength ("Glow pulse strength", Range(0, 0.3)) = 0.05
        _PulseSpeed ("Glow pulse speed", Range(0, 2)) = 0.35
        _AnimationTime ("Animation clock", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Background" }
        Pass
        {
            Name "DeliveryBackdrop"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 screen : TEXCOORD0; };
            TEXTURE2D(_PatternTex); SAMPLER(sampler_PatternTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _EdgeColor, _CenterColor, _BandColor, _PatternColor, _AccentColor;
                float4 _DriftSpeed;
                float _PatternOpacity, _BandOpacity, _PatternScale, _PulseStrength;
                float _PulseSpeed, _AnimationTime;
            CBUFFER_END
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.screen = ComputeScreenPos(output.positionCS);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.screen.xy / input.screen.w;
                float aspect = _ScaledScreenParams.x / _ScaledScreenParams.y;
                float2 p = (uv - float2(0.64, 0.36)) * float2(aspect, 1);
                float pulse = 1 + sin(_AnimationTime * _PulseSpeed) * _PulseStrength;
                float glow = saturate(exp2(-dot(p, p) * 4.2) * pulse);
                float3 color = lerp(_EdgeColor.rgb, _CenterColor.rgb, glow);

                // Broad graphic sweeps; the backdrop has no horizon or floor geometry.
                float curve = uv.x * 0.70 + sin(uv.x * 2.6) * 0.12;
                float phase = sin(_AnimationTime * 0.08) * 0.012;
                float distance = min(abs(uv.y - curve - phase), min(abs(uv.y - curve + 0.55 - phase), abs(uv.y - curve - 0.43 - phase)));
                float band = 1 - smoothstep(0.025, 0.029, distance);
                color = lerp(color, _BandColor.rgb, band * _BandOpacity);

                float2 patternUV = uv * float2(aspect, 1) * _PatternScale - _DriftSpeed.xy * _AnimationTime;
                float2 pattern = SAMPLE_TEXTURE2D(_PatternTex, sampler_PatternTex, patternUV).rg;
                float quiet = smoothstep(0.24, 0.62, uv.y);
                color = lerp(color, _PatternColor.rgb, pattern.r * _PatternOpacity * quiet);
                color = lerp(color, _AccentColor.rgb, pattern.g * _PatternOpacity * 1.3);

                float2 halo = (uv - float2(0.64, 0.235)) / float2(0.42, 0.10);
                color += float3(0.015, 0.08, 0.09) * exp2(-dot(halo, halo) * 2) * pulse;
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
