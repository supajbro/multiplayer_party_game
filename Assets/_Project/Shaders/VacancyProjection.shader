Shader "CouchGuys/UI/VacancyProjection"
{
    Properties
    {
        [PerRendererData] _MainTex ("Dock atlas", 2D) = "white" {}
        _Scan ("Sweep brightness", Range(0,1)) = .42
        _Lines ("Moving scanline strength", Range(0,.3)) = .075
        _Shift ("Distortion in atlas pixels", Range(0,8)) = 4
        _Flicker ("Flicker strength", Range(0,.2)) = .032
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize, _ClipRect;
            float2 _CrewProjectionClock;
            float _Scan, _Lines, _Shift, _Flicker;
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 local : TEXCOORD1;
                float4 signal : TEXCOORD2;
            };
            Varyings vert(appdata_full v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.local = v.vertex.xy;
                o.color = v.color;
                float bay = floor(v.texcoord.x);
                o.uv = frac(v.texcoord.xy);
                float t = _CrewProjectionClock.x * (1 + .035 * bay) + 1.17 * bay;
                float flicker = .6 * sin(11.2*t) + .4 * sin(19.3*t);
                float burst = saturate(1 - abs(frac(t / 5.3) - .5) * 50);
                o.signal = float4(t, flicker, burst, floor(v.texcoord.y));
                return o;
            }
            fixed4 frag(Varyings i) : SV_Target
            {
                float motion = _CrewProjectionClock.y;
                float t = i.signal.x;
                float y = i.uv.y * _MainTex_TexelSize.w;
                float sweep = 1 - smoothstep(0, 31, abs(y - (frac(t / 3.15) * 500 - 50)));
                float scanline = sin(y * .48 - 5.4 * t);
                float band = 1 - smoothstep(5, 13, abs(y - 115 - 35 * sin(t * 6)));
                float2 uv = i.uv;
                uv.x += motion * i.signal.z * band * _Shift * _MainTex_TexelSize.x;
                half4 c = tex2D(_MainTex, uv) * i.color;
                // The white plus is the only neutral highlight on the cyan projection.
                half plus = i.signal.w * smoothstep(.45, .85, c.r);
                float light = sweep * _Scan + scanline * _Lines + i.signal.y * _Flicker;
                // Keep the dark visor and the white invitation symbol readable during a sweep.
                c.rgb += motion * light * (half3(.025, .16, .22) + c.rgb * .66) * (1 - c.r);
                c.rgb += motion * sweep * _Scan * half3(.26,.11,.03) * saturate(c.g - c.r);
                c.a *= 1 + motion * (light * .32 - .024);
                c.rgb = lerp(c.rgb, half3(1, .53, .06), plus);
                c.a = lerp(c.a, i.color.a, plus);
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.local, _ClipRect);
                #endif
                return saturate(c);
            }
            ENDCG
        }
    }
}
