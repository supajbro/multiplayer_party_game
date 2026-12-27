Shader "Couch Guys/UI/Logo Video"
{
    Properties { [PerRendererData] _MainTex ("Color and opacity", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Vertex { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Output { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Output vert(Vertex v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.pos);
                o.uv = v.uv * float2(0.5, 1);
                o.color = v.color;
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                // Both halves share one decoder and clock. Remotion composites on black in sRGB.
                half3 rgb = tex2D(_MainTex, i.uv).rgb;
                half mask = tex2D(_MainTex, i.uv + float2(0.5, 0)).r;
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb = LinearToGammaSpace(rgb);
                    mask = LinearToGammaSpace(half3(mask, mask, mask)).r;
                #endif
                rgb = saturate(rgb / max(mask, 0.01h));
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb = GammaToLinearSpace(rgb);
                #endif
                return half4(rgb, saturate((mask - 0.01h) / 0.98h)) * i.color;
            }
            ENDCG
        }
    }
}
