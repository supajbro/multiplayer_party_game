Shader "Couch Guys/Suburbs Mowed Lawn"
{
    Properties
    {
        _BaseColor("Base Grass Colour", Color) = (0.40,0.60,0.20,1)
        _LightStripeColor("Light Stripe Colour", Color) = (0.48,0.65,0.25,1)
        _DarkStripeColor("Dark Stripe Colour", Color) = (0.30,0.48,0.15,1)
        _StripeWidth("Stripe Width", Float) = 3.5
        _StripeContrast("Stripe Contrast", Range(0,1)) = 0.14
        _DetailStrength("Grass Detail Strength", Range(0,1)) = 0.65
        _SurfaceDetail("Surface detail: R colour, GB normal", 2D) = "gray" {}
        _DetailTileSize("Detail Tile Size", Float) = 4
        _NormalStrength("Normal Strength", Range(0,1)) = 0.22
        [HideInInspector] _ChampionYard("Champion Yard", Vector) = (0,0,0,0)
        [HideInInspector] _ChampionFacing("Champion Facing", Vector) = (0,0,0,0)
        _LawnMask("Generated Contact Mask", 2D) = "black" {}
        _LawnMaskBounds("Mask bounds", Vector) = (0,0,0,0)
        _ContactStrength("Contact Strength", Range(0,1)) = 0.38
        _VergeGreen("Woodland Ground Green", Color) = (0.28,0.36,0.11,1)
        _VergeDry("Woodland Dry Patches", Color) = (0.43,0.40,0.17,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_SurfaceDetail); SAMPLER(sampler_SurfaceDetail);
            TEXTURE2D(_LawnMask); SAMPLER(sampler_LawnMask);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _LightStripeColor, _DarkStripeColor;
                half4 _VergeGreen, _VergeDry;
                float4 _LawnMaskBounds, _ChampionYard, _ChampionFacing;
                float _StripeWidth, _DetailTileSize;
                half _StripeContrast, _DetailStrength, _NormalStrength, _ContactStrength;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; half fog:TEXCOORD2; };
            float Hash21(float2 p) { p=frac(p*float2(123.34,456.21)); p+=dot(p,p+45.32); return frac(p.x*p.y); }
            float Noise(float2 p)
            {
                float2 i=floor(p), f=frac(p); f=f*f*(3-2*f);
                return lerp(lerp(Hash21(i),Hash21(i+float2(1,0)),f.x),lerp(Hash21(i+float2(0,1)),Hash21(i+1),f.x),f.y);
            }
            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs p=GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS=p.positionCS; output.positionWS=p.positionWS;
                output.normalWS=TransformObjectToWorldNormal(input.normalOS);
                output.fog=ComputeFogFactor(p.positionCS.z); return output;
            }
            half4 Frag(Varyings input):SV_Target
            {
                float2 world=input.positionWS.xz;
                half4 mask=SAMPLE_TEXTURE2D(_LawnMask,sampler_LawnMask,(world-_LawnMaskBounds.xy)*_LawnMaskBounds.zw);
                float stripeCoordinate=lerp(world.x,world.y,mask.g)/max(0.5,_StripeWidth);
                half stripeWave=sin(stripeCoordinate*3.14159265)*0.5h+0.5h;
                half woodland=mask.b;
                half3 albedo=lerp(_BaseColor.rgb,lerp(_DarkStripeColor.rgb,_LightStripeColor.rgb,stripeWave),_StripeContrast*mask.a*(1-woodland));
                half dry=smoothstep(.3h,.72h,Noise(world*.17+61));
                half3 rough=lerp(_VergeGreen.rgb,_VergeDry.rgb,dry*.7h);
                albedo=lerp(albedo,rough,woodland*.88h);
                half broad=Noise(world*0.065)-0.5h;
                half patches=Noise(world*0.63)-0.5h;
                // Crisp alternating mower passes confined to the winning front garden.
                float2 yardDelta = world - _ChampionYard.xy;
                float depth = dot(yardDelta, _ChampionFacing.xy);
                float across = dot(yardDelta, float2(_ChampionFacing.y, -_ChampionFacing.x));
                half insideYard = smoothstep(0.0, 0.35, min(_ChampionYard.z - abs(across),
                    min(depth - _ChampionFacing.z, _ChampionYard.w - depth)));
                half passColour = smoothstep(-0.2, 0.2, sin(across * 2.6));
                albedo = lerp(albedo, lerp(_DarkStripeColor.rgb, _LightStripeColor.rgb, passColour), insideYard * 0.86h);
                half unmanaged=(1-mask.a)*(1-woodland);
                albedo*=lerp(half3(1,1,1),lerp(half3(.77,.86,.8),half3(1.14,1.04,.84),dry),unmanaged);
                albedo*=1+broad*0.38h+patches*0.12h;
                // Broad sage variations break up open lawns without adding geometry.
                albedo=lerp(albedo,albedo*half3(.84h,.94h,1.10h),saturate(Noise(world*.11+37)-.42h)*.38h);
                half fade=saturate(1-distance(_WorldSpaceCameraPos,input.positionWS)/38);
                half3 detail=SAMPLE_TEXTURE2D(_SurfaceDetail,sampler_SurfaceDetail,world/max(0.5,_DetailTileSize)).rgb;
                albedo*=1+(detail.r-0.5h)*_DetailStrength*(0.32h+0.68h*fade);
                // Short-cut grass fibres fade before subpixel widths, avoiding distant shimmer.
                float2 bladeUV=world*18;
                float2 bladeCell=floor(bladeUV),blade=frac(bladeUV);
                float bend=(Hash21(bladeCell)-.5)*.45*blade.y;
                half fibre=exp(-pow((blade.x-.5+bend)*10,2))*sin(blade.y*3.14159265);
                half fibreFade=saturate(1-length(fwidth(world))*22)*fade;
                albedo*=1+(fibre-.18h)*.22h*fibreFade;
                half contact=mask.r*saturate(0.88h+broad*0.4h);
                albedo*=1-contact*_ContactStrength;
                // A narrow, irregular warm transition at hard edges; no extra decal pass.
                albedo=lerp(albedo,albedo*half3(0.87h,0.76h,0.53h),contact*contact*0.35h);
                half3 normalWS=normalize(input.normalWS+half3(detail.g*2-1,0,detail.b*2-1)*_NormalStrength*fade);
                Light sun=GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half diffuse=saturate(dot(normalWS,sun.direction));
                half occlusion=1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    occlusion=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS)).indirectAmbientOcclusion;
                #endif
                half3 ambient=max(SampleSH(normalWS),half3(.12h,.16h,.19h));
                half3 lighting=ambient*.52h*occlusion + sun.color*(.24h+diffuse*.76h)*sun.shadowAttenuation;
                return half4(MixFog(albedo*lighting,input.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
