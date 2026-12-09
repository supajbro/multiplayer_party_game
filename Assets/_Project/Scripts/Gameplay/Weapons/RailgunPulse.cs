using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    /// <summary>Cosmetic pulse launched only by the existing authoritative shot observer event.</summary>
    public sealed class RailgunPulse : MonoBehaviour
    {
        [SerializeField] private LineRenderer[] m_beamLayers;
        [SerializeField] private LineRenderer[] m_arcs;
        [SerializeField] private Transform[] m_shockwaves;
        [SerializeField] private ParticleSystem m_sparks;
        [SerializeField, Min(.01f)] private float m_lifetime = .24f;
        [SerializeField, Min(1f)] private float m_speed = 700f;
        [SerializeField] private float m_ringRadius = .55f;
        [SerializeField] private float m_shockwaveSpacing = .55f;
        [SerializeField] private float m_shockwaveTravel = .8f;
        private Vector3 m_start,m_end;
        private float m_age;
        private bool m_launched, m_sustained;
        private MaterialPropertyBlock m_block;
        private static readonly int BaseColor=Shader.PropertyToID("_BaseColor");
        public void Sustain(Vector3 start, Vector3 end)
        {
            m_start = start; m_end = end; m_sustained = true; m_launched = false;
            Vector3 delta = end - start;
            transform.SetPositionAndRotation(start, delta.sqrMagnitude > .00001f ? Quaternion.LookRotation(delta) : Quaternion.identity);
            Present(Time.time);
        }
        public void Launch(Vector3 start,Vector3 end,float speed)
        {
            m_start=start;m_end=end;m_speed=Mathf.Max(1f,speed);m_age=0f;m_launched=true;
            Vector3 delta=end-start;transform.SetPositionAndRotation(start,delta.sqrMagnitude>.00001f?Quaternion.LookRotation(delta):Quaternion.identity);
            if(m_sparks!=null)m_sparks.Play(true);Present(0f);
        }
        private void Update(){if(!m_launched)return;m_age+=Time.deltaTime;Present(m_age);if(m_age>m_lifetime)Destroy(gameObject);}
        public void Present(float age)
        {
            m_block ??= new MaterialPropertyBlock();
            float length=Vector3.Distance(m_start,m_end),front=Mathf.Min(length,Mathf.Max(.05f,age)*m_speed);
            if(m_sustained)front=length;
            float fade=m_sustained?1f:Mathf.Pow(Mathf.Clamp01(1f-age/m_lifetime),1.5f);
            if(m_beamLayers!=null)for(int i=0;i<m_beamLayers.Length;i++)
            {
                var line=m_beamLayers[i];if(line==null)continue;
                line.SetPosition(0,Vector3.zero);line.SetPosition(1,Vector3.forward*front);
                Color c=i==0?new Color(1f,.96f,.75f,fade):i==1?new Color(1f,.64f,.025f,fade*.85f):new Color(1f,.19f,.005f,fade*.4f);
                line.startColor=line.endColor=c;
            }
            if(m_shockwaves!=null)for(int i=0;i<m_shockwaves.Length;i++)
            {
                var ring=m_shockwaves[i];if(ring==null)continue;
                float t=m_sustained?Mathf.Repeat(age/m_lifetime,1f):Mathf.Clamp01(age/m_lifetime),radius=Mathf.Lerp(.08f,m_ringRadius,t)*(1f-i*.12f);
                ring.localPosition=Vector3.forward*Mathf.Min(front,.12f+i*m_shockwaveSpacing+t*m_shockwaveTravel);ring.localScale=Vector3.one*radius;
                var renderer=ring.GetComponent<Renderer>();renderer.GetPropertyBlock(m_block);m_block.SetColor(BaseColor,new Color(4f,1.7f,.015f,fade));renderer.SetPropertyBlock(m_block);
            }
            if(m_arcs!=null)for(int i=0;i<m_arcs.Length;i++)
            {
                var arc=m_arcs[i];if(arc==null)continue;
                arc.startColor=arc.endColor=new Color(1f,.65f,.04f,fade);
                float a=i*2.399f;
                for(int j=0;j<arc.positionCount;j++)
                {
                    float t=j/(float)(arc.positionCount-1),r=j==0||j==arc.positionCount-1?0f:.055f+(j%2==0?.07f:-.035f);
                    float jitter=(Mathf.PerlinNoise(j*3.1f+i,age*45f)-.5f)*.075f;
                    arc.SetPosition(j,new Vector3(Mathf.Cos(a)*(r+jitter),Mathf.Sin(a)*(r+jitter),t*Mathf.Min(front,1f+i*.22f)));
                }
            }
        }
    }
}
