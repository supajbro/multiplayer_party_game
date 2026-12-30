Shader "CouchGuys/Lagoon"
{
 Properties { [Enum(Sea,0,Surf,1,Falls,2)] _Mode ("Water", Float) = 0 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+5" }
  Pass
  {
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
   float _Mode;
   CBUFFER_END
   #include "SeaMist.hlsl"
   float4 _Waves[5], _Shelters[32], _Swell;
   float _WaveTime, _ShelterCount;
   float waveAt(float2 p, float4 w)
   {
       return w.w*sin(dot(p,w.xy)-_WaveTime*w.z);
   }
   struct V { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float2 uv:TEXCOORD1; float crest:TEXCOORD2; };
   V vert(float3 p:POSITION, float2 uv:TEXCOORD0)
   {
       V o;
       o.world=TransformObjectToWorld(p);
       o.crest=0;
       if (_Mode < .5)
       {
           // Snap the detailed grid to whole metres so nearby vertices stay
           // stationary in world space as the camera moves.
           o.world.xz+=floor(_WorldSpaceCameraPos.xz);
           float2 q=o.world.xz;
           float r=length(q)/max(1,_Swell.w);
           float medium=smoothstep(234,305,r), hard=smoothstep(535,680,r);
           float swell=lerp(_Swell.y,_Swell.z,hard);
           float crossChop=medium*lerp(.32,1,hard);
           float h=_Swell.x*waveAt(q,_Waves[0])
               +medium*swell*(waveAt(q,_Waves[1])+waveAt(q,_Waves[2]))
               +crossChop*swell*(waveAt(q,_Waves[3])+waveAt(q,_Waves[4]));
           float exposure=1-smoothstep(80,148,length(p.xz));
           [loop] for(int j=0;j<(int)_ShelterCount;j++)
               exposure=min(exposure,smoothstep(0,32,length(q-_Shelters[j].xy)-_Shelters[j].z));
           o.crest=h*exposure;
           o.world.y+=o.crest;
       }
       o.pos=TransformWorldToHClip(o.world);

       o.uv=uv;
       return o;
   }
   float hash(float2 p)
   {
       float3 v=frac(p.xyx*float3(.1031,.11369,.13787));
       v+=dot(v,v.yzx+19.19);
       return frac((v.x+v.y)*v.z);
   }
   float noise(float2 p)
   {
       float2 i=floor(p),f=frac(p);
       f=f*f*(3-2*f);
       return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
   }
   half4 frag(V i):SV_Target
   {
       if (_Mode > .5) CullInSeaMist(i.world);
       float t=_Time.y;
       float2 p=i.world.xz;
       float range=length(p)*.5;
       float chop=noise(p*float2(.8,3)+float2(t*.35,t*.85));
       float swell=noise(p*float2(.18,.55)-t*.32);
       float depth=smoothstep(248,355,range);
       float3 sea=lerp(float3(.012,.56,.73),float3(.007,.136,.338),depth);
       sea=lerp(sea,float3(.009,.056,.175),smoothstep(535,680,range));
       sea*=.8+.24*swell+.19*noise(p*.08+t*.035);
       sea*=1+.28*i.crest;
       sea=lerp(sea,float3(.67,.91,1),smoothstep(.28,.85,i.crest+.22*(chop-.5))*.75);
       float ripple=chop*.36+swell*.64;
       float dist=distance(i.world,_WorldSpaceCameraPos);
       sea+=float3(.53,.83,.95)*smoothstep(.78,.91,ripple)*(1-smoothstep(40,185,dist));
       sea+=.085*smoothstep(.79,.91,noise(p*float2(.045,.21)+t*.19));
       if(_Mode==1)
       {
           float edge=i.uv.y;
           float wave=edge+.045*sin(t*1.7+swell*5)+.055*chop;
           sea=lerp(float3(.13,.86,.77),sea,smoothstep(.13,.86,edge));
           sea=lerp(sea,1,smoothstep(.65,.8,chop)*.18*(1-smoothstep(.18,.52,edge))+ .73*(1-smoothstep(.018,.055,abs(wave-.26))));
       }
       if(_Mode==2)
       {
           float2 uv=i.uv;
           float streak=noise(float2(uv.x*31,uv.y*5+t*2))*.6+noise(float2(uv.x*62,uv.y*8+t*3))*.4;
           sea=lerp(float3(.02,.46,.76),float3(.87,1,1),smoothstep(.2,.84,streak)+.23*pow(1-saturate(uv.y),5));
       }
       return half4(SeaMist(sea,i.world),1);
   }
   ENDHLSL
  }
 }
}
