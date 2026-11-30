Shader "CouchGuys/Environment/ParkFountainStream"
{
    Properties
    {
        _FlowTime ("Cycle Time", Float) = 0
        _Pressure ("Pressure", Range(0,1)) = 0
        _FlowStrength ("Flow Strength", Range(0,1)) = 1
        _FlowHead ("Leading Water Edge", Float) = 1.05
        _FlowTail ("Trailing Water Edge", Float) = -0.05
        _Jitter ("Surface Motion", Float) = 0.06
        _Opacity ("Opacity", Range(0,1)) = 0.85
        _DeepTint ("Water", Color) = (0.035,0.48,0.78,1)
        _ShallowTint ("Highlights", Color) = (0.58,0.95,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _FlowTime, _Pressure, _Jitter, _Opacity;
                float _FlowStrength, _FlowHead, _FlowTail;
                half4 _DeepTint, _ShallowTint;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
            };
            Varyings vert(Attributes input)
            {
                float v = input.uv.y;
                float wave = sin(6.283185 * (input.uv.x * 3 + v * 2.5 - _FlowTime * 1.25));
                float envelope = smoothstep(0,.14,v) * (1-smoothstep(.82,1,v));
                input.positionOS.xyz += input.normalOS * wave * _Jitter * envelope;
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                float u = input.uv.x;
                float v = input.uv.y;
                float stripe = sin(6.283185 * (u * 5 + .17 * sin(v * 12 - _FlowTime * 6.283185)));
                float streak = smoothstep(.37,.94,stripe);
                float bands = .5 + .5 * sin(6.283185 * (v * 7.5 - _FlowTime * 2 + .27 * stripe));
                float rim = pow(saturate(1 - dot(normalize(input.normalWS),
                    GetWorldSpaceNormalizeViewDir(input.positionWS))), 2.7);
                float foam = smoothstep(.87,1,v) * (.36 + .34 * _Pressure);
                float pattern = saturate(.19 + .31 * rim + streak * (.28 + bands * .30) + foam);
                half3 colour = lerp(_DeepTint.rgb, _ShallowTint.rgb, pattern);
                float glint = smoothstep(.85,.99,stripe) * smoothstep(.44,.94,bands);
                colour = lerp(colour, half3(.87,.99,1), glint * (.37 + .44 * _Pressure));
                float alpha = _Opacity * saturate(.64 + .31 * pattern + _Pressure * .20);
                // Water fills from the nozzle and drains along the same path after shutoff.
                float flowing = (1 - smoothstep(_FlowHead - .04, _FlowHead + .04, v)) *
                    smoothstep(_FlowTail - .04, _FlowTail + .04, v);
                alpha *= _FlowStrength * flowing;
                return half4(MixFog(colour, input.fog), alpha);
            }
            ENDHLSL
        }
    }
}
