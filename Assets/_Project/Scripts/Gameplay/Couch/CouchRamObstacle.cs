using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Gameplay.Couch
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class CouchRamObstacle : NetworkBehaviour
    {
        [SerializeField] private Collider m_blocker;
        [SerializeField] private Transform[] m_boards;
        [SerializeField, Min(.1f)] private float m_scatterSeconds = .65f;
        private readonly SyncVar<Vector3> m_breakDirection = new();
        private float m_elapsed;
        private Vector3[] m_rest;
        private Quaternion[] m_rotation;

        private void Awake()
        {
            m_rest = new Vector3[m_boards.Length];
            m_rotation = new Quaternion[m_boards.Length];
            for (int i = 0; i < m_boards.Length; i++)
            {
                m_rest[i] = m_boards[i].localPosition;
                m_rotation[i] = m_boards[i].localRotation;
            }
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (m_breakDirection.Value != Vector3.zero) m_elapsed = m_scatterSeconds;
        }

        [Server]
        internal void BreakServer(Vector3 direction)
        {
            if (m_breakDirection.Value != Vector3.zero) return;
            m_blocker.enabled = false;
            m_breakDirection.Value = transform.InverseTransformDirection(direction);
        }

        private void Update()
        {
            if (m_breakDirection.Value == Vector3.zero) return;
            m_blocker.enabled = false;
            m_elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(m_elapsed / m_scatterSeconds);
            for (int i = 0; i < m_boards.Length; i++)
            {
                Transform board = m_boards[i];
                if (t >= 1f) { board.gameObject.SetActive(false); continue; }
                float side = i % 2 == 0 ? 1f : -1f;
                board.localPosition = m_rest[i] + t * (m_breakDirection.Value * (2f + i % 3) +
                    Vector3.right * side + Vector3.up * (4f - 6f * t));
                board.localRotation = Quaternion.Euler(230f * side * t, 0f, (i + 1) * 30f * t) * m_rotation[i];
            }
            if (t >= 1f) enabled = false;
        }
    }
}
