using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.AI;

namespace CouchGuys.Gameplay.Gnomes
{
    [DisallowMultipleComponent, RequireComponent(typeof(NetworkObject), typeof(NavMeshAgent))]
    public sealed class AngryGnome : NetworkBehaviour
    {
        public const float MeleeDamage = 2f;
        [SerializeField] private AngryGnomeSettings m_settings;
        [SerializeField] private NavMeshAgent m_agent;
        [SerializeField] private Animator m_animator;
        [SerializeField] private Collider m_hurtbox;
        [SerializeField] private WeaponAudioEmitter m_audio;
        private readonly SyncVar<NetworkObject> m_target = new();
        private readonly SyncVar<byte> m_state = new(); // idle, charge, attack, hit, death
        private readonly SyncVar<uint> m_stateTick = new();
        private readonly SyncVar<float> m_health = new();
        private Component m_primary, m_victim;
        private bool m_thiefMode, m_hitApplied;
        private bool m_shattered, m_shatterPresented;
        private float m_created, m_noTargetSince, m_nextSearch, m_nextPath, m_attackStarted, m_nextAttack, m_recoverAt;
        private int m_shownState = -1;
        private uint m_shownTick;
        public NetworkObject Target => m_target.Value;
        public bool HuntsThieves => m_thiefMode;
        public bool IsAlive => m_health.Value > 0f;
        public float CurrentHealth => m_health.Value;

