Shader "Couch Guys/VFX/Healing Glow"
{
    Properties
    {
        [HDR] _Tint ("Healing green", Color) = (.12,1,.35,.7)
        _Billboard ("Face camera", Float) = 1
        _Softness ("Falloff", Range(1,8)) = 3
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Billboard, _Softness;
            CBUFFER_END
            struct A { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct V { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            V Vert(A v)
            {
                V o;
                float3 world=TransformObjectToWorld(v.positionOS.xyz);
                if (_Billboard > .5)
                {
                    float3 centre=TransformObjectToWorld(float3(0,0,0));
                    float sx=length(GetObjectToWorldMatrix()._m00_m10_m20);
                    float sy=length(GetObjectToWorldMatrix()._m01_m11_m21);
                    world=centre+UNITY_MATRIX_I_V._m00_m10_m20*v.positionOS.x*sx+UNITY_MATRIX_I_V._m01_m11_m21*v.positionOS.y*sy;
                    // Place the halo behind the body, never as a green veil over the face.
                    world-=UNITY_MATRIX_I_V._m02_m12_m22*.32;
                }
                o.positionCS=TransformWorldToHClip(world);o.uv=v.uv;return o;
            }
            half4 Frag(V i):SV_Target
            {
                float2 p=i.uv*2-1;
                float d=dot(p,p);
                float glow=pow(saturate(1-d),_Softness);
                return half4(_Tint.rgb*glow,0);
            }
            ENDHLSL
        }
    }
}
