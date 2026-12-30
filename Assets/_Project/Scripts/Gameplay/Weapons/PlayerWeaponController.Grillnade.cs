using UnityEngine;
using FishNet.Object;
using CouchGuys.ProceduralGeneration;

namespace CouchGuys.Gameplay.Weapons
{
    public sealed partial class PlayerWeaponController
    {
        private const int GrillIndex = (int)PlayerWeaponType.Grillnade;
        public GrillnadeSettings GrillSettings { get; private set; }
        private WeaponDefinition m_grillWeapon;
        private GoldenCouchAimView m_grillView;
        private float m_grillStart = -1, m_grillLocalStart;
        private int m_grillSlot = -1;
        private bool m_grillPad;

        private void EnsureGrillnade()
        {
            if (m_wheelieSettings != null) return;
            GrillSettings = GrillnadeSettings.Load();
            if (!GrillSettings) return;
            m_grillWeapon = WeaponDefinition.CreateGrillnade(GrillSettings);
            var mount = m_weaponModels[(int)PlayerWeaponType.GrappleGun];
            if (!mount || m_weaponModels[GrillIndex] || !GrillSettings.Held) return;
            Transform model = Instantiate(GrillSettings.Held, mount.parent, false).transform;
            model.name = "Weapon_Grillnade";
            model.SetPositionAndRotation(mount.position + mount.rotation * GrillSettings.GripOffset, mount.rotation);
            var s = mount.parent.lossyScale;
            model.localScale = new Vector3(1f/s.x, 1f/s.y, 1f/s.z);
            m_weaponModels[GrillIndex] = model;
        }

        public int GetGrillnadeCount(int slot) => GetInventoryWeaponIndex(slot) == GrillIndex &&
            slot < m_healingQuantities.Count ? m_healingQuantities[slot] : 0;

        private void RemoveGrillnade(int slot)
        {
            if (--m_healingQuantities[slot] > 0) return;
            m_inventory[slot] = -1;
            m_storedMagazines[slot] = 0;
            if (slot == SelectedHotbarSlot) m_equippedIndex.Value = -1;
        }

        private bool GrillSelected => m_equippedIndex.Value == GrillIndex &&
            GetInventoryWeaponIndex(SelectedHotbarSlot) == GrillIndex && GrillSettings != null;

        private void UpdateGrillnade()
        {
            if (IsServerInitialized && m_grillStart >= 0 && (!GrillSelected || !CanHandleWeaponServer))
                m_grillStart = -1;
            if (!IsOwner || !IsClientInitialized) return;
            if (!GrillSelected || !CanReleaseItemLocally || !m_input.CouchInputAvailable || m_couchCarrier != null && m_couchCarrier.InTeammateGrab ||
                m_pendingHotbarSlot >= 0 || m_releaseSlot >= 0 || Networking.PlayerDebugMenu.IsOpen ||
                Networking.GameplaySessionController.BlocksLocalInput || UI.DispatcherMenuController.IsLocalInteractionActive ||
                (m_grillSlot >= 0 && m_grillSlot != SelectedHotbarSlot))
            {
                if (m_grillSlot >= 0) EndGrillAim(Vector3.zero, 0);
                return;
            }
            if (m_grillSlot < 0)
            {
                if (!m_input.CouchFireDown || Time.time < m_nextLocalRequestTime) return;
                m_grillSlot = SelectedHotbarSlot;
                m_grillPad = m_input.CouchPad;
                m_grillLocalStart = Time.time;
                BeginGrillServerRpc(m_grillSlot);
                if (!m_grillView && GrillSettings.Aim)
                {
                    m_grillView = Instantiate(GrillSettings.Aim, transform);
                    m_grillView.ShowPrompt(false, false);
                    m_grillView.radius = GrillSettings.BodyRadius;
                    m_grillView.landingRadius = GrillSettings.Radius;
                }
            }
            Vector3 heading = Vector3.ProjectOnPlane(m_aimCamera ? m_aimCamera.transform.forward : transform.forward, Vector3.up);
            if (heading.sqrMagnitude < .001f) heading = transform.forward;
            heading.Normalize();
            float power = Mathf.Clamp01((Time.time - m_grillLocalStart) / GrillSettings.ChargeSeconds);
            if (!m_input.CouchFireHeld) { EndGrillAim(heading, power); return; }
            if (!m_grillView) return;
            Vector3 origin = m_health.AimPoint;
            var velocity = GrillSettings.Velocity(heading, power, origin.y - transform.position.y);
            float distance = m_grillView.Trace(origin, velocity, -GrillSettings.Gravity, transform, true);
            m_grillView.ShowPower(power, distance, m_grillPad, true, true);
        }

        private void EndGrillAim(Vector3 heading, float power)
        {
            if (m_grillView) m_grillView.ClearAim();
            FinishGrillServerRpc(m_grillSlot, heading, power);
            m_grillSlot = -1;
        }

        [ServerRpc]
        private void BeginGrillServerRpc(int slot)
        {
            m_grillStart = GrillSelected && CanHandleWeaponServer && slot == SelectedHotbarSlot ? Time.time : -1;
        }

        [ServerRpc]
        private void FinishGrillServerRpc(int slot, Vector3 heading, float power)
        {
            float start = m_grillStart;
            m_grillStart = -1;
            heading.y = 0;
            if (start < 0 || !GrillSelected || !CanHandleWeaponServer || slot != SelectedHotbarSlot ||
                !IsFinite(heading) || !float.IsFinite(power) || heading.sqrMagnitude < .5f ||
                heading.sqrMagnitude > 1.5f || !GrillSettings.Projectile || Time.time < m_switchCompleteAt) return;
            power = Mathf.Min(Mathf.Clamp01(power), Mathf.Clamp01((Time.time - start + .1f) / GrillSettings.ChargeSeconds));
            Vector3 origin = m_health.AimPoint;
            var projectile = Instantiate(GrillSettings.Projectile, origin, Quaternion.LookRotation(heading));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(projectile.gameObject, gameObject.scene);
            projectile.ThrowGrillnade(this, m_health, GrillSettings.Velocity(heading.normalized, power, origin.y - transform.position.y));
            ServerManager.Spawn(projectile.NetworkObject);
            ClearItemReleaseServer();
            RemoveGrillnade(slot);
            PlayReleaseAudioServer(true, false);
        }
    }
}

