using CouchGuys.Gameplay.Pedestrians;
using System.Collections.Generic;
using CouchGuys.Gameplay.Delivery;
using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    // Only the server owns the schedule. The usual pedestrian prefabs replicate the residents.
    public sealed class YardBreak : MonoBehaviour
    {
        internal readonly struct Site
        {
            public readonly DeliveryDestination House;
            public readonly Vector3 Mid, Left, Right, Front;
            public Site(DeliveryDestination house, Vector3 mid, Vector3 left, Vector3 right, Vector3 front)
            {
                House = house; Mid = mid; Left = left; Right = right; Front = front;
            }
        }

        private sealed class Gathering
        {
            public Site Place;
            public int Round = -1;
            public bool Cancelled;
            public PedestrianController First, Second;
            public bool Started;

            // A resident can flee the yard. Keep the pair together if either is still near a player.
            public bool HasNearbyResident => Nearby(First) || Nearby(Second);

            private static bool Nearby(PedestrianController resident) =>
                resident && resident.IsSpawned && resident.IsAlive &&
                PedestrianManager.DistanceToClosestPlayer(resident.transform.position) <= YardRange;

            public void Clear(PedestrianManager manager)
            {
                // Let dead residents finish the normal corpse timer.
                if (manager != null)
                {
                    if (First && First.IsSpawned && First.IsAlive) manager.Despawn(First);
                    if (Second && Second.IsSpawned && Second.IsAlive) manager.Despawn(Second);
                }
                First = Second = null;
                Started = false;
            }
        }

        private PedestrianManager pedestrians;
        private DeliveryManager jobs;
        private List<Site> sites;
        private Gathering[] slots;
        private int seed;
        private double nextCheck;
        private const int Duration = 55;
        private const float YardRange = 95f;

        internal void Setup(DeliveryManager manager, List<Site> available, int mapSeed)
        {
            jobs = manager;
            sites = available;
            seed = mapSeed;
            slots = new Gathering[Mathf.Min(4, sites.Count)];
            for (int i = 0; i < slots.Length; i++) slots[i] = new Gathering();
            jobs.DeliveriesChanged += CancelDeliveries;
        }

        private void OnDisable()
        {
            if (slots != null)
                foreach (var slot in slots) slot.Clear(pedestrians);
        }

        private void OnDestroy()
        {
            if (jobs != null) jobs.DeliveriesChanged -= CancelDeliveries;
        }

        private bool Busy(DeliveryDestination house)
        {
            if (!house) return true;
            foreach (var job in jobs.Deliveries)
                if (jobs.GetDestination(job.DestinationIndex) == house) return true;
            return false;
        }

        private void CancelDeliveries()
        {
            foreach (var slot in slots)
                if (slot.Round >= 0 && Busy(slot.Place.House))
                {
                    slot.Cancelled = true;
                    slot.Clear(pedestrians);
                }
        }

        private void Update()
        {
            if (!jobs || !jobs.IsServerInitialized) return;
            // The generator installs its pedestrian manager after collecting yard sites.
            if (!pedestrians) pedestrians = jobs.GetComponent<PedestrianManager>();
            if (!pedestrians || !pedestrians.ReadyForYards) return;
            var clock = jobs.TimeManager;
            double now = clock.TicksToTime(clock.Tick);
            if (now < nextCheck && now >= nextCheck - 1) return;
            nextCheck = now + .5;
            Refresh(now);
        }

        private void Refresh(double now)
        {
            // Stagger four independent pools so groups never occupy the same garden.
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                int round = (int)((now + i * 13) / Duration);
                int key = unchecked(seed ^ (round * 73856093) ^ (i * 19349663));
                if (round != slot.Round)
                {
                    // Leave Round unchanged so we can rotate as soon as everyone moves away.
                    if (slot.Started && slot.HasNearbyResident && !Busy(slot.Place.House)) continue;
                    slot.Clear(pedestrians);
                    slot.Round = round;
                    int count = 1 + (sites.Count - 1 - i) / slots.Length;
                    slot.Place = sites[i + new System.Random(key).Next(count) * slots.Length];
                    slot.Cancelled = Busy(slot.Place.House);
                }
                if (slot.Cancelled || Busy(slot.Place.House)) { slot.Clear(pedestrians); continue; }
                // Spawn once per event, even if both residents die or the players leave.
                if (slot.Started || PedestrianManager.DistanceToClosestPlayer(slot.Place.Mid) > YardRange) continue;
                slot.Started = true;
                var roll = new System.Random(key ^ 0x71624);
                var site = slot.Place;
                bool pair = roll.Next(100) < 58;
                int first = roll.Next(10);
                slot.First = Make(first, pair ? site.Left : site.Mid,
                    Quaternion.AngleAxis(pair ? 59f : roll.Next(-28, 29), Vector3.up) * site.Front, roll);
                if (pair) slot.Second = Make((first + roll.Next(1, 10)) % 10,
                    site.Right, Quaternion.AngleAxis(-59f, Vector3.up) * site.Front, roll);
                if (slot.First && slot.Second) slot.First.PairWith(slot.Second);
            }
        }

        private PedestrianController Make(int model, Vector3 point, Vector3 facing, System.Random roll)
        {
            return pedestrians.SpawnInYard(model, point, Quaternion.LookRotation(facing), roll.Next(3) == 0);
        }

        // Overlay a two-bone reach on the original idle animation. Never move the feet.
        internal sealed class Resident
        {
            readonly Transform root, head, arm, elbow, hand, prop;
            internal Transform Head => head;
            readonly ParticleSystem trail;
            readonly float puffSize;
            float previousCycle = -1f;
            readonly bool smoke, thinHands;
            readonly float phase;
            readonly Transform[] fingers = new Transform[3];
            readonly Vector3 mouthLocal;
            // Mouth height and depth from each supplied Character 01-10 head pivot, in metres.
            static readonly Vector2[] Mouths =
            {
                new(.066f,.157f), new(-.008f,.211f), new(.031f,.172f), new(.01f,.157f),
                new(-.025f,.21f), new(.004f,.176f), new(-.019f,.236f), new(.001f,.20f),
                new(-.005f,.20f), new(.019f,.174f)
            };
            public Resident(Transform body, Transform item, bool cigarette, int model, float offset, float puffSize)
            {
                thinHands = model == 0 || model == 2 || model == 3 || model == 6 || model == 7 || model == 8 || model == 9;
                root = body; prop = item; smoke = cigarette; phase = offset;
                this.puffSize = puffSize;
                if (smoke) trail = prop.GetComponentInChildren<ParticleSystem>();
                var animator = root.GetComponentInChildren<Animator>();
                animator.Rebind();
                animator.Update(0);
                head = animator.GetBoneTransform(HumanBodyBones.Head);
                mouthLocal = Quaternion.Inverse(head.rotation) * (root.forward * Mouths[model].y + root.up * Mouths[model].x);
                arm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                elbow = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                // Supplied rigs have a single articulated mitten and thumb.
                Transform joint = hand;
                for (int i = 0; i < fingers.Length; i++)
                {
                    joint = joint.Find("mixamorig:RightHandIndex" + (i + 1));
                    if (!joint) break;
                    fingers[i] = joint;
                }
            }

            public void Remove()
            {
                if (prop) { prop.gameObject.SetActive(false); Destroy(prop.gameObject); }
            }

            public void Pose(float time)
            {
                float t = time + phase;
                float cycle = Mathf.Repeat(t, smoke ? 7.7f : 9.3f);
                float lift = Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Min(cycle, 3.1f - cycle) / .95f));
                Vector3 up = root.up, f = root.forward, r = root.right;
                Vector3 mouth = head.position + head.rotation * mouthLocal;
                Quaternion rotation = root.rotation * Quaternion.Euler(smoke ? 97f : -69f * lift, smoke ? 31f : -8f, 0);
                Vector3 offset = smoke ? r * .119f - f * .012f - up * (thinHands ? .019f : .041f)
                    : rotation * new Vector3(.084f, -.016f, -.053f);
                Vector3 atMouth = mouth + rotation * Vector3.up * (smoke ? .045f : -.098f) + offset;
                Vector3 rest = arm.position + r * .064f - up * (.254f + .024f * Mathf.Sin(t * 2)) + f * .263f;
                Vector3 goal = Vector3.Lerp(rest, atMouth, lift);
                Vector3 dir = (goal - arm.position).normalized;
                float a = Vector3.Distance(arm.position, elbow.position);
                float b = Vector3.Distance(elbow.position, hand.position);
                float reach = Mathf.Clamp(Vector3.Distance(arm.position, goal), Mathf.Abs(a - b) + .001f, a + b - .001f);
                float x = (a*a - b*b + reach*reach) / (2*reach);
                Vector3 bend = Vector3.ProjectOnPlane(r * .42f - up, dir).normalized;
                Vector3 joint = arm.position + dir*x + bend*Mathf.Sqrt(Mathf.Max(0, a*a - x*x));
                arm.rotation = Quaternion.FromToRotation(elbow.position - arm.position, joint - arm.position) * arm.rotation;
                elbow.rotation = Quaternion.FromToRotation(hand.position - elbow.position, goal - elbow.position) * elbow.rotation;
                // Local Y follows the fingers and Z faces into the palm.
                Quaternion target = smoke ? Quaternion.LookRotation(-f - .31f*r, -r + .31f*f)
                    : rotation * Quaternion.LookRotation(Vector3.left, Vector3.forward);
                // Spread the grip twist along the forearm instead of folding the wrist.
                Vector3 axis = (hand.position - elbow.position).normalized;
                Vector3 from = Vector3.ProjectOnPlane(hand.right, axis);
                Vector3 to = Vector3.ProjectOnPlane(target * Vector3.right, axis);
                if (from.sqrMagnitude > .04f && to.sqrMagnitude > .04f)
                    elbow.rotation = Quaternion.AngleAxis(Mathf.Clamp(Vector3.SignedAngle(from, to, axis), -65f, 65f), axis) * elbow.rotation;
                hand.rotation = target;
                for (int i = 0; i < fingers.Length; i++)
                    if (fingers[i]) fingers[i].localRotation = Quaternion.Euler(smoke ? 5f : (i == 0 ? 15f : 41f), 0, 0);
                prop.SetPositionAndRotation(hand.position - offset, rotation);
                // Exhale as the hand leaves the lips. The tip and puff share the same world-space smoke.
                if (trail && previousCycle >= 0 && previousCycle < 2.45f && cycle >= 2.45f && cycle < 3.1f)
                {
                    const int puffCount = 9;
                    for (int i = 0; i < puffCount; i++)
                    {
                        float spread = (float)i / (puffCount - 1);
                        trail.Emit(new ParticleSystem.EmitParams
                        {
                            position = mouth + f * .045f,
                            velocity = f * (.22f + .35f * spread) + r * (.08f * Mathf.Sin(i * 2f)),
                            startSize = puffSize * (1.25f - .5f * spread),
                            startLifetime = 1.5f - .45f * spread,
                            startColor = new Color(1, 1, 1, .85f)
                        }, 1);
                    }
                }
                previousCycle = cycle;
            }
        }
    }
}

