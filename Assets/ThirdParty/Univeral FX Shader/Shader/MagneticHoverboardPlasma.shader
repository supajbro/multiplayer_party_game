Shader "VFX/Magnetic Hoverboard Plasma"
{
    Properties
    {
        [HDR] _CoreColor ("Deep Plasma", Color) = (0.015,0.16,0.28,1)
        [HDR] _VeinColor ("Electrical Veins", Color) = (0.4,2.3,3.2,1)
        [HDR] _RimColor ("Cyan Rim", Color) = (0.08,1.2,1.8,1)
        _PatternScale ("Plasma Cell Scale", Range(1,12)) = 4.5
        _Speed ("Flow Speed", Range(0,3)) = 0.45
        _VeinWidth ("Vein Width", Range(0.01,0.25)) = 0.09
        _Intensity ("Brightness", Range(0,5)) = 1
        _Opacity ("Opacity", Range(0,1)) = 1
        [Toggle] _HaloMode ("Billboard Halo (quad only)", Float) = 0
        _PreviewTime ("Preview Time (-1 uses game time)", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor, _VeinColor, _RimColor;
                float _PatternScale, _Speed, _VeinWidth, _Intensity, _HaloMode, _PreviewTime, _Opacity;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 local:TEXCOORD0; float3 normalWS:TEXCOORD1; float3 positionWS:TEXCOORD2; float2 uv:TEXCOORD3; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                if (_HaloMode > 0.5)
                {
                    float3 center = TransformObjectToWorld(float3(0,0,0));
                    float2 size = float2(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21));
                    world = center + UNITY_MATRIX_V[0].xyz * v.positionOS.x * size.x + UNITY_MATRIX_V[1].xyz * v.positionOS.y * size.y;
                }
                o.positionCS = TransformWorldToHClip(world);
                o.positionWS = world; o.local = v.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS); o.uv = v.uv;
                return o;
            }
            float hash(float3 p) { p = frac(p * .3183099 + .13); p *= 17; return frac(p.x*p.y*p.z*(p.x+p.y+p.z)); }
            float noise(float3 p)
            {
                float3 i=floor(p), f=frac(p); f=f*f*(3-2*f);
                return lerp(lerp(lerp(hash(i),hash(i+float3(1,0,0)),f.x),lerp(hash(i+float3(0,1,0)),hash(i+float3(1,1,0)),f.x),f.y),lerp(lerp(hash(i+float3(0,0,1)),hash(i+float3(1,0,1)),f.x),lerp(hash(i+float3(0,1,1)),hash(i+1),f.x),f.y),f.z);
            }
            half4 frag(Varyings i):SV_Target
            {
                if (_HaloMode > .5)
                {
                    float r=length(i.uv*2-1);
                    float glow=exp(-r*r*5.5)*smoothstep(1, .65, r);
                    return half4(_RimColor.rgb * glow * .23 * _Intensity * _Opacity, 0);
                }
                float t=(_PreviewTime >= 0 ? _PreviewTime : _Time.y)*_Speed;
                float3 p=normalize(i.local)*_PatternScale + float3(t*.6,-t,t*.3);
                float3 warp=float3(noise(p*.8+t*.2),noise(p*.8+12.7),noise(p*.8+31.4));
                float n=noise(p+warp*1.6)+noise(p*2.1-warp+t*.3)*.22;
                float vein=1-smoothstep(_VeinWidth*.25,_VeinWidth,abs(n-.58));
                float rim=pow(1-saturate(dot(normalize(i.normalWS),GetWorldSpaceNormalizeViewDir(i.positionWS))),3);
                float clouds=noise(p*1.5+4);
                float3 color=_CoreColor.rgb*(.55+clouds*1.6) + _VeinColor.rgb*vein*(.4+clouds*.6) + _RimColor.rgb*rim;
                return half4(color*_Intensity*_Opacity, .96*_Opacity);
            }
            ENDHLSL
        }
    }
}
