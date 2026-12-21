using CouchGuys.ProceduralGeneration;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Player
{
    public sealed partial class PlayerCouchCarrier
    {
        // The generated landmark is not a NetworkObject. Replicate its operator's
        // heading, elevation, charge and occupied flag on the existing player.
        private readonly SyncVar<Vector4> m_catapultAim = new();
        private GoldenCouchCatapult m_station;
        private Vector2 m_aim;
        private float m_charge, m_nextAimSend;
        private double m_chargeStart = -1, m_lastAim;
        private bool m_charging, m_finishing, m_seated, m_pad;

        private bool CanOperate(GoldenCouchCatapult station) =>
            station != null && station.isActiveAndEnabled && station.OnDeck(SledGrabOrigin) &&
            TryGetComponent(out PlayerHealth health) && health.CanCatapultLaunchServer &&
            !m_playerController.MovementLocked && !m_playerController.CatapultInFlight &&
            !(TryGetComponent(out PlayerShoppingTrolleyInteractor cart) && (cart.IsPushing || cart.RidingTrolley != null)) &&
            CarriedSled == null;

        private void UpdateCatapultOperator()
        {
            if (!IsSpawned) return;
            var state = m_catapultAim.Value;
            if (state.w == 0)
            {
                if (m_seated) LeaveCatapult();
                if (!IsOwner) return;
                var nearby = GoldenCouchCatapult.ForScene(gameObject.scene);
                if (nearby == null) return;
                bool canBoard = nearby.Available && m_input.CouchInputAvailable && CanOperate(nearby) &&
                    !GetComponent<PlayerHealth>().HasReviveInteraction;
                nearby.Prompt(canBoard, m_input.CouchPad);
                if (canBoard && m_input.CouchInteract)
                {
                    m_input.ConsumeCouchInteract();
                    TakeControlServerRpc();
                }
                return;
            }

            if (IsServerInitialized && (!CanOperate(m_station) || GoldenCouchCatapult.Clock - m_lastAim > 3))
            {
                LeaveCatapult();
                return;
            }
            if (!m_seated)
            {
                m_station ??= GoldenCouchCatapult.ForScene(gameObject.scene);
                if (m_station == null || !m_station.Claim(this)) return;
                m_seated = true;
                m_aim = new Vector2(state.x, state.y);
                GetComponent<CouchGuyAnimationDriver>()?.SetVehicleSeated(true, false);
                if (IsOwner)
                {
                    m_input.AimingCouch = true;
                    m_input.CouchHeading = m_aim.x;
                    // Preserve grip positions when bringing cargo aboard.
                    if (!IsCarrying && m_carrierCollider != null)
                        m_playerController.Teleport(m_station.SeatPosition(m_carrierCollider),
                            Quaternion.Euler(0, m_aim.x, 0));
                }
            }
            if (m_station == null || !m_station.isActiveAndEnabled)
            {
                LeaveCatapult();
                return;
            }
            if (IsOwner)
            {
                if (m_finishing) return;
                if (!m_input.CouchInputAvailable || m_input.CouchInteract)
                {
                    m_input.ConsumeCouchInteract();
                    m_finishing = true;
                    EndAimServerRpc(m_aim, -1);
                    return;
                }
                if (m_input.CouchPad) m_pad = true;
                else if (m_input.VehicleLook != Vector2.zero || m_input.VehicleShootHeld) m_pad = false;
                m_aim += m_input.CouchLook * m_station.Sensitivity;
                m_aim = m_station.ClampAim(m_aim);
                m_input.CouchHeading = m_aim.x;
                bool start = !m_charging && m_input.CouchFireDown;
                if (start) m_charging = true;
                if (start || Time.unscaledTime >= m_nextAimSend)
                {
                    UpdateAimServerRpc(m_aim, m_charging);
                    m_nextAimSend = Time.unscaledTime + .066f;
                }
                if (m_charging)
                {
                    m_charge = Mathf.Clamp01(m_charge + Time.deltaTime / m_station.ChargeSeconds);
                    if (!m_input.CouchFireHeld)
                    {
                        m_finishing = true;
                        EndAimServerRpc(m_aim, m_charge);
                        return;
                    }
                }
            }
            else
            {
                m_aim = new Vector2(state.x, state.y);
                m_charge = state.z;
            }
            m_station.Aim(this, m_aim, m_charge, m_playerController.Gravity, SledGrabOrigin, IsOwner, m_pad);
        }

        [ServerRpc]
        private void TakeControlServerRpc()
        {
            var station = GoldenCouchCatapult.ForScene(gameObject.scene);
            if (m_catapultAim.Value.w != 0 || !CanOperate(station) || !station.Available || !station.Claim(this)) return;
            m_station = station;
            m_lastAim = GoldenCouchCatapult.Clock;
            m_catapultAim.Value = new Vector4(station.InitialHeading, 45, 0, 1);
        }

        [ServerRpc]
        private void UpdateAimServerRpc(Vector2 aim, bool charging)
        {
            if (m_station == null || !m_station.OwnedBy(this) || !float.IsFinite(aim.sqrMagnitude)) return;
            aim = m_station.ClampAim(aim);
            m_lastAim = GoldenCouchCatapult.Clock;
            if (charging && m_chargeStart < 0) m_chargeStart = m_lastAim;
            float charge = m_chargeStart < 0 ? 0 : Mathf.Clamp01((float)(m_lastAim - m_chargeStart) / m_station.ChargeSeconds);
            m_catapultAim.Value = new Vector4(aim.x, aim.y, charge, 1);
        }

        [ServerRpc]
        private void EndAimServerRpc(Vector2 aim, float power)
        {
            if (m_station == null || !m_station.OwnedBy(this)) return;
            if (power >= 0 && float.IsFinite(power) && float.IsFinite(aim.sqrMagnitude) &&
                m_chargeStart >= 0 && CanOperate(m_station))
            {
                double now = GoldenCouchCatapult.Clock;
                power = Mathf.Min(Mathf.Clamp01(power), Mathf.Clamp01((float)(now - m_chargeStart + .1) / m_station.ChargeSeconds));
                aim = m_station.ClampAim(aim);
                m_station.Fire(aim, power);
                if (!IsClientInitialized) m_station.PlayLaunch(aim, now);
                ShowLaunchObserversRpc(aim, now);
            }
            LeaveCatapult();
        }

        [ObserversRpc]
        private void ShowLaunchObserversRpc(Vector2 aim, double time)
        {
            GoldenCouchCatapult.ForScene(gameObject.scene)?.PlayLaunch(aim, time);
        }

        private void LeaveCatapult()
        {
            if (IsServerInitialized) m_catapultAim.Value = default;
            if (m_station != null) m_station.Release(this);
            if (m_seated)
            {
                GetComponent<CouchGuyAnimationDriver>()?.SetVehicleSeated(false, false);
                if (m_input != null) m_input.AimingCouch = false;
            }
            m_station = null;
            m_seated = m_finishing = m_charging = false;
            m_chargeStart = -1;
            m_charge = 0;
        }
    }
}
