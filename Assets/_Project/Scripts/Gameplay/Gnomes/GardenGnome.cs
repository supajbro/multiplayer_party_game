using CouchGuys.Gameplay.ShoppingTrolley;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Gameplay.Sled;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.Gameplay.Vehicles;
using FishNet.Managing;
using FishNet.Object;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.AI;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Player;
using CouchGuys.ProceduralGeneration;

namespace CouchGuys.Gameplay.Gnomes
{
    [DisallowMultipleComponent, RequireComponent(typeof(NetworkObject))]
    public sealed class GardenGnome : NetworkBehaviour
    {
        [SerializeField] private GardenGnomeSettings m_settings;
        [SerializeField] private GameObject m_visual;
        [SerializeField] private Collider[] m_hurtboxes;
        private NetworkObject m_spawnObject;
        private bool m_broken;
        private NeighbourhoodGenerator m_generator;
        private float m_nextThiefProbe;
        private readonly Collider[] m_thiefContacts = new Collider[16];
        public void SetGenerator(NeighbourhoodGenerator generator) => m_generator = generator;
        public static Component ResolveInstigator(Component source)
        {
            if(source == null)return null;
            Component actor=source.GetComponentInParent<ThiefHealth>();
            return actor != null ? actor : source.GetComponentInParent<PlayerHealth>();
        }
        public bool IsBroken => m_broken;
        public float MinimumImpactSpeed => m_settings != null ? m_settings.MinimumImpactSpeed : .6f;
        public NetworkObject SpawnObject => m_spawnObject != null ? m_spawnObject : GetComponent<NetworkObject>();
        private void Awake() => m_spawnObject = GetComponent<NetworkObject>();
        private bool HasDestructionAuthority => SpawnObject != null && SpawnObject.IsSpawned
            ? IsServerInitialized : FishNet.Managing.NetworkManager.Instances.Count == 0;

        public void ApplyDamageServer(float damage, Vector3 direction, Component instigator = null)
        {
            if (!HasDestructionAuthority || m_broken || !float.IsFinite(damage) || damage <= 0f) return;
            BreakServer(direction,instigator);
        }

        public bool ApplyImpactServer(float speed, Vector3 direction, Component instigator = null)
        {
            if (!HasDestructionAuthority) return false;
            if (m_broken) return true;
            if (!float.IsFinite(speed) || speed < MinimumImpactSpeed) return false;
            BreakServer(direction,instigator);
            return true;
        }

        private void BreakServer(Vector3 direction, Component instigator)
        {
            m_broken = true; // Commit before disabling colliders / processing another pellet or contact.
            HideIntact();
            if (!TryDropRailgunServer() && m_generator != null)
                m_generator.SummonGnomeSwarm(transform.position,instigator);
            if (SpawnObject.IsSpawned)
            {
                BreakObserversRpc(direction, TimeManager.Tick);
                Despawn(SpawnObject);
            }
            else
            {
                PlayBreak(direction, 1);
                Destroy(gameObject);
            }
        }

        private bool TryDropRailgunServer()
        {
            // BreakServer commits m_broken first; repeated pellets/contacts cannot roll again.
            if (!IsServerInitialized || m_settings == null) return false;
            float chance = m_settings.RailgunDropChance;
            if (chance <= 0f || (chance < 1f && Random.value >= chance)) return false;
            WeaponPickup pickup = WeaponPickup.SpawnServer(PlayerWeaponType.GnomeRailgun,
                transform.position + Vector3.up * m_settings.RailgunDropHeight,
                Quaternion.Euler(0f, transform.eulerAngles.y, 0f), Vector3.zero,
                scene: gameObject.scene);
            // A missing/unavailable pickup must not silently swallow the existing swarm outcome.
            return pickup != null;
        }

        private void HideIntact()
        {
            if (m_visual != null) m_visual.SetActive(false);
            if (m_hurtboxes != null)
                foreach (Collider box in m_hurtboxes) if (box != null) box.enabled = false;
        }

