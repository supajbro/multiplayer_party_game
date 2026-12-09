using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    /// <summary>Animates saved visual components only. Never applies damage or builds a hierarchy.</summary>
    public sealed class RailgunVisual : MonoBehaviour
    {
        [SerializeField] private Renderer m_core;
        [SerializeField] private Renderer m_rings;
        [SerializeField] private Transform m_vibrationRoot;
        [SerializeField] private Transform[] m_travellingRings;
        [SerializeField, Min(.001f)] private float m_travellingRingRadius = .042f;
        [SerializeField] private LineRenderer[] m_arcs;
        [SerializeField] private ParticleSystem m_smoke;
        [SerializeField] private ParticleSystem m_firingEffect;
        [SerializeField] private float m_idleEmission = 1.2f;
        [SerializeField] private float m_chargedEmission = 14f;
        [SerializeField] private float m_vibrationDistance = .003f;
        [SerializeField] private Color m_energyColour = new(1f,.22f,.008f);
        [SerializeField] private Color m_ringColour = new(1f,.5f,.008f);
        [SerializeField] private Color m_overheatColour = new(1f,.015f,.002f);
        private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock m_block;
        private PlayerWeaponController m_controller;
        private Vector3 m_restPosition;
        private float m_charge;
        private void Awake()
        {
            if (m_vibrationRoot != null) m_restPosition = m_vibrationRoot.localPosition;
            m_controller = GetComponentInParent<PlayerWeaponController>();
        }
        private void Update()
        {
            if (m_controller == null) m_controller = GetComponentInParent<PlayerWeaponController>();
            if (m_controller != null)
            {
                Present(m_controller.RailgunChargeFraction, m_controller.RailgunHeatFraction, m_controller.RailgunOverheated, Time.deltaTime);
                PresentFiring(m_controller.RailgunFiring);
            }
        }
        public void PresentFiring(bool firing)
        {
            if (m_firingEffect == null) return;
            if (firing)
            {
                if (!m_firingEffect.isPlaying) m_firingEffect.Play(true);
            }
            else if (m_firingEffect.IsAlive(true) || m_firingEffect.isPlaying)
                m_firingEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        public void Present(float charge, float heat, bool overheated, float deltaTime)
        {
            m_charge = charge <= 0f ? 0f : Mathf.MoveTowards(m_charge, charge, Mathf.Max(0f,deltaTime)*3f);
            float p = Mathf.Clamp01(m_charge), time = Time.time;
            Color colour = overheated ? m_overheatColour : m_energyColour;
            float strength = overheated ? 5f + 8f*(.5f+.5f*Mathf.Sin(time*17f)) : Mathf.Lerp(m_idleEmission,m_chargedEmission,p*p);
            SetEmission(m_core, colour * strength); SetEmission(m_rings, (overheated?m_overheatColour:m_ringColour) * (strength*1.4f));
            if (m_vibrationRoot != null)
                m_vibrationRoot.localPosition = m_restPosition + new Vector3(Mathf.Sin(time*113f),Mathf.Sin(time*139f),0f)*m_vibrationDistance*p*p;
            if (m_travellingRings != null)
                for(int i=0;i<m_travellingRings.Length;i++)
                {
                    var ring=m_travellingRings[i];if(ring==null)continue;
                    ring.gameObject.SetActive(p>.04f&&!overheated);
                    float z=Mathf.Lerp(.19f,.485f,Mathf.Repeat(time*(.6f+p*2f)+i/(float)m_travellingRings.Length,1f));
                    ring.localPosition=new Vector3(0f,.1224f,z);ring.localScale=Vector3.one*(m_travellingRingRadius*Mathf.Lerp(.75f,1f,p));
                }
            if(m_arcs!=null)for(int i=0;i<m_arcs.Length;i++)
            {
                var arc=m_arcs[i];if(arc==null)continue;
                bool active=p>.30f&&!overheated&&(Mathf.FloorToInt(time*14f+i*1.9f)%4!=0);
                arc.enabled=active;
                if(!active)continue;
                float angle=i*Mathf.PI*2f/m_arcs.Length+time*.8f;
                for(int j=0;j<arc.positionCount;j++)
                {
                    float t=j/(float)(arc.positionCount-1),r=.054f+Mathf.Sin(t*Mathf.PI)*(.025f+p*.022f);
                    float jitter=(Mathf.PerlinNoise(j*4.13f+i,time*18f)-.5f)*.025f*p;
                    arc.SetPosition(j,new Vector3(Mathf.Cos(angle)*(r+jitter),.1224f+Mathf.Sin(angle)*(r+jitter),Mathf.Lerp(.21f,.48f,t)));
                }
                arc.widthMultiplier=.0015f+p*.0025f;
            }
            if(m_smoke!=null)
            {
                if(overheated&&!m_smoke.isPlaying)m_smoke.Play();
                else if(!overheated&&m_smoke.isPlaying)m_smoke.Stop(false,ParticleSystemStopBehavior.StopEmitting);
            }
        }
        private void SetEmission(Renderer r,Color colour)
        {if(r==null)return;m_block ??= new MaterialPropertyBlock();r.GetPropertyBlock(m_block);m_block.SetColor(Emission,colour);m_block.SetColor("_BaseColor",new Color(colour.r,colour.g,colour.b,1f)*.12f);r.SetPropertyBlock(m_block);}
        private void OnDisable()
        {
            m_charge=0f;if(m_vibrationRoot!=null)m_vibrationRoot.localPosition=m_restPosition;
            SetEmission(m_core,m_energyColour*m_idleEmission);SetEmission(m_rings,m_energyColour*m_idleEmission);
            if(m_smoke!=null)m_smoke.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            if(m_firingEffect!=null)m_firingEffect.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
