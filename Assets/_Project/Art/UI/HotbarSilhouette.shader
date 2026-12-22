Shader "CouchGuys/UI/Hotbar Silhouette"
{
    Properties
    {
        [PerRendererData] _MainTex ("Item sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 0.96, 0.85, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;

            struct Vertex
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            Varyings vert(Vertex input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color * _Color;
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                fixed4 tint = input.color;
                fixed4 sprite = tex2D(_MainTex, input.uv);
                // Keep the darkest seams legible on similar silhouettes such as repair items.
                half lightness = max(sprite.r, max(sprite.g, sprite.b));
                tint.rgb *= lerp(0.48, 1.0, smoothstep(0.035, 0.12, lightness));
                tint.a *= sprite.a;
                return tint;
            }
            ENDCG
        }
    }
}
