Shader "Couch Guys/UI/RobotPortrait"
{
    Properties
    {
        [PerRendererData] _MainTex ("Portrait", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Vertex { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 colour : COLOR; };
            struct Pixel { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 colour : COLOR; };
            Pixel vert(Vertex v)
            {
                Pixel o;
                o.pos = UnityObjectToClipPos(v.pos);
                o.uv = v.uv;
                o.colour = v.colour;
                return o;
            }
            half4 frag(Pixel i) : SV_Target
            {
                half4 p = tex2D(_MainTex,i.uv);
                // Neutral bright panels carry the paint. Preserve the cyan eyes and dark glass.
                half light = max(p.r, max(p.g, p.b));
                half chroma = max(0, max(p.g,p.b) - p.r);
                half panel = smoothstep(0.12, 0.55, light) * (1 - smoothstep(0.19, 0.5, chroma));
                p.rgb *= lerp(half3(1,1,1), i.colour.rgb, panel);
                p.a *= i.colour.a;
                return p;
            }
            ENDCG
        }
    }
}