        // Reliable, unbuffered cosmetic event. Late joiners receive no destroyed network object.
        [ObserversRpc]
        private void BreakObserversRpc(Vector3 direction, uint seed)
        {
            m_broken = true;
            HideIntact();
            if (IsClientInitialized) PlayBreak(direction, seed);
        }

        private void PlayBreak(Vector3 direction, uint seed)
        {
            if (m_settings == null || m_settings.FracturedPrefab == null) return;
            GardenGnomeDebris debris = Instantiate(m_settings.FracturedPrefab, transform.position, transform.rotation);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(debris.gameObject, gameObject.scene);
            debris.transform.localScale = transform.lossyScale;
            debris.Play(m_settings, direction, seed);
        }

        private void OnCollisionEnter(Collision collision) => HandleCollision(collision);
        private void OnCollisionStay(Collision collision) => HandleCollision(collision);
        private void HandleCollision(Collision collision)
        {
            if (!HasDestructionAuthority || m_broken) return;
            var thief=collision.collider.GetComponentInParent<ThiefHealth>();
            if(thief!=null && thief.IsAlive)
            {ApplyImpactServer(collision.relativeVelocity.magnitude,transform.position-thief.transform.position,thief);return;}
            if(collision.rigidbody == null)return;
            Transform other = collision.rigidbody.transform;
            bool vehicle = other.GetComponentInParent<TruckController>() != null ||
                other.GetComponentInParent<MagneticHoverboardController>() != null ||
                other.GetComponentInParent<TrafficVehicleController>() != null ||
                other.GetComponentInParent<SledController>() != null ||
                other.GetComponentInParent<ShoppingTrolleyController>() != null;
            if (!vehicle) return;
            Vector3 direction = transform.position - other.position;
            Component instigator=null;
            var truck=other.GetComponentInParent<TruckController>();
            var board=other.GetComponentInParent<MagneticHoverboardController>();
            var trolley=other.GetComponentInParent<ShoppingTrolleyController>();
            if(truck!=null)instigator=ResolveInstigator(truck.Driver);
            else if(board!=null)instigator=ResolveInstigator(board.Driver);
            else if(trolley!=null)instigator=ResolveInstigator(trolley.Driver);
            ApplyImpactServer(collision.relativeVelocity.magnitude, direction, instigator);
        }

        private void FixedUpdate()
        {
            // NavMeshAgents and kinematic props do not reliably emit physics collision callbacks.
            if(!HasDestructionAuthority || m_broken || Time.time<m_nextThiefProbe || m_hurtboxes==null)return;
            m_nextThiefProbe=Time.time+.1f;
            foreach(var box in m_hurtboxes)
            {
                if(box==null || !box.enabled)continue;
                Bounds bounds=box.bounds;
                int count=Physics.OverlapBoxNonAlloc(bounds.center,bounds.extents,m_thiefContacts,Quaternion.identity,~0,QueryTriggerInteraction.Collide);
                Collider[] contacts=count==m_thiefContacts.Length?Physics.OverlapBox(bounds.center,bounds.extents,Quaternion.identity,~0,QueryTriggerInteraction.Collide):m_thiefContacts;
                if(contacts!=m_thiefContacts)count=contacts.Length;
                for(int i=0;i<count;i++)
                {
                    var collider=contacts[i];var thief=collider.GetComponentInParent<ThiefHealth>();
                    if(thief==null || !thief.IsAlive || !thief.IsServerInitialized)continue;
                    var agent=thief.GetComponent<NavMeshAgent>();
                    if(agent==null || !agent.enabled || !agent.isOnNavMesh || agent.velocity.magnitude<MinimumImpactSpeed)continue;
                    if(!Physics.ComputePenetration(box,box.transform.position,box.transform.rotation,collider,collider.transform.position,collider.transform.rotation,out _,out _))continue;
                    ApplyImpactServer(agent.velocity.magnitude,agent.velocity,thief);return;
                }
            }
        }
    }
}
