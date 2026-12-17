Shader "Couch Guys/Minigun Aura"
{
    Properties { _Glow ("Blue aura", Color) = (.025,.41,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Glow;
            struct Output { float4 pos : SV_POSITION; float3 p : TEXCOORD0; };
            Output vert(appdata_base v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.p = v.vertex.xyz;
                return o;
            }
            float4 frag(Output i) : SV_Target
            {
                // Integrate a soft cross-section around the long axis, including end-on views.
                float3 d = normalize(ObjSpaceViewDir(float4(i.p,1)));
                float3 p = i.p - d * dot(i.p,d);
                float r = saturate(1 - 4*dot(p,p));
                return float4(_Glow.rgb * (0.65*pow(r,3) + .46*pow(r,10)), 0);
            }
            ENDCG
        }
    }
}
