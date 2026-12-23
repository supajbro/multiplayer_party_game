using UnityEngine;

namespace CouchGuys.Feedback
{
    /// <summary>One client-local listener, independent of scene and network player lifetimes.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1000)] // Follow after ThirdPersonCameraController's LateUpdate (200).
    public sealed class PersistentAudioListener : MonoBehaviour
    {
        private static PersistentAudioListener s_instance;
        internal static Transform Viewpoint => s_instance != null ? s_instance.m_target : null;
        private static bool s_quitting;

        [SerializeField] private AudioListener m_listener;
        [SerializeField, Tooltip("Listening position when no local player owns the viewpoint.")]
        private Vector3 m_idlePosition;
        [SerializeField] private Vector3 m_idleEulerAngles;

        private Object m_owner;
        private Transform m_target;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_instance = null;
            s_quitting = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap() => EnsureInstance();

        private static PersistentAudioListener EnsureInstance()
        {
            if (s_quitting) return null;
            if (s_instance != null) return s_instance;

            // Reuse an existing instance when entering Play mode without scene/domain reload.
            var existing = FindFirstObjectByType<PersistentAudioListener>();
            if (existing != null)
            {
                s_instance = existing;
                existing.ResetViewpoint();
                DontDestroyOnLoad(existing.gameObject);
                return existing;
            }

            var configuration = Resources.Load<PersistentAudioConfiguration>("PersistentAudio");
            if (configuration == null || configuration.ListenerPrefab == null)
            {
                Debug.LogError("PersistentAudio configuration must reference the saved listener prefab.");
                return null;
            }

            return Instantiate(configuration.ListenerPrefab);
        }

        /// <summary>Called only by the locally owned player. The listener itself is never networked.</summary>
        public static void Claim(Object owner, Transform target)
        {
            if (owner == null || target == null) return;
            var instance = EnsureInstance();
            if (instance == null) return;
            instance.m_owner = owner;
            instance.m_target = target;
            instance.FollowTarget();
        }

        /// <summary>A stale player's cleanup cannot release a newer player's viewpoint.</summary>
        public static void Release(Object owner)
        {
            if (s_instance != null && ReferenceEquals(s_instance.m_owner, owner))
                s_instance.ResetViewpoint();
        }

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                // Destroy is deferred; disable immediately to avoid a second active listener.
                m_listener.enabled = false;
                Destroy(gameObject);
                return;
            }

            s_instance = this;
            DontDestroyOnLoad(gameObject);
            ResetViewpoint();
        }

        private void LateUpdate()
        {
            if (m_owner == null || m_target == null)
            {
                ResetViewpoint();
                return;
            }
            FollowTarget();
        }

        // Unity invokes listener filters on the mixer thread; the capture sink only copies
        // into a bounded queue and never changes the buffer heard by the player.
        private void OnAudioFilterRead(float[] data, int channels) =>
            CouchGuys.Networking.RuntimeVideoRecorder.CaptureAudio(data, channels);

        private void FollowTarget() =>
            transform.SetPositionAndRotation(m_target.position, m_target.rotation);

        private void ResetViewpoint()
        {
            m_owner = null;
            m_target = null;
            transform.SetPositionAndRotation(m_idlePosition, Quaternion.Euler(m_idleEulerAngles));
        }

        private void OnApplicationQuit() => s_quitting = true;

        private void OnDestroy()
        {
            if (s_instance == this) s_instance = null;
        }
    }
}
