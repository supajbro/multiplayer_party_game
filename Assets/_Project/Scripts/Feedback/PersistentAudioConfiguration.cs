using UnityEngine;

namespace CouchGuys.Feedback
{
    [CreateAssetMenu(menuName = "Couch Guys/Persistent Audio Configuration")]
    public sealed class PersistentAudioConfiguration : ScriptableObject
    {
        [SerializeField] private PersistentAudioListener m_listenerPrefab;
        public PersistentAudioListener ListenerPrefab => m_listenerPrefab;
    }
}
