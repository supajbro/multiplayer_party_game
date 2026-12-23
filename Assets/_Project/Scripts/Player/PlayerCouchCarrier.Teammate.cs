using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CouchGuys.Player
{
    public sealed partial class PlayerCouchCarrier
    {
        [Header("Teammate grab")]
        [SerializeField] private bool m_allowTeammateGrabs = true;
        [SerializeField, Min(.5f)] private float m_teammateRange = 2f;
        [SerializeField, Min(.5f)] private float m_holdDistance = 1.85f;
        [SerializeField, Min(0)] private float m_holdLift = .65f;
        [SerializeField, Range(1f, 5f)] private float m_holdFrequencyHz = 2.1f;
        [SerializeField, Range(.3f, 1f)] private float m_holdDampingRatio = .62f;
        [SerializeField, Min(1f)] private float m_holdMaxSpeed = 16f;
        [SerializeField, Range(0, 1)] private float m_grabberSpeed = .8f;
        [SerializeField, Min(.1f)] private float m_escapeSeconds = .8f;
        [SerializeField, Min(0)] private float m_grabImmunity = 4f;
        [SerializeField, Min(.1f)] private float m_throwSeconds = 1.2f;
        [SerializeField, Min(0)] private float m_tossSpeed = 7f;
        [SerializeField, Min(0)] private float m_throwSpeed = 18f;
        [SerializeField, Min(0)] private float m_escapePush = 5f;

        private readonly SyncVar<bool> m_declinesGrabs = new();
        private bool m_preferenceSent;

        private void SendGrabPreference()
        {
            bool decline = !UI.GameSettings.Enabled(UI.SettingKey.AllowTeammateGrabs);
            if (m_preferenceSent == decline) return;
            m_preferenceSent = decline;
            SetGrabPreferenceServerRpc(decline);
        }

        [ServerRpc]
        private void SetGrabPreferenceServerRpc(bool decline)
        {
            m_declinesGrabs.Value = decline;
            if (decline && HeldByTeammate)
                m_holder.Value.GetComponent<PlayerCouchCarrier>().ReleaseTeammateServer();
        }

        private readonly SyncVar<NetworkObject> m_passenger = new();
        private readonly SyncVar<NetworkObject> m_holder = new();
        private readonly SyncVar<Vector3> m_holdAim = new();
        private readonly SyncVar<bool> m_struggling = new();
        private readonly SyncVar<bool> m_poweringThrow = new();
        private float m_immuneUntil, m_nextGrabAim, m_nextStruggle;
        private float m_escapeStarted = -1, m_lastStruggle, m_throwStarted = -1;
        private float m_localEscape, m_localCharge, m_visualCharge;
        private bool m_throwHeld, m_usingPad;
        private Vector3 m_previousAim, m_lastServerAim;
        private float m_lastAimSample;
        private Vector3 m_heldVelocity;

        internal float TeammateRange => m_teammateRange;
        internal bool HeldByTeammate => m_holder.Value != null;
        internal bool HoldingTeammate => m_passenger.Value != null;
        internal bool InTeammateGrab => HeldByTeammate || HoldingTeammate;
        internal bool HandsBusy => IsCarrying || InTeammateGrab;
        internal Transform GrabTarget => HoldingTeammate ? m_passenger.Value.transform : null;
        internal bool Struggling => m_struggling.Value;
        internal float AuraPower => m_visualCharge;
        internal bool TargetStruggling => HoldingTeammate && m_passenger.Value.GetComponent<PlayerCouchCarrier>().Struggling;

        private bool EligibleForGrab =>
            m_allowTeammateGrabs && IsSpawned && !IsCarrying && m_catapultAim.Value.w == 0 &&
            TryGetComponent(out PlayerHealth hp) && hp.IsAlive && !hp.IsKnockedDown && !hp.IsReturningToRing &&
            (hp.IsAiTeammate || Owner.IsValid) &&
            !(TryGetComponent(out PlayerTruckInteractor truck) && (truck.CurrentPatrol != null || truck.CurrentTruck != null || truck.CurrentFlameCouch != null)) &&
            !(TryGetComponent(out PlayerHoverboardInteractor board) && board.IsMounted) &&
            !(TryGetComponent(out PlayerShoppingTrolleyInteractor cart) && (cart.IsPushing || cart.RidingTrolley != null)) &&
            !TryGetComponent<WheelieController>(out _);

        private PlayerCouchCarrier AimedTeammate()
        {
            if (!EligibleForGrab || InTeammateGrab) return null;
            var camera = Camera.main;
            Vector3 aim = camera != null ? camera.transform.forward : transform.forward;
            aim = Vector3.ProjectOnPlane(aim, Vector3.up).normalized;
            float best = .85f;
            PlayerCouchCarrier result = null;
            foreach (var hp in PlayerHealth.Instances)
            {
                if (hp == null || hp.gameObject == gameObject ||
                    (hp.transform.position - transform.position).sqrMagnitude > m_teammateRange * m_teammateRange ||
                    !hp.TryGetComponent(out PlayerCouchCarrier other) || !other.EligibleForGrab || other.m_declinesGrabs.Value || other.InTeammateGrab) continue;
                Vector3 delta = Vector3.ProjectOnPlane(other.SledGrabOrigin - SledGrabOrigin, Vector3.up);
                float score = Vector3.Dot(aim, delta.normalized);
                if (score <= best || !ClearReach(other)) continue;
                best = score;
                result = other;
            }
            return result;
        }

        private bool ClearReach(PlayerCouchCarrier other) =>
            gameObject.scene == other.gameObject.scene &&
            (!Physics.Linecast(SledGrabOrigin, other.SledGrabOrigin, out var hit, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(other.transform));

        [ServerRpc]
        private void GrabTeammateServerRpc(NetworkObject target)
        {
            if (target != null && target.TryGetComponent(out PlayerCouchCarrier other))
                TryGrabTeammateServer(other);
        }

        internal bool TryGrabTeammateServer(PlayerCouchCarrier other)
        {
            if (!IsServerInitialized || other == null || other == this || InTeammateGrab || other.InTeammateGrab ||
                other.m_declinesGrabs.Value || Time.time < other.m_immuneUntil || !EligibleForGrab || !other.EligibleForGrab ||
                Vector3.Distance(transform.position, other.transform.position) > m_teammateRange + (Owner.IsValid ? m_serverRangeTolerance : 0f) ||
                !IsFacingTarget(transform.position, transform.forward, other.transform.position, .5f) ||
                !ClearReach(other)) return false;
            m_lastServerAim = m_holdAim.Value = transform.forward;
            m_lastAimSample = Time.time;
            m_passenger.Value = other.NetworkObject;
            other.m_holder.Value = NetworkObject;
            if (other.GetComponent<PlayerHealth>().IsAiTeammate)
                other.GetComponent<DebugCouchBotController>().ApplyEnemyGrappleThrowServer(Vector3.zero, 2f);
            return true;
        }

        private void UpdateTeammateGrab()
        {
            if (!IsSpawned) return;
            if (IsServerInitialized && HoldingTeammate)
            {
                var other = m_passenger.Value.GetComponent<PlayerCouchCarrier>();
                if (!EligibleForGrab || !other.EligibleForGrab || other.m_holder.Value != NetworkObject ||
                    Vector3.Distance(transform.position, other.transform.position) > m_holdDistance + 3f)
                    ReleaseTeammateServer();
                else if (other.Struggling)
                {
                    if (Time.time - other.m_lastStruggle > .45f) other.CancelEscape();
                    else if (Time.time - other.m_escapeStarted >= other.m_escapeSeconds)
                        ReleaseTeammateServer(true);
                }
            }
            m_visualCharge = m_poweringThrow.Value ? Mathf.Clamp01(m_visualCharge + Time.deltaTime / m_throwSeconds) : 0;
            if (!IsOwner) return;
            var pad = Gamepad.current;
            if (pad?.buttonNorth.isPressed == true || m_input.CouchPad || pad?.buttonSouth.isPressed == true) m_usingPad = true;
            else if (Keyboard.current?.anyKey.isPressed == true || Mouse.current?.leftButton.isPressed == true) m_usingPad = false;
            if (!InTeammateGrab && m_localEscape == 0 && !m_throwHeld && m_previousAim == Vector3.zero) return;
            bool active = m_input.CouchInputAvailable;
            if (HeldByTeammate && active && m_input.BreakFreeHeld)
            {
                if (m_localEscape == 0 || Time.time >= m_nextStruggle)
                {
                    StruggleServerRpc(m_holder.Value, true);
                    m_nextStruggle = Time.time + .1f;
                }
                m_localEscape += Time.deltaTime;
            }
            else
            {
                if (HeldByTeammate && m_localEscape > 0) StruggleServerRpc(m_holder.Value, false);
                m_localEscape = 0;
            }
            if (!HoldingTeammate || !active)
            {
                if (HoldingTeammate && m_throwHeld) ChargeTeammateServerRpc(m_passenger.Value, false);
                m_throwHeld = false;
                m_previousAim = Vector3.zero;
                m_localCharge = 0;
                return;
            }
            if (m_input.GrabInteract)
            {
                m_input.ConsumeCouchInteract();
                m_throwHeld = false;
                m_localCharge = 0;
                DropTeammateServerRpc(m_passenger.Value);
                return;
            }
            var camera = Camera.main;
            Vector3 aim = camera != null ? camera.transform.forward : transform.forward;
            if (Time.time >= m_nextGrabAim && (aim - m_previousAim).sqrMagnitude > .0004f)
            {
                AimTeammateServerRpc(m_passenger.Value, aim);
                m_previousAim = aim;
                m_nextGrabAim = Time.time + .05f;
            }
            if (m_input.CouchFireDown)
            {
                m_throwHeld = true;
                ChargeTeammateServerRpc(m_passenger.Value, true);
            }
            if (!m_throwHeld) return;
            m_localCharge += Time.deltaTime;
            if (!m_input.CouchFireHeld)
            {
                ThrowTeammateServerRpc(m_passenger.Value, aim);
                m_throwHeld = false;
                m_localCharge = 0;
            }
        }

        internal void MoveHeldTeammate()
        {
            if (!HeldByTeammate || !m_carrierCollider.enabled) return;
            var holder = m_holder.Value.GetComponent<PlayerCouchCarrier>();
            Vector3 aim = holder.m_holdAim.Value;
            Vector3 flat = Vector3.ProjectOnPlane(aim, Vector3.up);
            if (flat.sqrMagnitude < .01f) flat = holder.transform.forward;
            Vector3 desired = holder.transform.position + flat.normalized * holder.m_holdDistance +
                Vector3.up * Mathf.Max(.15f, holder.m_holdLift + aim.y * holder.m_holdDistance);
            // Integrate locally on the passenger's movement authority, including server-owned bots.
            float dt = Mathf.Min(Time.deltaTime, .1f);
            if (dt <= 0f) return;
            float omega = 2f * Mathf.PI * holder.m_holdFrequencyHz;
            float damping = 2f * holder.m_holdDampingRatio * omega;
            int steps = Mathf.CeilToInt(dt * 120f);
            float step = dt / steps;
            Vector3 offset = desired - transform.position;
            Vector3 displacement = Vector3.zero;
            for (int i = 0; i < steps; i++)
            {
                Vector3 acceleration = (offset - displacement) * (omega * omega)
                    - damping * m_heldVelocity + Physics.gravity;
                m_heldVelocity = Vector3.ClampMagnitude(m_heldVelocity + acceleration * step, holder.m_holdMaxSpeed);
                displacement += m_heldVelocity * step;
            }

            // Remove momentum into obstacles while preserving motion along the surface.
            Vector3 start = transform.position;
            if (m_carrierCollider.Move(displacement) != CollisionFlags.None)
            {
                Vector3 blocked = displacement - (transform.position - start);
                if (Vector3.Dot(m_heldVelocity, blocked) > 0f)
                    m_heldVelocity = Vector3.ProjectOnPlane(m_heldVelocity, blocked);
            }
        }

        private static bool ValidAim(Vector3 direction) => Mathf.Abs(direction.sqrMagnitude - 1f) < .01f;

        [ServerRpc]
        private void AimTeammateServerRpc(NetworkObject passenger, Vector3 aim)
        {
            if (!HoldingTeammate || passenger != m_passenger.Value || !ValidAim(aim)) return;
            m_lastServerAim = m_holdAim.Value;
            m_holdAim.Value = aim;
            m_lastAimSample = Time.time;
        }

        [ServerRpc]
        private void StruggleServerRpc(NetworkObject holder, bool held)
        {
            if (!HeldByTeammate || holder != m_holder.Value) return;
            if (!held)
            {
                if (Struggling && Time.time - m_escapeStarted >= m_escapeSeconds)
                    holder.GetComponent<PlayerCouchCarrier>().ReleaseTeammateServer(true);
                else CancelEscape();
                return;
            }
            if (!Struggling || Time.time - m_lastStruggle > .45f) m_escapeStarted = Time.time;
            m_lastStruggle = Time.time;
            m_struggling.Value = true;
        }

        private void CancelEscape()
        {
            m_struggling.Value = false;
            m_escapeStarted = -1;
        }

        [ServerRpc]
        private void DropTeammateServerRpc(NetworkObject passenger)
        {
            if (HoldingTeammate && passenger == m_passenger.Value) ReleaseTeammateServer();
        }

        [ServerRpc]
        private void ChargeTeammateServerRpc(NetworkObject passenger, bool held)
        {
            if (!HoldingTeammate || passenger != m_passenger.Value) return;
            m_poweringThrow.Value = held;
            m_throwStarted = held ? Time.time : -1;
        }

        [ServerRpc]
        private void ThrowTeammateServerRpc(NetworkObject passenger, Vector3 aim)
        {
            if (!HoldingTeammate || passenger != m_passenger.Value || !m_poweringThrow.Value || !ValidAim(aim)) return;
            var other = passenger.GetComponent<PlayerCouchCarrier>();
            if (!EligibleForGrab || !other.EligibleForGrab)
            {
                ReleaseTeammateServer();
                return;
            }
            if (other.Struggling && Time.time - other.m_escapeStarted >= other.m_escapeSeconds)
            {
                ReleaseTeammateServer(true);
                return;
            }
            float power = Mathf.Clamp01((Time.time - m_throwStarted) / m_throwSeconds);
            Vector3 recent = Time.time - m_lastAimSample < .12f ? m_lastServerAim : m_holdAim.Value;
            Vector3 flick = Vector3.ClampMagnitude(aim - recent, .5f);
            Vector3 direction = (aim + flick * .4f + Vector3.up * .45f).normalized;
            ReleaseTeammateServer();
            Vector3 launch = direction * Mathf.Lerp(m_tossSpeed, m_throwSpeed, power);
            var health = other.GetComponent<PlayerHealth>();
            if (health.IsAiTeammate)
                other.GetComponent<DebugCouchBotController>().ApplyTeammateThrowServer(launch);
            else health.ApplyEnemyGrappleThrowServer(launch, 1.5f, 2f);
        }

        [ObserversRpc]
        private void BreakFreeBurstObserversRpc() => GetComponent<MagneticCarryAura>()?.BreakFreeBurst();

        private void ReleaseTeammateServer(bool escaped = false)
        {
            if (!HoldingTeammate) return;
            var other = m_passenger.Value.GetComponent<PlayerCouchCarrier>();
            if (escaped) BreakFreeBurstObserversRpc();
            m_passenger.Value = null;
            m_poweringThrow.Value = false;
            m_throwStarted = -1;
            other.m_holder.Value = null;
            other.CancelEscape();
            other.m_immuneUntil = Time.time + other.m_grabImmunity;
            if (escaped)
                GetComponent<PlayerHealth>().ApplyEnemyGrappleThrowServer(
                    -transform.forward * m_escapePush + Vector3.up * 2f, .4f, 10f);
        }

        internal string TeammatePrompt(out float progress, out float duration)
        {
            progress = duration = 0;
            if (HeldByTeammate)
            {
                progress = m_localEscape;
                duration = m_escapeSeconds;
                return m_usingPad ? "Hold A to break free" : "Hold Space to break free";
            }
            if (!HoldingTeammate) return null;
            progress = m_localCharge;
            duration = m_throwSeconds;
            return m_usingPad ? "Hold RT to throw" : "Hold LMB to throw";
        }
    }
}
