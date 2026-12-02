using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Player;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Component.Transforming;
using UnityEngine;

namespace CouchGuys.Gameplay.Couch
{
    public struct HoverboardCarryPose
    {
        public NetworkObject Board;
        public Vector3 Position;
        public Quaternion Rotation;
    }
    public sealed partial class CouchCarryController
    {
        private readonly SyncVar<HoverboardCarryPose> m_deckCarryPose = new(new SyncTypeSettings(.05f));
        private MagneticHoverboardController m_carryDeck, m_collisionDeck;
        private Matrix4x4 m_carryDeckMatrix;
        private Quaternion m_carryDeckRotation;
        private Vector3 m_renderDeckCarryPosition;
        private Quaternion m_renderDeckCarryRotation;
        public MagneticHoverboardController CarryingPlayersBoard => m_deckCarryPose.Value.Board != null && m_deckCarryPose.Value.Board.IsSpawned
            ? m_deckCarryPose.Value.Board.GetComponent<MagneticHoverboardController>() : null;
        private void UpdateHoverboardTransportServer()
        {
            if (!IsServerInitialized || m_rigidbody == null) return;
            MagneticHoverboardController board = null;
            if (!IsLoaded && !IsSled && ActiveCarrierCount > 0)
                foreach (var occupant in m_serverOccupants)
                {
                    if (occupant == null) continue;
                    if (occupant is not PlayerCouchCarrier player || !player.TryGetComponent(out PlayerHoverboardInteractor rider) ||
                        rider.RidingBoard == null || board != null && board != rider.RidingBoard) { board = null; break; }
                    board = rider.RidingBoard;
                }
            if (board != null)
            {
                Matrix4x4 matrix = board.transform.localToWorldMatrix;
                Quaternion rotation = board.transform.rotation;
                if (m_carryDeck == board)
                {
                    m_rigidbody.position = matrix.MultiplyPoint3x4(m_carryDeckMatrix.inverse.MultiplyPoint3x4(m_rigidbody.position));
                    Quaternion turn = rotation * Quaternion.Inverse(m_carryDeckRotation);
                    m_rigidbody.rotation = turn * m_rigidbody.rotation;
                    if (!m_rigidbody.isKinematic)
                    {
                        m_rigidbody.linearVelocity = turn * m_rigidbody.linearVelocity;
                        m_rigidbody.angularVelocity = turn * m_rigidbody.angularVelocity;
                    }
                    transform.SetPositionAndRotation(m_rigidbody.position, m_rigidbody.rotation);
                }
                m_carryDeck = board;
                m_carryDeckMatrix = matrix;
                m_carryDeckRotation = rotation;
                m_deckCarryPose.Value = new HoverboardCarryPose { Board = board.NetworkObject,
                    Position = board.transform.InverseTransformPoint(m_rigidbody.position),
                    Rotation = Quaternion.Inverse(rotation) * m_rigidbody.rotation };
            }
            else
            {
                if (m_carryDeck != null && !m_rigidbody.isKinematic) m_rigidbody.linearVelocity += m_carryDeck.DeckVelocity;
                m_carryDeck = null;
                if (!ReferenceEquals(m_deckCarryPose.Value.Board, null)) m_deckCarryPose.Value = default;
            }
            ApplyDeckCarryCollisions(board);
        }
        private void ApplyDeckCarryCollisions(MagneticHoverboardController board)
        {
            if (ReferenceEquals(m_collisionDeck, board)) return;
            if (m_collisionDeck != null)
                foreach (var hull in m_collisionDeck.GetComponentsInChildren<Collider>(true))
                    foreach (var own in m_colliders) if (hull != null && own != null) Physics.IgnoreCollision(hull, own, false);
            m_collisionDeck = board;
            if (board != null)
            {
                foreach (var hull in board.GetComponentsInChildren<Collider>(true))
                    foreach (var own in m_colliders) if (hull != null && own != null) Physics.IgnoreCollision(hull, own, true);
                m_renderDeckCarryPosition = m_deckCarryPose.Value.Position;
                m_renderDeckCarryRotation = m_deckCarryPose.Value.Rotation;
            }
            var network = GetComponent<NetworkTransform>();
            if (network == null) return;
            // The couch stays held and physically simulated. Only its network pose
            // uses the same moving frame as its carriers, never a cargo socket.
            network.SetSynchronizePosition(board == null);
            network.SetSynchronizeRotation(board == null);
            if (board == null && IsServerInitialized) network.Teleport();
        }
        private bool RenderHoverboardTransport()
        {
            if (IsServerInitialized) { UpdateHoverboardTransportServer(); return false; }
            var board = CarryingPlayersBoard;
            if (board != null && !board.AllowsDeckRiders) board = null;
            ApplyDeckCarryCollisions(board);
            if (board == null) return false;
            var pose = m_deckCarryPose.Value;
            float t = 1f - Mathf.Exp(-board.Settings.DeckPoseSmoothing * Time.deltaTime);
            m_renderDeckCarryPosition = Vector3.Lerp(m_renderDeckCarryPosition, pose.Position, t);
            m_renderDeckCarryRotation = Quaternion.Slerp(m_renderDeckCarryRotation, pose.Rotation, t);
            transform.SetPositionAndRotation(board.transform.TransformPoint(m_renderDeckCarryPosition), board.transform.rotation * m_renderDeckCarryRotation);
            if (m_rigidbody != null) { m_rigidbody.position = transform.position; m_rigidbody.rotation = transform.rotation; }
            return true;
        }
    }
}
