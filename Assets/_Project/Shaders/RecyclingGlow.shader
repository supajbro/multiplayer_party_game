Shader "Couch Guys/Recycling Glow"
{
    Properties
    {
        [HDR] _Color("Glow colour", Color) = (.25,1,.015,1)
        _Intensity("Intensity", Range(0,5)) = 1.5
        _Opacity("Opacity", Range(0,1)) = .25
        _Disc("Soft disc / particle", Float) = 0
        _Speed("Rise speed", Range(0,3)) = .6
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 positionOS:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct V { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float _Intensity, _Opacity, _Disc, _Speed;
            CBUFFER_END
            V vert(A a) { V o; o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.uv=a.uv;o.color=a.color;return o; }
            half4 frag(V i):SV_Target
            {
                float radial=pow(saturate(1-length(i.uv*2-1)),2);
                float height=saturate(i.uv.y);
                float strands=.65+.35*sin(i.uv.x*50+sin(i.uv.x*19)*2-_Time.y*_Speed*3-height*9);
                float plume=pow(1-height,2)*smoothstep(0,.2,height)*strands;
                float alpha=lerp(plume,radial,saturate(_Disc));
                return half4(_Color.rgb*_Intensity,alpha*_Opacity*i.color.a);
            }
            ENDHLSL
        }
    }
}
