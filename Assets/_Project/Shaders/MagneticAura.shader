Shader "CouchGuys/Magnetic Aura"
{
    Properties
    {
        _Intensity ("Intensity", Float) = 1.4
        [HideInInspector] _AuraTint ("Aura Tint", Color) = (0.045, 0.74, 1, 0.85)
        [HideInInspector] _AuraAnimation ("Fade, Pulse Phase, Wave Time", Vector) = (1, 0, 0, 0)
        [HideInInspector] _AuraMode ("Mode", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half _Intensity, _AuraMode;
            half4 _AuraTint;
            float4 _AuraAnimation;

            struct Input
            {
                float4 vertex : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Output
            {
                float4 vertex : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Output vert(Input v)
            {
                Output o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                if (_AuraMode == 2)
                {
                    // Keep both contacts readable for each camera without making the effect camera-owned.
                    float3 origin = UnityObjectToViewPos(float3(0, 0, 0));
                    float scale = length(unity_ObjectToWorld._m00_m10_m20);
                    o.vertex = mul(UNITY_MATRIX_P, float4(origin + float3((v.uv - .5) * scale, .058), 1));
                }
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            half3 Ribbon(float2 uv, half3 cyan, half3 ice)
            {
                float x = uv.x;
                float across = uv.y * 2 - 1;
                float envelope = saturate(4 * x * (1 - x));
                float distanceToHead = x - _AuraAnimation.y;
                float packet = smoothstep(-.29, -.055, distanceToHead) *
                    (1 - smoothstep(-.025, .09, distanceToHead));
                float spread = lerp(.37, .92, envelope) * (1 + .16 * packet);
                float edge = abs(across) / spread;
                float core = 1 - smoothstep(.022, .12 + .14 * packet, edge);
                float ribbon = pow(saturate(1 - edge), 1.25);
                float curl = sin(x * 13.5 - _AuraAnimation.z * 1.18) * envelope * .67;
                float filament = (1 - smoothstep(.018, .082, abs(across - curl))) * envelope;
                float flow = .69 + .31 * sin(x * 23 - _AuraAnimation.z * 2.35);
                return cyan * (.61 * ribbon * flow + .28 * filament + .34 * packet * ribbon) +
                    lerp(cyan, ice, .78) * core * (.56 + .58 * packet);
            }

            half3 Contact(float2 p, half3 cyan, half3 ice)
            {
                float radius = length(p);
                float pulse = _AuraAnimation.y;
                float halo = pow(saturate(1 - radius), 2.7);
                float core = 1 - smoothstep(.035, .25, radius);
                float angular = cos(atan2(p.y, p.x) * 4.0 + _AuraAnimation.z * .4);
                float rim = (1 - smoothstep(.018, .077, abs(radius - (.49 + pulse * .11)))) *
                    (.54 + .46 * angular);
                return cyan * (halo * (.63 + .59 * pulse) + rim * (.35 + .28 * pulse)) +
                    ice * core * (.80 + .40 * pulse);
            }

            half3 Ring(float2 p, half3 cyan, half3 ice)
            {
                float radius = length(p);
                float phase = _AuraAnimation.y;
                float angle = atan2(p.y, p.x) * .15915494 + 1;
                float segment = 1 - smoothstep(.35, .42, abs(frac(angle * 12) - .5));
                float sweep = .46 + .54 * pow(.5 + .5 * cos(angle * 12.5664 - _AuraAnimation.z), 2);
                float diameter = min(length(unity_ObjectToWorld._m00_m10_m20),
                                     length(unity_ObjectToWorld._m01_m11_m21));
                // Keep the band slender as its footprint scales up for a sled.
                float widthScale = sqrt(max(1, diameter * .63));
                float expanding = abs(radius - lerp(.64, .92, phase)) * widthScale;
                float band = 1 - smoothstep(.014, .039, expanding);
                float soft = 1 - smoothstep(.028, .11, expanding);
                float guide = 1 - smoothstep(.007, .021, abs(radius - .94) * widthScale);
                float life = smoothstep(0, .13, phase) * (1 - smoothstep(.56, 1, phase));
                return cyan * (guide * (.044 + .074 * segment) + soft * .14 * life * sweep) +
                    lerp(cyan, ice, .30) * band * segment * life * sweep * .68;
            }

            half4 frag(Output i) : SV_Target
            {
                half3 cyan = _AuraTint.rgb;
                half3 ice = lerp(cyan, half3(.70, .95, 1), .60);
                float2 p = i.uv * 2 - 1;
                half3 light;
                if (_AuraMode < .5)
                {
                    half edge = saturate(1 - abs(p.y));
                    light = i.color.rgb * i.color.a * edge * edge;
                    return half4(light * (_Intensity * _AuraAnimation.x), 0);
                }
                if (_AuraMode < 1.5)
                    light = Ribbon(i.uv, cyan, ice);
                else if (_AuraMode < 2.5)
                    light = Contact(p, cyan, ice);
                else if (_AuraMode < 3.5)
                    light = Ring(p, cyan, ice);
                else
                {
                    float chip = 1 - smoothstep(.25, .88, max(abs(p.x), abs(p.y) * 1.55));
                    light = lerp(cyan, ice, .22) * chip * .88 * i.color.a;
                }
                return half4(light * (_Intensity * _AuraTint.a * _AuraAnimation.x), 0);
            }
            ENDCG
        }
    }
}
