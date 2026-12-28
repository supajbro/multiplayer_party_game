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
   #include "SeaMist.hlsl"
   struct V { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 col:COLOR; float3 n:TEXCOORD1;  };
   V vert(float3 pos:POSITION, float3 n:NORMAL, half4 c:COLOR)
   {
       V o;
       o.world=TransformObjectToWorld(pos);
       o.pos=TransformWorldToHClip(o.world);
       o.n=TransformObjectToWorldNormal(n);
       o.col=c.rgb;

       return o;
   }
   half4 frag(V i, bool front:SV_IsFrontFace):SV_Target
   {
       CullInSeaMist(i.world);
       Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
       float3 n=normalize(i.n)*(front?1:-1);
       float3 col=i.col*(float3(.37,.44,.53)+n.y*.12+float3(.78,.71,.58)*saturate(dot(n,sun.direction))*sun.shadowAttenuation);
       return half4(SeaMist(col,i.world),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  Pass
  {
   Tags { "LightMode"="DepthOnly" }
   ColorMask 0
   Cull Off
   HLSLPROGRAM
   #pragma vertex depthVert
   #pragma fragment depthFrag
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "SeaMist.hlsl"
   struct DepthV { float4 pos:SV_POSITION; float3 world:TEXCOORD0; };
   DepthV depthVert(float3 pos:POSITION)
   {
       DepthV o;
       o.world=TransformObjectToWorld(pos);
       o.pos=TransformWorldToHClip(o.world);
       return o;
   }
   half4 depthFrag(DepthV i):SV_Target
   {
       CullInSeaMist(i.world);
       return 0;
   }
   ENDHLSL
  }
 }
}
