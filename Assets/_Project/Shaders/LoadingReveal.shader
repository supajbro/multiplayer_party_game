Shader "CouchGuys/UI/LoadingReveal"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Progress ("Reveal", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Progress;
            struct Varyings
            {
                float4 position : SV_POSITION;
                fixed4 color : COLOR;
            };

            Varyings vert(float4 position : POSITION, fixed4 color : COLOR)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(position);
                output.color = color;
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                float2 center = _ScreenParams.xy * 0.5;
                float t = lerp(_Progress, smoothstep(0.0, 1.0, _Progress), 0.5);
                float radius = lerp(-1.0, length(center) + 1.0, t);
                input.color.a *= smoothstep(-1.0, 1.0, distance(input.position.xy, center) - radius);
                return input.color;
            }
            ENDCG
        }
    }
}
