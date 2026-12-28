Shader "CouchGuys/Coastal"
{
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  Pass
  {
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   struct V { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 col:COLOR; float3 n:TEXCOORD1; float fog:TEXCOORD2; };
   V vert(float3 pos:POSITION, float3 n:NORMAL, half4 c:COLOR)
   {
       V o;
       o.world=TransformObjectToWorld(pos);
       o.pos=TransformWorldToHClip(o.world);
       o.n=TransformObjectToWorldNormal(n);
       o.col=c.rgb;
       o.fog=ComputeFogFactor(o.pos.z);
       return o;
   }
   half4 frag(V i, bool front:SV_IsFrontFace):SV_Target
   {
       Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
       float3 n=normalize(i.n)*(front?1:-1);
       float3 col=i.col*(float3(.37,.44,.53)+n.y*.12+float3(.78,.71,.58)*saturate(dot(n,sun.direction))*sun.shadowAttenuation);
       return half4(MixFog(col,i.fog),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}
