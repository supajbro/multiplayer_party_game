Shader "Couch Guys/VFX/Speed Boost Lightning"
{
    Properties
    {
        [HDR] _Tint ("Red lightning", Color) = (1,.025,.045,1)
        [HDR] _CoreTint ("White red core", Color) = (1,.82,.8,1)
        _Orbit ("Radius / speed / height / local time", Vector) = (.72,11.34,.55,0)
        _Shape ("Width / length / regeneration / density", Vector) = (.035,.45,13,12)
        _Centre ("Orbit centre", Vector) = (0,.95,0,0)
        _Motion ("Local velocity", Vector) = (0,0,0,0)
        _Trail ("Length / strength / intensity", Vector) = (.8,.32,1.4,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _CoreTint, _Orbit, _Shape, _Centre, _Motion, _Trail;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; float2 data:TEXCOORD1; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float2 visibility:TEXCOORD1; };
            float Hash(float x) { return frac(sin(x*127.1+311.7)*43758.5453); }
            Varyings Vert(Attributes input)
            {
                Varyings o;
                float id=input.data.x, u=input.uv.x, side=input.uv.y;
                float lane=fmod(id,3), seed=id*19.37;
                float generation=floor(_Orbit.w*_Shape.z+Hash(seed)*9);
                float angle=_Orbit.w*_Orbit.y*(.72+lane*.28)*(lane==1?-1:1)+id*2.39996;
                float dashLength=_Shape.y*lerp(.65,1.35,Hash(generation+seed));
                angle+=(u-.5)*dashLength;
                float jag=(Hash(floor(u*8+.1)*7.1+generation*2.7+seed)-.5);
                float radius=_Orbit.x+(lane-1)*.055+jag*.045;
                float3 p=float3(cos(angle)*radius,(lane-1)*_Orbit.z, sin(angle)*radius);
                p.y+=sin(angle+lane*2)*(.12+lane*.055)+jag*.075;
                float3 tangent=float3(-sin(angle),.12*cos(angle+lane*2),cos(angle));
                float strength=step(id+.5,_Shape.w);
                if(id>=18)
                {
                    float trailId=id-18;
                    float speed=length(_Motion.xyz);
                    float3 heading=_Motion.xyz/max(.001,speed);
                    p=float3((trailId-1)*.25,-.4+trailId*.25,0)-heading*(.2+u*_Trail.x*saturate(speed/5));
                    p+=float3(jag*.07,jag*.11,0);
                    tangent=-heading;
                    strength=saturate(speed/3)*_Trail.y;
                }
                p+=_Centre.xyz;
                float3 world=TransformObjectToWorld(p);
                float3 t=TransformObjectToWorldDir(tangent);
                float3 view=GetWorldSpaceNormalizeViewDir(world);
                float3 crossDirection=cross(t,view);
                strength*=smoothstep(.06,.24,length(crossDirection));
                float3 across=crossDirection*rsqrt(max(.00001,dot(crossDirection,crossDirection)));
                float taper=lerp(.25,1,sin(saturate(u)*PI));
                world+=across*side*_Shape.x*taper;
                o.positionCS=TransformWorldToHClip(world);
                o.uv=input.uv;
                o.visibility=float2(strength,_Trail.z);
                return o;
            }
            half4 Frag(Varyings input):SV_Target
            {
                float edge=abs(input.uv.y);
                float core=1-smoothstep(.08,.32,edge);
                float glow=pow(saturate(1-edge),2)*.65;
                float endFade=smoothstep(0,.07,input.uv.x)*smoothstep(0,.12,1-input.uv.x);
                float3 colour=lerp(_Tint.rgb,_CoreTint.rgb,core)*input.visibility.y;
                float alpha=(core+glow)*endFade*input.visibility.x*_Tint.a;
                return half4(colour,alpha);
            }
            ENDHLSL
        }
    }
}
