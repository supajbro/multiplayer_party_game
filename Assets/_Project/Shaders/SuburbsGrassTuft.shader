Shader "Couch Guys/Suburbs Grass Tuft"
{
    Properties
    {
        _BaseColor("Base Colour", Color) = (0.32, 0.72, 0.30, 1)
        _TipColor("Tip Colour", Color) = (0.62, 0.86, 0.38, 1)
        [Toggle] _WindEnabled("Wind Enabled", Float) = 1
        _WindStrength("Wind Strength", Range(0, 1)) = 0.22
        _WindSpeed("Wind Speed", Float) = 0.65
        _DrawDistance("Draw Distance", Float) = 42
        [HideInInspector] _GrassBand("LOD fade in and out", Vector) = (-2,-1,65,85)
        [HideInInspector] _LawnMask("Lawn mask", 2D) = "black" {}
        [HideInInspector] _LawnMaskBounds("Mask bounds", Vector) = (0,0,0,0)
        [HideInInspector] _DryRoot("Dry root", Color) = (.25,.34,.08,1)
        [HideInInspector] _DryTip("Dry tip", Color) = (.68,.62,.28,1)
        _Meadow("Exterior meadow", Float) = 0
        _FadeHeight("Distance Fade Sink Height", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+1" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_LawnMask); SAMPLER(sampler_LawnMask);
            CBUFFER_START(UnityPerMaterial)
                float4 _LawnMaskBounds;
                half4 _DryRoot, _DryTip;
                half4 _BaseColor;
                half4 _TipColor;
                half _WindEnabled;
                half _WindStrength;
                float _WindSpeed;
                float _DrawDistance;
                float _FadeHeight;
                float _Meadow;
                float4 _GrassBand;
            CBUFFER_END
            float _WakeCount, _HoverCount;
            float4 _WakeStarts[36], _WakeEnds[36];

            // Root samples keep all vertices of a tuft moving together on slopes.
            float3 BendGrass(float3 root, float3 blade, float tip, out float pressure)
            {
                pressure = 0;
                float2 push = 0;
                // A hovering ring presses down at the centre and fans the tips outwards.
                // Stretch only the trailing half of the footprint as the robot moves.
                [loop] for (int j = 0; j < (int)_HoverCount; j++)
                {
                    float4 tail = _WakeStarts[j], ring = _WakeEnds[j];
                    float2 offset = root.xz - ring.xz;
                    float2 trail = tail.xz - ring.xz;
                    float radiusSq = tail.w * tail.w;
                    float t = saturate(dot(offset, trail) / (radiusSq + dot(trail, trail)));
                    float2 radial = offset - trail * t;
                    float r2 = dot(radial, radial) / radiusSq + t * t;
                    float amount = ring.w * (1 - smoothstep(.02, 1, r2))
                        * (1 - smoothstep(.65, 1.65, abs(root.y - ring.y)));
                    if (amount > pressure)
                    {
                        float ripple = sin(12 * r2 - 7 * _Time.y);
                        pressure = amount;
                        push = radial * rsqrt(.035 * radiusSq + dot(radial, radial)) * (.94 + .06 * ripple);
                    }
                }
                [loop] for (int i = (int)_HoverCount; i < (int)_WakeCount; i++)
                {
                    float4 a = _WakeStarts[i], b = _WakeEnds[i];
                    float2 travel = b.xz - a.xz;
                    float t = saturate(dot(root.xz - a.xz, travel) / max(.0001, dot(travel, travel)));
                    float3 delta = root - lerp(a.xyz, b.xyz, t);
                    float amount = (1 - smoothstep(.12, 1, length(delta.xz) / a.w))
                        * (1 - smoothstep(.75, 1.8, abs(delta.y)))
                        * (1 - smoothstep(0, 1, b.w - t * .125));
                    if (amount > pressure)
                    {
                        pressure = amount;
                        float2 along = travel * rsqrt(max(.001, dot(travel, travel)));
                        float2 away = delta.xz - along * .85 + float2(.001, .002);
                        push = away * rsqrt(max(.000001, dot(away, away)));
                    }
                }
                float bend = pressure * (.75 + .25 * tip);
                float height = max(0, blade.y - root.y);
                blade.xz += push * height * bend * 1.1;
                blade.y -= height * bend * .72;
                return blade;
            }

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 phase : TEXCOORD1; float2 root : TEXCOORD2; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half height : TEXCOORD2; half fogFactor : TEXCOORD3; half3 tint : COLOR; half3 detail : TEXCOORD4; float2 fade : TEXCOORD5; };
            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 anchor = TransformObjectToWorld(float3(0,0,0));
                // All vertices in the clump use the same blend, including wind and wake deformation.
                float d = distance(anchor, _WorldSpaceCameraPos);
                output.fade = smoothstep(_GrassBand.xz, _GrassBand.yw, d.xx);
                float3 root = anchor;
                // UV1.y identifies stems (1/2), seed heads (3), petals (4) and centres (5).
                float kind = input.phase.y * _Meadow;
                float patchSeed = frac(52.982 * frac(dot(anchor.xz, float2(.06711,.005838))));
                // Use the same world-space tint for every blade and every LOD of a clump.
                float2 maskUV = (anchor.xz - _LawnMaskBounds.xy) * _LawnMaskBounds.zw;
                half dry = _Meadow > .5 ? SAMPLE_TEXTURE2D_LOD(_LawnMask, sampler_LawnMask, maskUV, 0).b : 0;
                dry = saturate(dry * (.78 + .55 * patchSeed));
                // Distant clumps need only a silhouette, a height gradient and fog.
                if (_Meadow > 1.5)
                {
                    output.positionCS = d <= _GrassBand.x || d >= _GrassBand.w
                        ? float4(0,0,-1,1) : TransformWorldToHClip(positionWS);
                    output.positionWS = positionWS;
                    output.normalWS = half3(0,1,0);
                    output.height = input.uv.y;
                    output.tint = input.color.rgb * (.84 + patchSeed * .32);
                    output.detail = half3(input.uv.x, input.phase.x, dry);
                    output.fogFactor = ComputeFogFactor(output.positionCS.z);
                    return output;
                }
                bool hidden = false;
                if (_Meadow > .5)
                {
                    hidden = d <= _GrassBand.x || d >= _GrassBand.w;
                    root = TransformObjectToWorld(float3(input.root.x,0,input.root.y));
                    bool seed = kind == 1 || kind == 3;
                    if (kind > .5 && (seed ? patchSeed > .18 : patchSeed < .92))
                        hidden = true;
                }
                half heightMask = input.uv.y * input.uv.y;
                float phase = input.phase.x * 6.2831853 + dot(TransformObjectToWorld(float3(0,0,0)).xz, float2(0.73,1.21));
                float gust = sin(_Time.y * _WindSpeed * 1.7 + phase + positionWS.x * 0.07 + positionWS.z * 0.05);
                float flutter = sin(_Time.y * _WindSpeed * 2.3 + phase * 1.73 + positionWS.z * 0.11);
                float2 displacement = float2(0.82, 0.57) * (gust * 0.72 + flutter * 0.28) *
                                      _WindStrength * _WindEnabled * heightMask * 0.16;
                float wave = sin(dot(root.xz, float2(.89,.53)) + _Time.y * _WindSpeed * 1.6);
                displacement += _Meadow * heightMask * float2(.115,.061) * (wave * _WindEnabled * .92 + .95);
                positionWS.xz += displacement;
                float pressure = 0;
                if (_WakeCount > 0 && heightMask > 0)
                    positionWS = BendGrass(root, positionWS, input.uv.y, pressure);
                output.positionWS = positionWS;
                float distanceFade=saturate((_DrawDistance-distance(_WorldSpaceCameraPos,positionWS))/8.0);
                positionWS.y -= (1-distanceFade)*input.uv.y*_FadeHeight;
                output.positionCS = hidden ? float4(0,0,-1,1) : TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.height = lerp(input.uv.y, sqrt(input.uv.y), pressure);
                output.tint = input.color.rgb * lerp(1, .84 + patchSeed * .32, _Meadow);
                output.detail = half3(input.uv.x, kind, dry);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                if (_Meadow > .5)
                {
                    // Complementary pixel coverage between successive meshes avoids double density.
                    float2 pixel = floor(input.positionCS.xy);
                    float noise = frac(52.9829189 * frac(dot(pixel, float2(.06711056,.00583715))));
                    if (noise >= input.fade.x || noise < input.fade.y) discard;
                }
                else clip(_DrawDistance - distance(_WorldSpaceCameraPos, input.positionWS));
                if (_Meadow > 1.5)
                {
                    // Cut narrow, staggered blades into each broad triangle without extra vertices.
                    float blade = input.detail.x * 7.0 + input.detail.y + input.height * .45;
                    half ridge = 1 - abs(frac(blade) * 2 - 1);
                    clip(ridge - smoothstep(.08, .95, input.height) * .72);
                    half3 distant = lerp(_BaseColor.rgb, _TipColor.rgb, input.height * input.height);
                    distant = lerp(distant, lerp(_DryRoot.rgb, _DryTip.rgb, input.height), input.detail.z);
                    return half4(MixFog(distant * (.62 + .31 * ridge) * input.tint * GetMainLight().color, input.fogFactor), 1);
                }
                half3 normalWS = normalize(input.normalWS);
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half lightTerm = lerp(0.78h, 1.0h, abs(dot(normalWS, mainLight.direction))) * lerp(0.62h,1.0h,mainLight.shadowAttenuation);
                half3 colour = lerp(_BaseColor.rgb, _TipColor.rgb, input.height) * input.tint * lightTerm * mainLight.color * lerp(0.70h,1.0h,input.height);
                if (_Meadow > .5)
                {
                    half h = saturate(input.height);
                    half3 mid = half3(.05,.214,.037);
                    half3 leaf = lerp(_BaseColor.rgb, mid, smoothstep(0,.68,h));
                    leaf = lerp(leaf, _TipColor.rgb, smoothstep(.52,1,h));
                    half3 straw = lerp(_DryRoot.rgb, _DryTip.rgb, smoothstep(.08,.95,h));
                    leaf = lerp(leaf, straw, input.detail.z);
                    half ridge = 1 - abs(2 * input.detail.x - 1);
                    half3 lit = mainLight.color * lightTerm;
                    colour = leaf * input.tint * (.78 + .29 * ridge) * (lit + half3(.12,.16,.10));
                    if (input.detail.y > 2.5)
                        colour = (input.detail.y < 3.5 ? half3(.83,.53,.115) :
                            (input.detail.y < 4.5 ? half3(1,.97,.82) : half3(1,.55,.02))) * lit;
                }
                return half4(MixFog(colour, input.fogFactor), 1);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
