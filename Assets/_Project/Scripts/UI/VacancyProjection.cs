using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CouchGuys.UI
{
    /// <summary>Lives on the saved vacancy image. Occupying the bay automatically stops its projection.</summary>
    [RequireComponent(typeof(RawImage))]
    public sealed class VacancyProjection : BaseMeshEffect, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        [SerializeField] private Button m_invite;
        [SerializeField] private CanvasRenderer m_beam;
        [SerializeField, Range(0, 3)] private int m_bay;
        [SerializeField, Range(0, 16)] private float m_lift = 8f;
        [SerializeField, Min(.5f)] private float m_period = 3.4f;
        [SerializeField, Range(0, .6f)] private float m_pulse = .26f;

        private RectTransform m_rect;
        private Vector2 m_rest;
        private bool m_moving;
        private bool m_hover, m_highlight;

        // Both surfaces share the saved button, including click audio and controller focus.
        private bool CanInvite => m_invite != null && m_invite.isActiveAndEnabled && m_invite.IsInteractable();

        public void OnPointerEnter(PointerEventData e)
        {
            m_hover = true;
            if (CanInvite) ExecuteEvents.Execute(m_invite.gameObject, e, ExecuteEvents.pointerEnterHandler);
            RefreshHighlight();
        }

        public void OnPointerExit(PointerEventData e)
        {
            m_hover = false;
            if (m_invite != null) ExecuteEvents.Execute(m_invite.gameObject, e, ExecuteEvents.pointerExitHandler);
            RefreshHighlight();
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (CanInvite && e.button == PointerEventData.InputButton.Left)
                ExecuteEvents.Execute(m_invite.gameObject, e, ExecuteEvents.pointerDownHandler);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (m_invite != null && e.button == PointerEventData.InputButton.Left)
                ExecuteEvents.Execute(m_invite.gameObject, e, ExecuteEvents.pointerUpHandler);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (CanInvite) m_invite.OnPointerClick(e);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            m_rect = (RectTransform)transform;
            m_rest = m_rect.anchoredPosition;
        }

        protected override void OnDisable()
        {
            m_hover = m_highlight = false;
            Restore();
            base.OnDisable();
        }

        private void Restore()
        {
            if (!m_moving) return;
            m_rect.anchoredPosition = m_rest;
            if (m_beam != null) m_beam.SetAlpha(1f);
            m_moving = false;
        }

        private void Update()
        {
            // BaseMeshEffect runs in prefab mode too. Never animate the authored position there.
            if (!Application.IsPlaying(gameObject)) return;
            RefreshHighlight();
            if (GameSettings.ReducedMotion) { Restore(); return; }
            Sample(Time.unscaledTime);
        }

        private void RefreshHighlight()
        {
            bool highlight = CanInvite && (m_hover || EventSystem.current?.currentSelectedGameObject == m_invite.gameObject);
            if (highlight == m_highlight) return;
            m_highlight = highlight;
            graphic.SetVerticesDirty();
        }

        private void Sample(float time)
        {
            float t = time * (1f + .035f * m_bay) + 1.17f * m_bay;
            float wave = Mathf.Sin(t * (2f * Mathf.PI / m_period));
            m_rect.anchoredPosition = m_rest + Vector2.up * (wave * m_lift);
            if (m_beam != null) m_beam.SetAlpha(1f - m_pulse * (.5f + .5f * wave));
            m_moving = true;
        }

        // The atlas crop is inside (0,1). Store the bay in integer U and focus in integer V
        // so all four projections can use one material without extra canvas channels.
        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive()) return;
            var vertex = new UIVertex();
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                vertex.uv0.x += m_bay;
                if (m_highlight) vertex.uv0.y += 1f;
                mesh.SetUIVertex(vertex, i);
            }
        }
    }
}
