Shader "Couch Guys/Minigun Round"
{
    Properties
    {
        _Metal ("Metal", Color) = (0.36,0.59,0.85,1)
        _Light ("Luminous rings", Color) = (0.23,0.91,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Output { float4 pos : SV_POSITION; float3 normal : TEXCOORD0; float3 view : TEXCOORD1; float z : TEXCOORD2; };
            float4 _Metal, _Light;
            Output vert(appdata_base v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = WorldSpaceViewDir(v.vertex);
                o.z = v.vertex.z;
                return o;
            }
            float4 frag(Output i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 v = normalize(i.view);
                float3 l = normalize(float3(-.35,.85,-.45));
                float rim = pow(1-saturate(dot(n,v)), 2);
                float shine = pow(saturate(dot(n,normalize(l+v))), 22);
                float3 metal = _Metal.rgb * (.18 + .85*saturate(dot(n,l))) + shine;
                float z = i.z;
                if (z < -.13) metal *= .28;
                if (z > .015) metal = metal * .88 + float3(.08,.12,.17);
                if (abs(z+.34)<.031 || abs(z+.215)<.013 || abs(z-.002)<.014 || z<-.499)
                    metal = _Light.rgb * 1.6;
                return float4(metal + rim * float3(.06,.46,1),1);
            }
            ENDCG
        }
    }
}
