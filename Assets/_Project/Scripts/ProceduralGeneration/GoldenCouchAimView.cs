using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.ProceduralGeneration
{
    public sealed class GoldenCouchAimView : MonoBehaviour
    {
        public GameObject prompt, instrument;
        public TMP_Text hint, action, power, range;
        public RectTransform fill;
        public Transform[] dots;
        public ParticleSystem burst;
        public LineRenderer ring;
        [Min(.05f)] public float radius = .32f;
        [Min(.1f)] public float landingRadius = 1.65f;

        private readonly RaycastHit[] m_hits = new RaycastHit[16];
        private int m_percent = -1, m_metres = -1;

        public void ShowPrompt(bool visible, bool pad)
        {
            prompt.SetActive(visible);
            if (visible) hint.text = pad ? "[X]  Take control" : "[E]  Take control";
        }

        public void ShowPower(float charge, float distance, bool pad, bool charging, bool throwing = false)
        {
            instrument.SetActive(true);
            int percent = Mathf.RoundToInt(100 * charge), metres = Mathf.RoundToInt(distance);
            if (m_percent != percent)
            {
                fill.anchorMax = new Vector2(charge, 1);
                power.SetText("{0}%", percent);
                m_percent = percent;
            }
            if (m_metres != metres)
            {
                range.SetText("{0} m", metres);
                m_metres = metres;
            }
            action.text = throwing ? (pad ? "Release RT to throw" : "Release LMB to throw") : charging
                ? (pad ? "Release RT to launch     [X] Exit" : "Release LMB to launch     [E] Exit")
                : (pad ? "Aim with stick     Hold RT     [X] Exit" : "Mouse to aim     Hold LMB     [E] Exit");
        }

        public void ClearAim()
        {
            instrument.SetActive(false);
            foreach (var dot in dots) dot.gameObject.SetActive(false);
            ring.enabled = false;
        }

        // Sample the same ballistic path as takeoff. Ignore the launch assembly and
        // riders. The first obstruction is a forecast, not a guaranteed touchdown.
        public float Trace(Vector3 origin, Vector3 velocity, float gravity, Transform launcher, bool throwing = false)
        {
            Vector3 last = origin, normal = Vector3.up;
            float step = (2 * velocity.y / -gravity + .5f) / 48;
            bool hit = false;
            int count = 0;
            for (int i = 1; i <= dots.Length; i++)
            {
                float t = i * step;
                Vector3 next = origin + velocity * t + Vector3.up * (.5f * gravity * t * t);
                Vector3 segment = next - last;
                int n = Physics.SphereCastNonAlloc(last, radius, segment.normalized, m_hits,
                    segment.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float nearest = float.PositiveInfinity;
                for (int j = 0; j < n; j++)
                {
                    var contact = m_hits[j];
                    if (contact.distance >= nearest || contact.transform.IsChildOf(launcher) ||
                        (!throwing && contact.collider.GetComponentInParent<Player.PlayerHealth>() != null) ||
                        (!throwing && i < 6 && contact.collider.GetComponentInParent<Gameplay.Couch.CouchCarryController>() != null)) continue;
                    hit = true;
                    nearest = contact.distance;
                    next = contact.point;
                    normal = contact.normal;
                }
                last = next;
                if (hit) break;
                var dot = dots[count++];
                dot.gameObject.SetActive(true);
                dot.position = last;
                dot.localScale = Vector3.one * Mathf.Clamp(.1f + .006f * (last - origin).magnitude, .1f, .55f);
            }
            for (int i = count; i < dots.Length; i++) dots[i].gameObject.SetActive(false);
            ring.enabled = hit;
            if (hit)
            {
                Quaternion plane = Quaternion.FromToRotation(Vector3.up, normal);
                for (int i = 0; i < ring.positionCount; i++)
                {
                    float a = i * Mathf.PI * 2 / ring.positionCount;
                    ring.SetPosition(i, last + normal * .09f + plane * new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * landingRadius);
                }
            }
            return Vector3.ProjectOnPlane(last - origin, Vector3.up).magnitude;
        }
    }
}
