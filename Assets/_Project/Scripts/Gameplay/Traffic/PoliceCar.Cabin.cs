using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Player;
using UnityEngine;

namespace CouchGuys.Gameplay.Traffic
{
    public sealed partial class PoliceCar
    {
        [Header("Single seat")]
        [SerializeField] private Transform m_driverSeat;
        [SerializeField] private GameObject m_officer;
        [SerializeField] private MeshFilter[] m_windows;
        [SerializeField] private ParticleSystem m_glassBurst;
        [SerializeField, Min(1)] private float m_driverHealth = 60f;
        [SerializeField, Min(.1f)] private float m_entryDistance = 2.8f;
        [SerializeField, Min(1)] private float m_abandonedLifetime = 180f;
        [SerializeField] private Vector3 m_headCenter = new(-.38f, 1.69f, -.11f);
        [SerializeField] private Vector3 m_chestCenter = new(-.38f, 1.43f, -.11f);
        [SerializeField, Min(.05f)] private float m_hitRadius = .205f;

        private float m_officerDamage, m_expireAt, m_lastInput;
        private bool m_shooting;
        private float m_throttle, m_cameraYaw;
        private PlayerTruckInteractor m_driver;
        private readonly System.Collections.Generic.List<(Collider rider, Collider car)> m_seatIgnores = new();
        private Vector3[][] m_vertices;
        private int[][] m_indices;
        internal Transform DriverSeat => m_driverSeat;
        internal bool OnDuty => m_vehicle != null && !m_vehicle.OfficerDown;
        internal bool HasDriver => m_vehicle != null && m_vehicle.PatrolOccupied;
        internal TrafficVehicleController Vehicle => m_vehicle;

