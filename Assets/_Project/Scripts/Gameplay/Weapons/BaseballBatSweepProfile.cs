using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    /// <summary>Authored bat grip/direction samples; server physics follows the Blender strike without an Animator dependency.</summary>
    public sealed class BaseballBatSweepProfile : ScriptableObject
    {
        [SerializeField, Min(1)] private float m_sampleRate = 60;
        [SerializeField] private Vector3[] m_grips = System.Array.Empty<Vector3>();
        [SerializeField] private Vector3[] m_directions = System.Array.Empty<Vector3>();
        public bool TrySample(float time,out Vector3 grip,out Vector3 direction)
        {
            grip=default;direction=Vector3.forward;
            int count=Mathf.Min(m_grips.Length,m_directions.Length);
            if(count==0)return false;
            float frame=Mathf.Clamp(time*m_sampleRate,0,count-1);
            int a=Mathf.FloorToInt(frame),b=Mathf.Min(a+1,count-1);
            grip=Vector3.Lerp(m_grips[a],m_grips[b],frame-a);
            direction=Vector3.Slerp(m_directions[a],m_directions[b],frame-a).normalized;
            return true;
        }
    }
}
