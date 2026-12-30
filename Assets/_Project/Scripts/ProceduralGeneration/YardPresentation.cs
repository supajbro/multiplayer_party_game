using CouchGuys.Gameplay.Delivery;
using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    public sealed class YardPresentation : ScriptableObject
    {
        [System.Serializable]
        public struct Exchange
        {
            public string opener, reply;
        }

        public Transform cigarette, lager;
        public DispatcherBubbleView bubble;
        public float headOffset;
        [Min(1)] public float range;
        [Min(.5f)] public float lineSeconds;
        [Min(.01f)] public float fadeSeconds;
        [Min(0)] public float pauseSeconds;
        [Min(.01f)] public float puffSize;
        public Exchange[] exchanges;
        public string[] solo;

        // One view per gathering, even when the reply comes from the other head.
        internal sealed class Conversation
        {
            readonly YardPresentation settings;
            DispatcherBubbleView view;
            Camera camera;
            float start;
            int index, turn = -1;
            bool nearby;

            public Conversation(YardPresentation settings, int seed)
            {
                this.settings = settings;
                index = seed;
            }

            public void Remove()
            {
                if (!view) return;
                view.Hide();
                Destroy(view.gameObject);
            }

            public void Tick(Transform first, Transform second, float now)
            {
                bool pair = second != null;
                int count = pair ? settings.exchanges.Length : settings.solo.Length;
                if (!settings.bubble || count == 0) return;
                if (!camera || !camera.isActiveAndEnabled) camera = Camera.main;
                if (!camera || !InView(first) || (pair && !InView(second)))
                {
                    if (turn >= 0) view.Hide();
                    turn = -1;
                    nearby = false;
                    return;
                }
                if (!nearby)
                {
                    nearby = true;
                    start = now + .6f;
                }
                if (now < start) return;
                float elapsed = now - start;
                int speaker = pair && elapsed >= settings.lineSeconds ? 1 : 0;
                float age = elapsed - speaker * settings.lineSeconds;
                if (age >= settings.lineSeconds)
                {
                    if (view) view.Hide();
                    turn = -1;
                    index = (index + 1) % count;
                    start = now + settings.pauseSeconds;
                    return;
                }

                if (speaker != turn)
                {
                    turn = speaker;
                    if (!view)
                    {
                        view = Instantiate(settings.bubble, first.root);
                        view.CenterText();
                    }
                    int slot = index % count;
                    view.Show(!pair ? settings.solo[slot] : speaker == 0
                        ? settings.exchanges[slot].opener : settings.exchanges[slot].reply);
                }
                view.transform.position = (speaker == 0 ? first : second).position + Vector3.up * settings.headOffset;
                view.Present(camera, age, settings.lineSeconds, settings.fadeSeconds);
            }

            bool InView(Transform head)
            {
                if ((camera.transform.position - head.position).sqrMagnitude > settings.range * settings.range)
                    return false;
                Vector3 p = camera.WorldToViewportPoint(head.position + Vector3.up * settings.headOffset);
                return p.z > 0 && p.x > 0 && p.x < 1 && p.y > 0 && p.y < 1;
            }
        }
    }
}
