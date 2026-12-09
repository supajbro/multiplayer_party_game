Shader "CouchGuys/Jetpack Smoke URP"
{
    Properties
    {
        _BaseMap("War FX smoke loop and alpha mask", 2D) = "white" {}
        _ScrollSpeed("Cloud scroll speed", Float) = .35
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float _ScrollSpeed;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS=TransformObjectToHClip(v.positionOS.xyz);
                o.color=v.color; o.uv=v.uv;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                half mask=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).a;
                half cloud=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv-float2(0,_Time.y*_ScrollSpeed)).r;
                return half4(i.color.rgb*lerp(.72h,1.h,cloud),i.color.a*mask*lerp(.55h,1.h,cloud));
            }
            ENDHLSL
        }
    }
}
