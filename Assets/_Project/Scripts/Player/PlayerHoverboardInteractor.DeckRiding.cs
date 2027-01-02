using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Networking;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

namespace CouchGuys.Player
{
    public struct HoverboardRiderPose
    {
        public NetworkObject Board;
        public Vector3 Position;
        public float Yaw;
    }

    public sealed partial class PlayerHoverboardInteractor
    {
        private readonly SyncVar<HoverboardRiderPose> m_deckPose = new(new SyncTypeSettings(.05f));
        private MagneticHoverboardController m_appliedDeck;
        private Matrix4x4 m_previousDeckMatrix;
        private Quaternion m_previousDeckRotation;
        private Vector3 m_smoothedDeckPosition;
        private float m_smoothedDeckYaw, m_nextDeckPose, m_lastDeckPose, m_nextDeckAttach;
        private bool m_deckExitPending;
        private NetworkObject m_predictedDeck;
        private float m_deckPredictionUntil;
        public MagneticHoverboardController RidingBoard => !m_deckExitPending ? ResolveDeck(m_deckPose.Value.Board != null ? m_deckPose.Value.Board : m_predictedDeck) : null;
        // Remote transforms follow the board in LateUpdate. During Update the
        // replicated local pose is already current, even if the board has moved.
        internal Vector3 DeckPosition => IsOwner
            ? RidingBoard.transform.InverseTransformPoint(transform.position)
            : m_deckPose.Value.Position;
        public Vector3 DeckFeet => transform.TransformPoint(m_capsule.center) - transform.up * (m_capsule.height * .5f);
        private static MagneticHoverboardController ResolveDeck(NetworkObject obj) =>
            obj != null && obj.IsSpawned && obj.gameObject.activeInHierarchy &&
            obj.TryGetComponent(out MagneticHoverboardController board) && board.AllowsDeckRiders ? board : null;
        private bool CanRideDeck => !IsMounted && !GameplaySessionController.IsServerGameOver &&
            (!TryGetComponent(out PlayerHealth health) || health.IsAlive && !health.IsKnockedDown) &&
            (!TryGetComponent(out PlayerTruckInteractor truck) || truck.CurrentPatrol == null && truck.CurrentTruck == null) &&
            (!TryGetComponent(out PlayerShoppingTrolleyInteractor trolley) || !trolley.IsPushing && trolley.RidingTrolley == null);
        private static bool FiniteDeck(Vector3 p) => float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z);
        private void InitializeDeckRiding() => m_deckPose.OnChange += OnDeckPoseChanged;
        private void DestroyDeckRiding() => m_deckPose.OnChange -= OnDeckPoseChanged;
        private void OnDeckPoseChanged(HoverboardRiderPose old, HoverboardRiderPose next, bool server)
        {
            m_predictedDeck = null;
            if (next.Board == null) m_deckExitPending = false;
            ApplyDeckState();
        }
        private void UpdateDeckRiding()
        {
            if (IsServerInitialized && m_deckPose.Value.Board != null && (RidingBoard == null || !CanRideDeck)) ClearDeckRideServer();
            if (!IsOwner || !IsClientInitialized) return;
            if (m_predictedDeck != null && m_deckPose.Value.Board == null && Time.unscaledTime >= m_deckPredictionUntil)
            { LeaveDeck(false); return; }
            var board = RidingBoard;
            if (!CanRideDeck || !m_capsule.enabled || m_controller.ExternalControlPaused)
            {
                if (board != null) LeaveDeck(false);
                return;
            }
            if (board != null)
            {
                // Test in the new platform frame before the locomotion Move consumes its delta.
                Vector3 predictedFeet = board.transform.localToWorldMatrix.MultiplyPoint3x4(m_previousDeckMatrix.inverse.MultiplyPoint3x4(DeckFeet));
                if (m_input.JumpPressedThisFrame || !board.ContainsDeckFeet(predictedFeet)) LeaveDeck(true);
                return;
            }
            // A rejected prediction leaves the server pose empty, so FishNet sends
            // no change callback. Retry after cooldown once there is no confirmed ride.
            if (Time.unscaledTime < m_nextDeckAttach || m_deckPose.Value.Board != null) return;
            m_deckExitPending = false;
            if (!m_capsule.isGrounded) return;
            foreach (var candidate in MagneticHoverboardController.ActiveBoards)
            {
                if (candidate == null || !candidate.IsSpawned || !candidate.ContainsDeckFeet(DeckFeet)) continue;
                BeginDeckRide(candidate);
                break;
            }
        }
        private void BeginDeckRide(MagneticHoverboardController board)
        {
            var pose = new HoverboardRiderPose { Board = board.NetworkObject,
                Position = board.transform.InverseTransformPoint(transform.position),
                Yaw = Mathf.DeltaAngle(board.transform.eulerAngles.y, transform.eulerAngles.y) };
            // Carry the owner from the landing frame, without waiting for a round
            // trip while the server-authoritative board continues moving.
            m_predictedDeck = board.NetworkObject;
            m_deckPredictionUntil = Time.unscaledTime + .75f;
            m_nextDeckAttach = Time.unscaledTime + .2f;
            ApplyDeckState();
            RequestDeckRideServerRpc(pose);
        }
        [ServerRpc]
        private void RequestDeckRideServerRpc(HoverboardRiderPose pose)
        {
            if (pose.Board == null) { ClearDeckRideServer(); return; }
            var board = ResolveDeck(pose.Board);
            float contactAllowance = board != null ? .35f + Mathf.Min(2.5f, board.Speed * .2f) : 0f;
            if (board == null || !CanRideDeck || board.gameObject.scene != gameObject.scene ||
                !FiniteDeck(pose.Position) || !float.IsFinite(pose.Yaw) || !board.ContainsDeckFeet(DeckFeet, contactAllowance) ||
                Vector3.Distance(board.transform.TransformPoint(pose.Position), transform.position) > board.Settings.MountRange + contactAllowance) return;
            Vector3 proposedFeet = board.transform.TransformPoint(pose.Position) + (DeckFeet - transform.position);
            if (!board.ContainsDeckFeet(proposedFeet, .1f)) return;
            m_deckExitPending = false;
            m_deckPose.Value = pose;
            m_lastDeckPose = Time.unscaledTime;
            ApplyDeckState();
        }
        [ServerRpc]
        private void DeckPoseServerRpc(Vector3 local, float yaw, Channel channel = Channel.Unreliable)
        {
            var board = RidingBoard;
            if (board == null || !CanRideDeck || !FiniteDeck(local) || !float.IsFinite(yaw)) return;
            float elapsed = Mathf.Clamp(Time.unscaledTime - m_lastDeckPose, .02f, .5f);
            float limit = board.Settings.MaximumDeckRiderSpeed * elapsed + .15f;
            if ((local - m_deckPose.Value.Position).sqrMagnitude > limit * limit) return;
            Vector3 feet = board.transform.TransformPoint(local) + (DeckFeet - transform.position);
            if (!board.ContainsDeckFeet(feet, .1f)) { ClearDeckRideServer(); return; }
            m_deckPose.Value = new HoverboardRiderPose { Board = board.NetworkObject, Position = local, Yaw = Mathf.DeltaAngle(0, yaw) };
            m_lastDeckPose = Time.unscaledTime;
        }
        private void ClearDeckRideServer()
        {
            if (!IsServerInitialized) return;
            ResolveDeck(m_deckPose.Value.Board)?.ProtectExitingRiderServer(NetworkObject);
            m_deckPose.Value = default;
            m_predictedDeck = null;
            m_deckExitPending = false;
            ApplyDeckState();
        }
        private void LeaveDeck(bool inheritVelocity)
        {
            var board = RidingBoard;
            if (inheritVelocity && board != null) m_controller.ApplyExternalImpulse(Vector3.ProjectOnPlane(board.DeckVelocity, Vector3.up));
            m_predictedDeck = null;
            m_deckExitPending = true;
            m_nextDeckAttach = Time.unscaledTime + .25f;
            RequestDeckRideServerRpc(default);
            ApplyDeckState();
        }
        private void ApplyDeckState()
        {
            var board = RidingBoard;
            if (ReferenceEquals(m_appliedDeck, board)) return;
            if (board != null)
            {
                m_previousDeckMatrix = board.transform.localToWorldMatrix;
                m_previousDeckRotation = board.transform.rotation;
                m_smoothedDeckPosition = m_deckPose.Value.Position;
                m_smoothedDeckYaw = m_deckPose.Value.Yaw;
            }
            m_appliedDeck = board;
            if (m_networkTransform == null || IsMounted) return;
            m_networkTransform.SetSynchronizePosition(board == null);
            m_networkTransform.SetSynchronizeRotation(board == null);
            if (board == null && (IsOwner || IsServerInitialized)) m_networkTransform.Teleport();
        }
        private void RestoreDeckState()
        {
            m_appliedDeck = null;
            m_predictedDeck = null;
            m_deckExitPending = false;
            if (m_networkTransform == null || IsMounted) return;
            m_networkTransform.SetSynchronizePosition(true);
            m_networkTransform.SetSynchronizeRotation(true);
        }
        public Vector3 ConsumeDeckDisplacement(bool takingOff = false)
        {
            var board = RidingBoard;
            if (!IsOwner || board == null) return Vector3.zero;
            if (takingOff) { LeaveDeck(true); return Vector3.zero; }
            Matrix4x4 current = board.transform.localToWorldMatrix;
            Vector3 position = current.MultiplyPoint3x4(m_previousDeckMatrix.inverse.MultiplyPoint3x4(transform.position));
            // Keep the capsule upright while inheriting the board's heading.
            float yaw = Mathf.DeltaAngle(m_previousDeckRotation.eulerAngles.y, board.transform.eulerAngles.y);
            transform.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * transform.rotation;
            m_previousDeckMatrix = current;
            m_previousDeckRotation = board.transform.rotation;
            return position - transform.position;
        }
        private void LateUpdateDeckRiding()
        {
            var board = RidingBoard;
            if (board == null) { if (!ReferenceEquals(m_appliedDeck, null)) ApplyDeckState(); return; }
            if (IsOwner)
            {
                if (!m_controller.isActiveAndEnabled && m_capsule.enabled) m_capsule.Move(ConsumeDeckDisplacement());
                if (Time.unscaledTime < m_nextDeckPose) return;
                m_nextDeckPose = Time.unscaledTime + board.Settings.DeckPoseInterval;
                DeckPoseServerRpc(board.transform.InverseTransformPoint(transform.position),
                    Mathf.DeltaAngle(board.transform.eulerAngles.y, transform.eulerAngles.y));
            }
            else
            {
                float t = IsServerInitialized ? 1f : 1f - Mathf.Exp(-board.Settings.DeckPoseSmoothing * Time.deltaTime);
                m_smoothedDeckPosition = Vector3.Lerp(m_smoothedDeckPosition, m_deckPose.Value.Position, t);
                m_smoothedDeckYaw = Mathf.LerpAngle(m_smoothedDeckYaw, m_deckPose.Value.Yaw, t);
                transform.SetPositionAndRotation(board.transform.TransformPoint(m_smoothedDeckPosition),
                    Quaternion.Euler(0, board.transform.eulerAngles.y + m_smoothedDeckYaw, 0));
            }
        }
    }
}
