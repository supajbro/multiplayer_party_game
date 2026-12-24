Shader "Couch Guys/Cartoon Blood"
{
    Properties
    {
        [Enum(Bead,0,Splash,1,Mist,2)] _Shape("Shape", Float) = 0
        _Gloss("Wet highlight", Range(0,1)) = 0.22
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Shape;
                float _Gloss;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            float hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float noise2D(float2 p)
            {
                float2 cell = floor(p), t = frac(p);
                t *= t * (3 - 2*t);
                return lerp(lerp(hash(cell), hash(cell+float2(1,0)), t.x),
                            lerp(hash(cell+float2(0,1)), hash(cell+1), t.x), t.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2 - 1;
                half4 c = i.color;
                if (_Shape > 1.5)
                {
                    float n = .65*noise2D(p*4) + .35*noise2D(p*11);
                    c.a *= saturate(1 - dot(p,p)) * smoothstep(.18,.8,n);
                    return c;
                }

                // Pinch the trailing edge, leaving a rounded leading bead.
                float2 q = p;
                q.y /= .75 - .32*p.x;
                if (_Shape > .5)
                {
                    float2 seed = p*float2(4,2) + c.r*19;
                    q.y += .18*(1-p.x*p.x)*sin(seed.x);
                    q.y /= .28 + .84*noise2D(seed) + .15*noise2D(seed*3);
                }
                float r2 = dot(q,q);
                float aa = max(.02, fwidth(r2));
                c.a *= saturate((.96-r2)/aa + .5);
                float dome = sqrt(saturate(1-r2));
                c.rgb *= .42 + .62*dome + .22*q.y;
                float2 glint = (q - float2(-.34,.4)) * float2(.68,1);
                c.rgb += _Gloss * half3(1,.62,.57) * smoothstep(0,.20,.20-dot(glint,glint));
                return c;
            }
            ENDHLSL
        }
    }
}
