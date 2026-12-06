// Used only by the explicit offline sky authoring command. Gameplay samples the saved panorama.
Shader "Hidden/CouchGuys/SuburbsCloudBake"
{
    Properties { _MainTex("Unused",2D)="white"{} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            float hash(float n) { return frac(sin(n*127.1+37.7)*43758.5453); }
            float density(float3 p)
            {
                float sdf=20;
                [unroll] for(int puff=0;puff<5;puff++)
                {
                    float lift=puff==1?.7:puff==2?1.1:puff==3?.55:0;
                    float r=puff==0||puff==4?.73:1.02;
                    float3 q=(p-float3((puff-2)*.96,lift,0))/float3(1.16,.82,1);
                    float d=length(q)-r;
                    float h=saturate(.5+.5*(d-sdf)/.40);
                    sdf=lerp(d,sdf,h)-.40*h*(1-h);
                }
                sdf+=sin(p.x*8+sin(p.z*7))*sin(p.y*8-p.z*5)*.065;
                return saturate(-sdf*2.5+.10);
            }
            float sphere(float3 ray,float3 center,float3 radius,out float3 normal)
            {
                float3 d=ray/radius,o=-center/radius;
                float a=dot(d,d),b=dot(o,d),c=dot(o,o)-1;
                float delta=b*b-a*c;
                float t=delta>0?(-b-sqrt(max(0,delta)))/a:10000;
                normal=normalize((ray*t-center)/(radius*radius));return t>0?t:10000;
            }
            float4 frag(v2f_img i):SV_Target
            {
                float lat=(i.uv.y-.5)*UNITY_PI,lon=(.5-i.uv.x)*2*UNITY_PI;
                float3 ray=float3(cos(lat)*cos(lon),sin(lat),cos(lat)*sin(lon));
                float3 sun=normalize(float3(-.522,.530,-.668));
                float skyT=pow(saturate(ray.y),.6);
                float3 sky=lerp(float3(.36,.60,.84),float3(.050,.22,.61),skyT);
                float glow=pow(saturate(dot(ray,sun)),10);
                sky+=float3(.22,.12,.035)*glow;
                float nearest=10000;float3 bestCenter=0,bestSide=0;float bestSize=1;
                [loop] for(int cloud=0;cloud<22;cloud++)
                {
                    float angle=cloud*2.3999632;
                    float altitude=.12+hash(cloud+8)*.61;
                    float distance=135+hash(cloud+41)*25;
                    float3 center=float3(cos(altitude)*cos(angle),sin(altitude),cos(altitude)*sin(angle))*distance;
                    float3 side=float3(-sin(angle),0,cos(angle));
                    float size=6+hash(cloud+16)*5;
                    [unroll] for(int puff=0;puff<5;puff++)
                    {
                        float offset=(puff-2)*size*.96;
                        float lift=(puff==1? .7:puff==2?1.1:puff==3?.55:0)*size;
                        float r=size*(puff==0||puff==4?.73:1.02);
                        float3 normal;
                        float t=sphere(ray,center+side*offset+float3(0,lift,0),float3(r*1.16,r*.82,r)*1.15,normal);
                        if(t<nearest) {nearest=t;bestCenter=center;bestSide=side;bestSize=size;}
                    }
                }
                if(nearest<1000)
                {
                    float3 front=normalize(cross(bestSide,float3(0,1,0)));
                    float3 origin=float3(dot(-bestCenter,bestSide),-bestCenter.y,dot(-bestCenter,front))/bestSize;
                    float3 direction=float3(dot(ray,bestSide),ray.y,dot(ray,front));
                    float3 lightDir=float3(dot(sun,bestSide),sun.y,dot(sun,front));
                    float stepSize=.11,transmission=1;float3 scattering=0;
                    float start=max(0,nearest/bestSize-.3);
                    [loop] for(int s=0;s<64;s++)
                    {
                        float3 p=origin+direction*(start+s*stepSize);
                        float den=density(p);
                        float alpha=1-exp(-den*stepSize*3.1);
                        float shade=exp(-(density(p+lightDir*.55)+density(p+lightDir*1.15))*1.15);
                        float height=saturate((p.y+.6)/2.8);
                        float3 color=float3(.46,.57,.78)*(.55+height*.25)+float3(1.03,.88,.70)*shade*.85;
                        scattering+=transmission*alpha*color;
                        transmission*=1-alpha;
                        if(transmission<.01)break;
                    }
                    sky=sky*transmission+scattering;
                }
                if(ray.y<-.05)sky=lerp(float3(.24,.29,.24),sky,saturate((ray.y+1)/.95));
                return float4(sky,1);
            }
            ENDCG
        }
    }
}
