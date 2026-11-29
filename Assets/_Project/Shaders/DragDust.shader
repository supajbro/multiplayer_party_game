Shader "Couch Guys/Drag Dust"
{
    Properties
    {
        _Tint ("Light tint", Color) = (0.94, 0.82, 0.60, 1)
        _Shade ("Shadow tint", Color) = (0.69, 0.53, 0.32, 1)
        [Enum(Puff, 0, Wisp, 1, Debris, 2)] _Shape ("Shape", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half4 _Shade;
                half _Shape;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            float Puff(float2 p)
            {
                float crown = length((p - float2(-.10, .11)) * float2(1.04, 1.04)) - .62;
                float right = length((p - float2(.43, -.22)) * float2(1, 1.16)) - .46;
                float left = length((p - float2(-.55, -.29)) * float2(1, 1.14)) - .37;
                return min(crown, min(right, left));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2 - 1;
                float coverage;
                float light;
                if (_Shape < .5)
                {
                    float d = Puff(p);
                    coverage = 1 - smoothstep(-.055, .065, d);
                    light = smoothstep(-.38, .30, p.y - p.x * .24);
                }
                else if (_Shape < 1.5)
                {
                    // The elongated axis of the stretched billboard follows particle velocity.
                    float width = .59 * (1 - abs(p.y));
                    float curve = .13 * (p.y * p.y - .45);
                    coverage = (1 - smoothstep(width * .32, width + .1, abs(p.x - curve))) *
                        (1 - smoothstep(.35, .98, abs(p.y)));
                    light = .72;
                }
                else
                {
                    float2 chip = p * float2(1, 1.27);
                    float d = max(length(chip) - .76, abs(chip.x * .55 + chip.y * .82) - .63);
                    coverage = 1 - smoothstep(-.045, .07, d);
                    light = smoothstep(-.06, .03, p.y - p.x * .35);
                }

                half3 color = lerp(_Shade.rgb, _Tint.rgb, light) * input.color.rgb;
                return half4(color, coverage * _Tint.a * input.color.a);
            }
            ENDHLSL
        }
    }
}