        internal bool CanEnter(Vector3 point)
        {
            if (!isActiveAndEnabled || m_driverSeat == null || m_vehicle == null || !m_vehicle.IsSpawned ||
                m_vehicle.IsDestroyed || !m_vehicle.OfficerDown || HasDriver || m_vehicle.IsBatLaunched ||
                Weapons.BalloonLiftEffect.IsLifted(this) || transform.up.y < .55f) return false;
            Vector3 door = transform.position + transform.up * .85f;
            Vector3 from = point + Vector3.up * .85f;
            if ((door - from).sqrMagnitude > m_entryDistance * m_entryDistance) return false;
            return !Physics.Linecast(Vector3.MoveTowards(from, door, .45f), door, out var hit,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.collider.transform.IsChildOf(transform);
        }

        internal bool TryClaim(PlayerTruckInteractor driver)
        {
            if (!m_vehicle.IsServerInitialized || driver == null || m_driver != null || !CanEnter(driver.transform.position)) return false;
            m_driver = driver;
            m_lastInput = float.NegativeInfinity;
            // A collider carried by the seated player follows the car every frame. Resolving
            // that overlap repeatedly can propel the whole chassis, even with no throttle.
            var chassis = GetComponentsInChildren<Collider>();
            foreach (var rider in driver.GetComponentsInChildren<Collider>())
            {
                if (!rider.enabled || rider.isTrigger) continue;
                foreach (var part in chassis)
                {
                    if (!part.enabled || part.isTrigger || Physics.GetIgnoreCollision(rider, part)) continue;
                    Physics.IgnoreCollision(rider, part);
                    m_seatIgnores.Add((rider, part));
                }
            }
            m_vehicle.SetPatrolOccupied(true);
            return true;
        }

        internal void Release(PlayerTruckInteractor driver)
        {
            if (m_driver != driver) return;
            foreach (var pair in m_seatIgnores)
                if (pair.rider != null && pair.car != null)
                    Physics.IgnoreCollision(pair.rider, pair.car, false);
            m_seatIgnores.Clear();
            m_driver = null;
            m_shooting = false;
            m_throttle = 0f;
            m_expireAt = Time.time + m_abandonedLifetime;
            m_vehicle.SetPatrolOccupied(false);
        }

        internal void ReleaseDriver()
        {
            if (m_driver != null) m_driver.ExitPatrolServer(this, true);
        }

        internal void SetInput(PlayerTruckInteractor driver, float throttle, float cameraYaw, bool shooting)
        {
            if (driver == null || driver != m_driver || !float.IsFinite(throttle) ||
                !float.IsFinite(cameraYaw) || cameraYaw < 0f || cameraYaw > 360f) return;
            m_throttle = Mathf.Clamp(throttle, -1f, 1f);
            m_cameraYaw = cameraYaw;
            m_shooting = shooting;
            m_lastInput = Time.time;
        }

        private void DriveCivilian(RogueVehicleMotor motor, RogueCarSettings settings)
        {
            if (m_driver == null)
            {
                motor.BrakeManual(settings);
                if (Time.time >= m_expireAt) m_vehicle.Despawn(FishNet.Object.DespawnType.Destroy);
                return;
            }
            bool fresh = Time.time - m_lastInput <= .35f;
            if (fresh && m_shooting && Time.time >= m_nextShot &&
                m_driver.TryGetComponent(out Weapons.PlayerWeaponController weapons))
                TryFire(weapons, null);
            float steering = motor.DriveManual(settings, fresh ? m_throttle : 0f,
                fresh ? m_cameraYaw : transform.eulerAngles.y);
            m_vehicle.UpdateRogueImpactsServer(steering * 32f);
        }

        // Test the saved glass triangles beyond the coarse chassis collider.
        // The panes have outward winding so a shot cannot enter through the roof or door.
        internal int FindPane(Ray ray, out float distance)
        {
            distance = float.PositiveInfinity;
            if (m_windows == null) return -1;
            if (m_vertices == null)
            {
                m_vertices = new Vector3[m_windows.Length][];
                m_indices = new int[m_windows.Length][];
                for (int i = 0; i < m_windows.Length; ++i)
                {
                    Mesh mesh = m_windows[i].sharedMesh;
                    m_vertices[i] = mesh.vertices;
                    m_indices[i] = mesh.triangles;
                }
            }
            int pane = -1;
            for (int i = 0; i < m_windows.Length; ++i)
            {
                if (!m_windows[i].sharedMesh.bounds.IntersectRay(ray)) continue;
                var vertices = m_vertices[i];
                var indices = m_indices[i];
                for (int j = 0; j < indices.Length; j += 3)
                {
                    Vector3 a = vertices[indices[j]];
                    Vector3 ab = vertices[indices[j+1]] - a, ac = vertices[indices[j+2]] - a;
                    Vector3 p = Vector3.Cross(ray.direction, ac);
                    float det = Vector3.Dot(ab, p);
                    if (det <= 1e-7f) continue;
                    Vector3 delta = ray.origin - a;
                    float u = Vector3.Dot(delta, p);
                    if (u < 0 || u > det) continue;
                    Vector3 q = Vector3.Cross(delta, ab);
                    float v = Vector3.Dot(ray.direction, q);
                    if (v < 0 || u + v > det) continue;
                    float d = Vector3.Dot(ac, q) / det;
                    if (d < 0 || d >= distance) continue;
                    distance = d;
                    pane = i;
                }
            }
            return pane;
        }

        internal bool HitsOfficer(Ray ray, float entry)
        {
            bool Hits(Vector3 center)
            {
                float d = Vector3.Dot(center - ray.origin, ray.direction);
                return d >= entry && (ray.GetPoint(d) - center).sqrMagnitude <= m_hitRadius * m_hitRadius;
            }
            return Hits(m_headCenter) || Hits(m_chestCenter);
        }

        internal bool HitCabin(Ray shot, float damage)
        {
            Ray ray = new(transform.InverseTransformPoint(shot.origin), transform.InverseTransformDirection(shot.direction));
            int pane = FindPane(ray, out float distance);
            if (pane < 0) return false;
            if (m_vehicle.BreakPane(pane, ray.GetPoint(distance))) return true;
            if (!OnDuty || !HitsOfficer(ray, distance)) return false;
            m_officerDamage += damage;
            if (m_officerDamage >= m_driverHealth)
            {
                m_cue?.CancelServer();
                ReportDestroyed();
                Delivery.DeliveryManager.DropCashServer(m_vehicle, Delivery.CashTier.Officer);
                m_vehicle.ReplacePatrolServer(m_policy);
            }
            return true;
        }

        internal void StartAbandonedLifetime() => m_expireAt = Time.time + m_abandonedLifetime;

        internal void ApplyCabin(int broken, bool down)
        {
            if (m_officer != null) m_officer.SetActive(!down);
            if (m_windows == null) return;
            for (int i = 0; i < m_windows.Length; ++i)
                m_windows[i].gameObject.SetActive((broken & (1 << i)) == 0);
        }

        internal void Shatter(Vector3 local)
        {
            if (m_glassBurst == null) return;
            m_glassBurst.transform.localPosition = local;
            m_glassBurst.Emit(30);
        }
    }
}
