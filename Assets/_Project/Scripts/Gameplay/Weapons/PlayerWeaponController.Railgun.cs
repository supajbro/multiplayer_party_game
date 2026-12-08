using System;
using System.Collections.Generic;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Player;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    public struct RailgunState
    {
        public float Charge, Heat;
        public int Energy;
        public bool Charging, Firing, Overheated;
        public uint ShotSequence;
    }

    public sealed partial class PlayerWeaponController
    {
        [Header("Gnome Railgun")]
        [SerializeField] private GnomeRailgunSettings m_railgunSettings;
        private readonly SyncVar<RailgunState> m_railgunState = new();
        private readonly float[] m_storedRailgunHeat = new float[InventorySlotCount];
        private readonly bool[] m_storedRailgunOverheated = new bool[InventorySlotCount];
        private bool m_railgunHeld, m_railgunCharging, m_railgunFiring, m_sentRailgunHeld;
        private float m_railgunChargeStarted, m_railgunInputUntil, m_railgunNextShot, m_railgunNextPublish;
        private float m_nextRailgunInput;
        private Vector3 m_railgunAimOrigin, m_railgunAimDirection;
        private uint m_railgunShotSequence;
        public GnomeRailgunSettings RailgunDefinition => m_railgunSettings;
        public bool RailgunEquipped => m_equippedIndex.Value == (int)PlayerWeaponType.GnomeRailgun;
        public float RailgunChargeFraction => RailgunEquipped ? m_railgunState.Value.Charge : 0f;
        public float RailgunHeatFraction => RailgunEquipped ? m_railgunState.Value.Heat : 0f;
        public bool RailgunOverheated => RailgunEquipped && m_railgunState.Value.Overheated;
        public bool RailgunFiring => RailgunEquipped && m_railgunState.Value.Firing;
        public int RailgunEnergy => RailgunEquipped ? m_railgunState.Value.Energy : 0;
        public uint RailgunShotSequence => m_railgunState.Value.ShotSequence;

        private void EnsureRailgunModel()
        {
            m_railgunSettings ??= Resources.Load<GnomeRailgunSettings>(GnomeRailgunSettings.ResourcesPath);
            int index = (int)PlayerWeaponType.GnomeRailgun;
            m_weaponModels[index] ??= FindDescendant(transform, "Weapon_GnomeRailgun");
            if (m_wheelieSettings != null || m_weaponModels[index] != null || m_railgunSettings?.EquippedPrefab == null) return;
            Transform mount = m_weaponModels[(int)PlayerWeaponType.GrappleGun];
            if (mount == null) return;
            var model = Instantiate(m_railgunSettings.EquippedPrefab, mount.parent, false).transform;
            model.name = "Weapon_GnomeRailgun";
            model.localPosition = mount.localPosition; model.localRotation = mount.localRotation;
            Vector3 scale = mount.parent.lossyScale;
            model.localScale = new Vector3(1f / Mathf.Max(.0001f, Mathf.Abs(scale.x)),
                1f / Mathf.Max(.0001f, Mathf.Abs(scale.y)), 1f / Mathf.Max(.0001f, Mathf.Abs(scale.z)));
            m_weaponModels[index] = model; m_muzzles[index] = FindDescendant(model, "MuzzleSocket");
        }

        private void UpdateRailgunInput()
        {
            if (!IsOwner || !IsClientInitialized) return;
            bool held = RailgunEquipped && m_input != null && m_input.isActiveAndEnabled && m_input.ShootHeld &&
                m_health != null && m_health.IsAlive && !m_health.IsKnockedDown &&
                !(m_couchCarrier != null && m_couchCarrier.IsCarrying) &&
                !CouchGuys.Networking.PlayerDebugMenu.IsOpen && !CouchGuys.Networking.GameplaySessionController.BlocksLocalInput &&
                !CouchGuys.UI.DispatcherMenuController.IsLocalInteractionActive;
            if (!held && !m_sentRailgunHeld || held && m_sentRailgunHeld && Time.unscaledTime < m_nextRailgunInput) return;
            Ray ray = m_aimCamera != null ? m_aimCamera.ViewportPointToRay(new Vector3(.5f,.5f,0f)) :
                new Ray(m_health.AimPoint, transform.forward);
            RequestRailgunInputServerRpc(held, ray.origin, ray.direction);
            m_sentRailgunHeld = held; m_nextRailgunInput = Time.unscaledTime + .1f;
        }

        // Ownership-required intent only: clients never send charge duration, damage, heat or energy.
        [ServerRpc]
        private void RequestRailgunInputServerRpc(bool held, Vector3 origin, Vector3 direction)
            => ReceiveRailgunIntentServer(held, origin, direction);

        private void ReceiveRailgunIntentServer(bool held, Vector3 origin, Vector3 direction)
        {
            if (!IsServerInitialized) return;
            if (!held) { CancelRailgunChargeServer(); return; }
            if (!RailgunEquipped || !CanHandleWeaponServer ||
                !IsFinite(origin) || !IsFinite(direction) || direction.sqrMagnitude < .5f || direction.sqrMagnitude > 1.5f ||
                (origin - m_health.AimPoint).sqrMagnitude > m_maximumAimOriginDistance * m_maximumAimOriginDistance)
            { CancelRailgunChargeServer(); return; }
            m_railgunAimOrigin = origin; m_railgunAimDirection = direction.normalized;
            m_railgunHeld = true; m_railgunInputUntil = Time.unscaledTime + .45f;
            GetComponent<PlayerEmoteController>()?.InterruptServer();
        }

        private void CancelRailgunChargeServer()
        {
            if (!IsServerInitialized) return;
            m_railgunHeld = m_railgunCharging = m_railgunFiring = false;
            PublishRailgunState(true);
        }

        private void UpdateRailgunServer()
        {
            if (!IsServerInitialized || m_railgunSettings == null) return;
            WeaponDefinition weapon = m_railgunSettings.Weapon;
            bool valid = RailgunEquipped && CanHandleWeaponServer &&
                GetInventoryWeaponIndex(SelectedHotbarSlot) == (int)PlayerWeaponType.GnomeRailgun &&
                Time.time >= m_switchCompleteAt;
            if (!valid || Time.unscaledTime > m_railgunInputUntil)
                m_railgunHeld = m_railgunCharging = m_railgunFiring = false;
            int selected = SelectedHotbarSlot;
            for (int slot = 0; slot < m_inventory.Count; slot++)
            {
                if (m_inventory[slot] != (int)PlayerWeaponType.GnomeRailgun) continue;
                if (slot != selected || (!(m_railgunCharging || m_railgunFiring) && Time.time >= m_railgunNextShot))
                    m_storedRailgunHeat[slot] = Mathf.MoveTowards(m_storedRailgunHeat[slot], 0f, weapon.CoolingRate * Time.deltaTime);
                if (m_storedRailgunHeat[slot] <= weapon.MaximumHeat * weapon.OverheatRecoveryFraction)
                    m_storedRailgunOverheated[slot] = false;
            }
            bool canUse = valid && m_railgunHeld && !m_storedRailgunOverheated[selected] &&
                m_magazine[(int)PlayerWeaponType.GnomeRailgun] >= weapon.EnergyPerShot;
            if (!canUse) m_railgunCharging = m_railgunFiring = false;
            else if (m_railgunFiring)
            {
                if (Time.time >= m_railgunNextShot) FireRailgunServer(weapon);
            }
            else if (!m_railgunCharging)
            {
                if (Time.time >= m_railgunNextShot)
                { m_railgunCharging = true; m_railgunChargeStarted = Time.time; PublishRailgunState(true); }
            }
            else if (Time.time - m_railgunChargeStarted >= weapon.ChargeTime)
            {
                m_railgunCharging = false;
                m_railgunFiring = true;
                FireRailgunServer(weapon);
            }
            PublishRailgunState(false);
        }

        private void PublishRailgunState(bool immediate)
        {
            if (!IsServerInitialized || m_railgunSettings == null || !immediate && Time.unscaledTime < m_railgunNextPublish) return;
            var weapon = m_railgunSettings.Weapon; int slot = SelectedHotbarSlot;
            m_railgunState.Value = new RailgunState {
                Charge = RailgunEquipped && m_railgunFiring ? 1f : RailgunEquipped && m_railgunCharging ? Mathf.Clamp01((Time.time - m_railgunChargeStarted) / weapon.ChargeTime) : 0f,
                Charging = RailgunEquipped && m_railgunCharging,
                Firing = RailgunEquipped && m_railgunFiring,
                Heat = RailgunEquipped ? Mathf.Clamp01(m_storedRailgunHeat[slot] / weapon.MaximumHeat) : 0f,
                Overheated = RailgunEquipped && m_storedRailgunOverheated[slot],
                Energy = m_magazine[(int)PlayerWeaponType.GnomeRailgun], ShotSequence = m_railgunShotSequence };
            m_railgunNextPublish = Time.unscaledTime + .05f;
        }

        private void FireRailgunServer(WeaponDefinition weapon)
        {
            // Only the server can enter sustained fire after a full charge. Commit
            // each pulse once at the configured interval, without charging again.
            if (!IsServerInitialized || !m_railgunFiring || !m_railgunHeld || !CanHandleWeaponServer || Time.time < m_railgunNextShot) return;
            int index = (int)PlayerWeaponType.GnomeRailgun, slot = SelectedHotbarSlot;
            if (!RailgunEquipped || m_magazine[index] < weapon.EnergyPerShot || m_storedRailgunOverheated[slot]) return;
            m_railgunNextShot = Time.time + Mathf.Max(.05f, weapon.FireInterval);
            m_magazine[index] -= weapon.EnergyPerShot; m_storedMagazines[slot] = m_magazine[index];
            m_storedRailgunHeat[slot] = Mathf.Min(weapon.MaximumHeat, m_storedRailgunHeat[slot] + weapon.HeatPerShot);
            m_storedRailgunOverheated[slot] = m_storedRailgunHeat[slot] >= weapon.MaximumHeat;
            if (m_storedRailgunOverheated[slot] || m_magazine[index] < weapon.EnergyPerShot) m_railgunFiring = false;
            m_railgunShotSequence++;
            Vector3 muzzle = GetMuzzlePosition(index, m_health.AimPoint);
            float trace = CalculateAimTraceDistance(m_railgunAimOrigin, m_railgunAimDirection, muzzle, weapon.Range);
            Vector3 aim = m_railgunAimOrigin + m_railgunAimDirection * trace;
            bool aimHit = TryGetNearestNonSelfHit(m_railgunAimOrigin, m_railgunAimDirection, trace, out var first);
            if (aimHit) aim = first.point;
            Vector3 direction = (aim - muzzle).sqrMagnitude > .001f ? (aim - muzzle).normalized : m_railgunAimDirection;
            Vector3[] ends; Vector3[] normals; byte[] surfaces;
            if (aimHit && PenetrableRailgunTarget(first.collider) == null && Vector3.Dot(first.point-muzzle,m_railgunAimDirection) < 0f)
                ends = ResolveWeaponHitsServer(muzzle, m_railgunAimDirection, weapon, out normals, out surfaces, null, first);
            else ends = ResolveRailgunHitsServer(muzzle, direction, weapon, out normals, out surfaces);
            CouchGuys.Gameplay.Pedestrians.PedestrianManager.ReportGunshotServer(muzzle);
            ShowShotObserversRpc(index, muzzle, ends, normals, surfaces);
            if (Owner.IsValid) SendWeaponStateTargetRpc(Owner, index, m_magazine[index], 0, false);
            PublishRailgunState(true);
        }

        private Vector3[] ResolveRailgunHitsServer(Vector3 origin, Vector3 direction, WeaponDefinition weapon,
            out Vector3[] normals, out byte[] surfaces)
        {
            var hits = Physics.RaycastAll(origin, direction, weapon.Range, m_hitMask, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a,b) => a.distance.CompareTo(b.distance));
            var seen = new HashSet<Component>(); var points = new List<Vector3>();
            var ns = new List<Vector3>(); var ss = new List<byte>();
            Vector3 endpoint = origin + direction * weapon.Range;
            foreach (var hit in hits)
            {
                if (hit.collider.GetComponentInParent<PlayerWeaponController>() == this ||
                    !CouchGuys.Gameplay.Pedestrians.PedestrianController.IsBulletHit(hit.collider)) continue;
                Component actor = PenetrableRailgunTarget(hit.collider);
                if (actor != null && !seen.Add(actor)) continue;
                // Reuse the existing weapon damage/knockback/hostile confirmation path for each unique actor.
                ResolveWeaponHitsServer(origin, direction, weapon, out _, out _, null, hit);
                points.Add(hit.point); ns.Add(hit.normal); ss.Add((byte)ClassifySurface(hit.collider));
                if (actor == null) { endpoint = hit.point; break; }
            }
            points.Add(endpoint); ns.Add(Vector3.zero); ss.Add((byte)WeaponImpactSurface.None);
            normals = ns.ToArray(); surfaces = ss.ToArray(); return points.ToArray();
        }

        private static Component PenetrableRailgunTarget(Collider c)
        {
            if (c.GetComponentInParent<ThiefHealth>() is ThiefHealth thief) return thief;
            if (c.GetComponentInParent<PlayerHealth>() is PlayerHealth player) return player;
            if (c.GetComponentInParent<CouchGuys.Gameplay.Gnomes.AngryGnome>() is Component angry) return angry;
            if (c.GetComponentInParent<JetpackFlyerController>() is Component flyer) return flyer;
            if (c.GetComponentInParent<CouchGuys.Gameplay.Pedestrians.PedestrianController>() is Component pedestrian) return pedestrian;
            return null;
        }
    }
}
