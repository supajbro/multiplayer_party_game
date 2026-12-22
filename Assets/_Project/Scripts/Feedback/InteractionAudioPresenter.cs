using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.ShoppingTrolley;
using CouchGuys.Gameplay.Weapons;
using CouchGuys.Player;
using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Feedback
{
    /// <summary>Presentation of existing replicated state; never changes gameplay or sends input.</summary>
    [DefaultExecutionOrder(250)]
    [DisallowMultipleComponent]
    public sealed class InteractionAudioPresenter : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float m_volume = 1f;
        [SerializeField, Min(.1f)] private float m_movementThreshold = .4f;
        [SerializeField, Min(.1f)] private float m_impactCooldown = .25f;
        private NetworkObject m_network;
        private PlayerHealth m_health;
        private PlayerStamina m_stamina;
        private PlayerWeaponController m_weapon;
        private PlayerTruckInteractor m_truck;
        private PlayerHoverboardInteractor m_board;
        private PlayerEmoteController m_emote;
        private CouchCarryController m_couch;
        private ShoppingTrolleyController m_trolley;
        private InteractionAudioVoice.Handle m_motion, m_charge, m_beam, m_pull, m_revive;
        private bool m_ready, m_alive, m_knocked, m_exhausted, m_emoting, m_loaded, m_reloading;
        private bool m_grapple, m_overheat, m_throwReady;
        private int m_carriers, m_slot, m_item, m_magazine;
        private Object m_vehicle, m_driver;
        private Vector3 m_position;
        private float m_nextImpact;

        private void Awake()
        {
            m_network = GetComponent<NetworkObject>();
            m_health = GetComponent<PlayerHealth>();
            m_stamina = GetComponent<PlayerStamina>();
            m_weapon = GetComponent<PlayerWeaponController>();
            m_truck = GetComponent<PlayerTruckInteractor>();
            m_board = GetComponent<PlayerHoverboardInteractor>();
            m_emote = GetComponent<PlayerEmoteController>();
            m_couch = GetComponent<CouchCarryController>();
            m_trolley = GetComponent<ShoppingTrolleyController>();
            if (m_weapon != null) m_weapon.LocalHitConfirmed += Hit;
        }

        private void Hit(bool elimination)
        {
            if (m_network != null && m_network.IsOwner)
                Play(elimination ? InteractionCue.Elimination : InteractionCue.Hit, true);
        }

        private void Play(InteractionCue cue, bool local = false, float strength = 1f) =>
            InteractionAudioVoice.Play(cue, transform.position, m_volume * strength, local);

        private void Loop(ref InteractionAudioVoice.Handle voice, InteractionCue cue, bool active, float strength = 1f, bool local = false) =>
            InteractionAudioVoice.SetLoop(ref voice, cue, transform, active, strength * m_volume, local);

        private void LateUpdate()
        {
            if (m_network == null || !m_network.IsClientInitialized || !m_network.IsSpawned)
            {
                m_ready = false;
                StopLoops();
                return;
            }
            bool first = !m_ready;
            float speed = first || Time.deltaTime <= 0f ? 0f :
                Vector3.ProjectOnPlane(transform.position - m_position, Vector3.up).magnitude / Time.deltaTime;
            m_position = transform.position;
            if (m_couch != null) UpdateCargo(first, speed);
            if (m_trolley != null) UpdateTrolley(first, speed);
            if (m_health != null) UpdatePlayer(first);
            m_ready = true;
        }

        private void UpdateCargo(bool first, float speed)
        {
            int carriers = m_couch.ActiveCarrierCount;
            bool loaded = m_couch.IsLoaded;
            if (!first)
            {
                if (loaded != m_loaded) Play(loaded ? InteractionCue.CargoLoad : InteractionCue.CargoUnload);
                if (carriers < m_carriers && !loaded) Play(InteractionCue.Release);
            }
            m_carriers = carriers;
            m_loaded = loaded;
            // Ground contact is tracked by the existing physics controller. No scrape in flight.
            Loop(ref m_motion, InteractionCue.CouchDrag, !loaded && m_couch.IsPickupAvailable &&
                m_couch.HasRecentGroundContact && speed > m_movementThreshold,
                Mathf.Clamp01(speed / 4f) * .65f);
        }

        private void UpdateTrolley(bool first, float speed)
        {
            var driver = m_trolley.Driver;
            if (!first && driver != m_driver)
                Play(driver != null ? InteractionCue.TrolleyGrab : InteractionCue.TrolleyRelease);
            m_driver = driver;
            Loop(ref m_motion, InteractionCue.TrolleyRoll, speed > m_movementThreshold,
                Mathf.Clamp01(speed / 5f));
        }

        private void UpdatePlayer(bool first)
        {
            if (m_network.IsOwner) InteractionAudioVoice.SetListener(transform);
            bool alive = m_health.IsAlive, knocked = m_health.IsKnockedDown;
            bool exhausted = m_stamina != null && m_stamina.IsExhausted;
            bool emoting = m_emote != null && m_emote.IsEmoting;
            Object vehicle = m_truck != null && m_truck.CurrentTruck != null ? m_truck.CurrentTruck :
                m_board != null ? m_board.CurrentBoard : null;
            if (!first)
            {
                if ((!alive && m_alive) || (knocked && !m_knocked && alive)) Play(InteractionCue.Shutdown);
                if (alive && (!m_alive || !knocked && m_knocked)) Play(InteractionCue.Reboot);
                if (emoting && !m_emoting) Play(InteractionCue.Emote);
                if (vehicle != m_vehicle)
                {
                    if (m_vehicle != null) Play(m_vehicle is CouchGuys.Gameplay.Vehicles.TruckController ? InteractionCue.TruckExit : InteractionCue.BoardExit);
                    if (vehicle != null) Play(vehicle is CouchGuys.Gameplay.Vehicles.TruckController ? InteractionCue.TruckEnter : InteractionCue.BoardEnter);
                }
                if (m_network.IsOwner && exhausted != m_exhausted)
                    Play(exhausted ? InteractionCue.Exhausted : InteractionCue.Recharged, true);
            }
            m_alive = alive; m_knocked = knocked; m_emoting = emoting;
            m_exhausted = exhausted; m_vehicle = vehicle;
            Loop(ref m_revive, InteractionCue.Revive, m_health.IsBeingRevived);
            if (m_weapon == null) return;
            bool grapple = m_weapon.InteractionGrappleAttached;
            bool overheated = m_weapon.RailgunOverheated;
            if (!first)
            {
                if (grapple && !m_grapple) Play(InteractionCue.GrappleAttach);
                if (overheated != m_overheat) Play(overheated ? InteractionCue.Overheat : InteractionCue.Cooled);
            }
            m_grapple = grapple; m_overheat = overheated;
            Loop(ref m_pull, InteractionCue.GrapplePull, alive && !knocked && grapple, m_weapon.GrapplePullVolume);
            if (m_pull.Valid) m_pull.SetPitch(m_weapon.GrapplePullPitch);
            Loop(ref m_beam, InteractionCue.RailgunBeam, alive && m_weapon.RailgunFiring);
            bool throwing = m_network.IsOwner && m_weapon.InteractionThrowCharging;
            InteractionCue charge = throwing ? InteractionCue.ThrowCharge : InteractionCue.RailgunCharge;
            if (m_charge.Valid && m_charge.Cue != charge) { m_charge.Stop(); m_charge = default; }
            Loop(ref m_charge, charge, alive && !knocked && (throwing || m_weapon.InteractionRailgunCharging),
                throwing ? .65f : Mathf.Lerp(.3f, 1f, m_weapon.RailgunChargeFraction), throwing);
            if (m_charge.Valid) m_charge.SetPitch(Mathf.Lerp(.8f, 1.5f,
                throwing ? m_weapon.InteractionThrowFraction : m_weapon.RailgunChargeFraction));
            if (!m_network.IsOwner) return;
            bool reloading = m_weapon.IsReloading;
            int slot = m_weapon.SelectedHotbarSlot, item = m_weapon.GetInventoryWeaponIndex(slot);
            int magazine = m_weapon.CurrentMagazine;
            bool ready = m_weapon.InteractionThrowReady;
            if (!first && alive && !knocked)
            {
                if (slot != m_slot || item != m_item && item >= 0) Play(InteractionCue.Equip, true);
                if (reloading && !m_reloading) Play(InteractionCue.ReloadStart, true);
                // A switch/cancellation does not play a successful reload latch.
                if (!reloading && m_reloading && slot == m_slot && item == m_item && magazine > m_magazine)
                    Play(InteractionCue.ReloadComplete, true);
                if (ready && !m_throwReady) Play(InteractionCue.ThrowReady, true);
                if (magazine == 0 && m_magazine > 0 && item == m_item &&
                    (m_weapon.EquippedWeapon == PlayerWeaponType.GrappleGun || m_weapon.RailgunEquipped))
                    Play(InteractionCue.Depleted, true);
            }
            m_slot = slot; m_item = item; m_magazine = magazine; m_reloading = reloading; m_throwReady = ready;
        }

        // Called by the authoritative couch impact presentation RPC, once on each client.
        public void CouchImpact(float strength)
        {
            if (m_network == null || !m_network.IsClientInitialized || Time.time < m_nextImpact) return;
            m_nextImpact = Time.time + m_impactCooldown;
            Play(InteractionCue.CouchImpact, false, Mathf.Lerp(.3f, 1f, strength));
        }

        private void StopLoops()
        {
            Loop(ref m_motion, InteractionCue.CouchDrag, false);
            Loop(ref m_charge, InteractionCue.ThrowCharge, false);
            Loop(ref m_beam, InteractionCue.RailgunBeam, false);
            Loop(ref m_pull, InteractionCue.GrapplePull, false);
            Loop(ref m_revive, InteractionCue.Revive, false);
        }

        private void OnDisable() { StopLoops(); m_ready = false; }
        private void OnDestroy()
        {
            if (m_weapon != null) m_weapon.LocalHitConfirmed -= Hit;
        }
    }
}
