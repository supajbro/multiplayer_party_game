using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CouchGuys.Feedback
{
    // Some visual roots also contain seats and muzzle sockets. Deform only while
    // URP draws the frame, never while input, physics or networking samples them.
    internal sealed class VisualSquash
    {
        private Transform m_root;
        private Vector3 m_axis, m_savedScale;
        private float m_amount, m_start, m_duration;
        private int m_depth;

        public void Play(Transform root, Vector3 worldAxis, float amount, float seconds)
        {
            if (root == null || !root.gameObject.activeInHierarchy || UI.GameSettings.ReducedMotion ||
                worldAxis.sqrMagnitude < .0001f || Mathf.Abs(amount) < .001f) return;
            if (m_root == null)
            {
                RenderPipelineManager.beginContextRendering += Begin;
                RenderPipelineManager.endContextRendering += End;
            }
            m_root = root;
            Vector3 axis = root.InverseTransformDirection(worldAxis.normalized);
            // Blend the three principal axes without shearing the model or rolling it.
            m_axis = Vector3.Scale(axis, axis);
            // An exactly diagonal impact would otherwise cancel on all three axes.
            if (Mathf.Max(m_axis.x, Mathf.Max(m_axis.y, m_axis.z)) < .55f)
                m_axis = m_axis.y >= m_axis.x && m_axis.y >= m_axis.z ? Vector3.up :
                    m_axis.x >= m_axis.z ? Vector3.right : Vector3.forward;
            m_amount = Mathf.Clamp(amount, -.12f, .12f);
            m_start = Time.time;
            m_duration = Mathf.Max(.05f, seconds);
        }

        private void Begin(ScriptableRenderContext context, List<Camera> cameras)
        {
            float t = (Time.time - m_start) / m_duration;
            if (m_root == null || !m_root.gameObject.activeInHierarchy || t >= 1f || UI.GameSettings.ReducedMotion)
            {
                Stop();
                return;
            }
            if (m_depth++ != 0) return;
            m_savedScale = m_root.localScale;
            // Fast impact, smaller opposite rebound, then settle at the authored size.
            float pulse = t < .2f ? Mathf.SmoothStep(0f, 1f, t / .2f) :
                t < .64f ? Mathf.SmoothStep(1f, -.28f, (t - .2f) / .44f) :
                Mathf.SmoothStep(-.28f, 0f, (t - .64f) / .36f);
            Vector3 factor = Vector3.one + (1.5f * m_axis - .5f * Vector3.one) * (pulse * m_amount);
            m_root.localScale = Vector3.Scale(m_savedScale, factor);
        }

        private void End(ScriptableRenderContext context, List<Camera> cameras)
        {
            if (m_depth > 0 && --m_depth == 0 && m_root != null) m_root.localScale = m_savedScale;
        }

        public void Stop()
        {
            if (m_depth > 0 && m_root != null) m_root.localScale = m_savedScale;
            m_depth = 0;
            m_root = null;
            RenderPipelineManager.beginContextRendering -= Begin;
            RenderPipelineManager.endContextRendering -= End;
        }
    }
}
