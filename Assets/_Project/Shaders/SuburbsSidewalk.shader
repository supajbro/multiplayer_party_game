Shader "Couch Guys/Suburbs Sidewalk"
{
    Properties
    {
        _BaseColor("Tint", Color) = (1,1,1,1)
        _DetailTex("Fine concrete grain", 2D) = "gray" {}
        _GrainStrength("Grain strength", Range(0,0.1)) = 0.035
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_DetailTex); SAMPLER(sampler_DetailTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _GrainStrength;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half fog : TEXCOORD2; half4 color : COLOR; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS=TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS=TransformWorldToHClip(output.positionWS);
                output.normalWS=TransformObjectToWorldNormal(input.normalOS);
                output.fog=ComputeFogFactor(output.positionCS.z);
                output.color=input.color;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                Light light=GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 normal=normalize(input.normalWS);
                half3 illumination=SampleSH(normal) + light.color * saturate(dot(normal,light.direction)) * lerp(0.35h,1.0h,light.shadowAttenuation);
                half grain=(SAMPLE_TEXTURE2D(_DetailTex,sampler_DetailTex,input.positionWS.xz*1.5).r-0.5h)*_GrainStrength;
                half3 colour=input.color.rgb*_BaseColor.rgb*(1+grain)*illumination;
                return half4(MixFog(colour,input.fog),1);
            }
            ENDHLSL
        }
    }
}