        public void ConfigureServer(AngryGnomeSettings settings, Component instigator)
        {
            m_settings = settings;
            m_primary = GardenGnome.ResolveInstigator(instigator);
            m_thiefMode = m_primary is ThiefHealth;
        }
        public override void OnStartServer()
        {
            base.OnStartServer();
            m_health.Value = m_settings.Health;
            m_created = m_noTargetSince = Time.time;
            m_agent.enabled = true;
            m_agent.speed = m_settings.RunSpeed;
            m_agent.stoppingDistance = m_settings.AttackRange * .72f;
            SelectTarget();
        }
        public override void OnStartClient()
        {
            base.OnStartClient();
            if (!IsServerInitialized) m_agent.enabled = false;
            if (m_animator != null) m_animator.enabled = true;
            ShowAnimation();
        }
        public override void OnStopServer() { if(m_agent != null)m_agent.enabled=false; base.OnStopServer(); }
        private static bool Valid(Component c)
        {
            if(c==null)return false;
            return c is ThiefHealth thief
                ? thief.IsServerInitialized && thief.IsAlive && thief.gameObject.activeInHierarchy
                : c is PlayerHealth player && player.IsServerInitialized && player.IsEnemyTargetable;
        }
        private Component CurrentVictim => Target != null ? GardenGnome.ResolveInstigator(Target) : null;
        private void SelectTarget()
        {
            Component selected = Valid(m_primary) ? m_primary : null;
            if (selected == null && m_thiefMode)
            {
                // Keep the responsible thief locked even when another thief is closer.
                float nearest = m_settings.ThiefSearchRadius * m_settings.ThiefSearchRadius;
                foreach (Collider collider in Physics.OverlapSphere(transform.position,m_settings.ThiefSearchRadius,~0,QueryTriggerInteraction.Collide))
                {
                    var thief = collider.GetComponentInParent<ThiefHealth>();
                    if (!Valid(thief)) continue;
                    float distance = (thief.transform.position-transform.position).sqrMagnitude;
                    if (distance >= nearest) continue;
                    selected=thief;nearest=distance;
                }
            }
            m_target.Value = selected != null ? selected.GetComponent<NetworkObject>() : null;
            if (selected != null) m_noTargetSince=Time.time;
            m_nextSearch=Time.time+.4f;
        }
        private void Update()
        {
            if (IsServerInitialized) StepServer();
            if (IsClientInitialized) ShowAnimation();
        }
        private void StepServer()
        {
            if (!IsAlive) return;
            if (Time.time-m_created>m_settings.MaximumLifetime) { Despawn(NetworkObject);return; }
            if (Time.time>=m_nextSearch || (Target!=null && !Valid(CurrentVictim))) SelectTarget();
            Component victim=CurrentVictim;
            if (!m_agent.enabled || !m_agent.isOnNavMesh) { Despawn(NetworkObject);return; }
            if (Time.time<m_recoverAt) { m_agent.isStopped=true;return; }
            if (m_state.Value==2 && Time.time<m_attackStarted+1.07f)
            {
                m_agent.isStopped=true;
                if (!m_hitApplied && Time.time>=m_attackStarted+m_settings.AttackWindup)
                {
                    m_hitApplied=true;
                    bool hit=Valid(m_victim) && m_victim==victim && InMeleeRange(victim) && HasLineOfSight(victim);
                    if (hit)
                    {
                        Vector3 direction=(victim.transform.position-transform.position).normalized;
                        if (victim is PlayerHealth player) player.ApplyDamageServer(MeleeDamage,direction,0f);
                        else if (victim is ThiefHealth thief) thief.ApplyDamageServer(MeleeDamage,direction,0f);
                    }
                    PunchObserversRpc(hit);
                }
                return;
            }
            if (!Valid(victim))
            {
                m_agent.isStopped=true;SetState(0);
                if (Time.time-m_noTargetSince>m_settings.NoTargetLifetime) Despawn(NetworkObject);
                return;
            }
            m_noTargetSince=Time.time;
            if (InMeleeRange(victim) && HasLineOfSight(victim))
            {
                m_agent.isStopped=true;
                Vector3 direction=Vector3.ProjectOnPlane(victim.transform.position-transform.position,Vector3.up);
                if(direction.sqrMagnitude>.001f)transform.rotation=Quaternion.LookRotation(direction);
                if (Time.time>=m_nextAttack)
                {
                    m_victim=victim;m_hitApplied=false;m_attackStarted=Time.time;m_nextAttack=Time.time+m_settings.AttackInterval;
                    SetState(2,true);
                }
                else SetState(0);
                return;
            }
            m_agent.isStopped=false;
            if (Time.time>=m_nextPath)
            {
                m_nextPath=Time.time+.35f;
                if (NavMesh.SamplePosition(victim.transform.position,out var nav,8f,NavMesh.AllAreas))m_agent.SetDestination(nav.position);
            }
            SetState(m_agent.velocity.sqrMagnitude>.04f?(byte)1:(byte)0);
        }
        private bool InMeleeRange(Component victim)
        {
            Vector3 delta=victim.transform.position-transform.position;
            return Mathf.Abs(delta.y)<1.5f && Vector3.ProjectOnPlane(delta,Vector3.up).sqrMagnitude<=m_settings.AttackRange*m_settings.AttackRange;
        }
        private bool HasLineOfSight(Component victim)
        {
            Vector3 from=transform.position+Vector3.up*.45f;
            Vector3 aim=victim is PlayerHealth player?player.AimPoint:victim.transform.position+Vector3.up*.65f;
            foreach(var hit in Physics.RaycastAll(from,(aim-from).normalized,(aim-from).magnitude,~0,QueryTriggerInteraction.Ignore))
            {
                if(hit.collider.GetComponentInParent<AngryGnome>()!=null || GardenGnome.ResolveInstigator(hit.collider)==victim)continue;
                return false;
            }
            return true;
        }
        public void ApplyDamageServer(float damage, Vector3 direction)
        {
            if(!IsServerInitialized || m_shattered || !IsAlive || !float.IsFinite(damage) || damage<=0f)return;
            m_health.Value=Mathf.Max(0f,m_health.Value-damage);
            m_hitApplied=true;
            if(m_agent.enabled && m_agent.isOnNavMesh)m_agent.isStopped=true;
            if(!IsAlive)
            {
                m_shattered=true;
                HideForShatter();
                ShatterObserversRpc(transform.position,transform.rotation,transform.lossyScale,direction,TimeManager.Tick);
                Despawn(NetworkObject);
            }
            else {m_recoverAt=Time.time+.7f;SetState(3,true);}
        }
        private void SetState(byte state,bool restart=false)
        {if(!restart&&m_state.Value==state)return;m_stateTick.Value=TimeManager.Tick;m_state.Value=state;}
        private void ShowAnimation()
        {
            if(m_shattered)return;
            if(m_hurtbox!=null)m_hurtbox.enabled=m_state.Value!=4;
            if(m_animator==null || (m_shownState==m_state.Value&&m_shownTick==m_stateTick.Value))return;
            m_shownState=m_state.Value;m_shownTick=m_stateTick.Value;
            string[] states={"Idle","AngryCharge_Run","MeleeAttack","HitReaction","Death"};
            float[] durations={1f,.8f,1.066667f,.7f,1.466667f};
            float age=(float)TimeManager.TimePassed(m_stateTick.Value);
            m_animator.Play(states[m_shownState],0,m_shownState<2?age/durations[m_shownState]%1f:Mathf.Clamp01(age/durations[m_shownState]));
        }
        private void HideForShatter()
        {
            if(m_agent!=null)m_agent.enabled=false;
            if(m_animator!=null)m_animator.enabled=false;
            foreach(var box in GetComponentsInChildren<Collider>(true))box.enabled=false;
            foreach(var renderer in GetComponentsInChildren<Renderer>(true))renderer.enabled=false;
        }
        // Reliable, unbuffered presentation, matching regular gnomes. The server pose
        // prevents moving clients from shattering at an old interpolated position.
        [ObserversRpc]
        private void ShatterObserversRpc(Vector3 position,Quaternion rotation,Vector3 scale,Vector3 direction,uint seed)
        {
            if(m_shatterPresented)return;
            m_shatterPresented=m_shattered=true;
            HideForShatter();
            if(!IsClientInitialized)return;
            var settings=m_settings!=null?m_settings.ShatterSettings:null;
            settings??=Resources.Load<GardenGnomeSettings>(GardenGnomeSettings.ResourcesPath);
            if(settings==null || settings.FracturedPrefab==null)return;
            var debris=Instantiate(settings.FracturedPrefab,position,rotation);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(debris.gameObject,gameObject.scene);
            debris.transform.localScale=scale;
            debris.Play(settings,direction,seed);
        }
        [ObserversRpc]
        private void PunchObserversRpc(bool hit)
        {if(IsClientInitialized&&m_audio!=null)m_audio.PlayPunch(false,hit,transform.position);}
    }
}
