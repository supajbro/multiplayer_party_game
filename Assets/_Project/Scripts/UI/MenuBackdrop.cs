using UnityEngine;

namespace CouchGuys.UI
{
    /// <summary>Animates the saved backdrop surface without rebuilding assets or allocating each frame.</summary>
    public sealed class MenuBackdrop : MonoBehaviour
    {
        [SerializeField] private Renderer m_surface;
        [SerializeField] private DepotMenuController m_menu;
        [SerializeField] private bool m_animate = true;
        [SerializeField, Min(0)] private float m_animationSpeed = 1;
        private static readonly int AnimationTime = Shader.PropertyToID("_AnimationTime");
        private MaterialPropertyBlock m_properties;
        private float m_time;

        public Renderer Surface => m_surface;
        public DepotMenuController Menu { get => m_menu; set => m_menu = value; }
        public bool MotionEnabled => m_animate && (m_menu == null || !m_menu.ReducedMotion);

        private void OnEnable() => ApplyTime(0);
        private void Update()
        {
            if (MotionEnabled) m_time += Time.unscaledDeltaTime * m_animationSpeed;
            ApplyTime(MotionEnabled ? m_time : 0);
        }

        public void ApplyTime(float seconds)
        {
            if (m_surface == null) return;
            m_properties ??= new MaterialPropertyBlock();
            m_surface.GetPropertyBlock(m_properties);
            m_properties.SetFloat(AnimationTime, seconds);
            m_surface.SetPropertyBlock(m_properties);
        }
    }
}
