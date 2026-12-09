using CouchGuys.Gameplay.Weapons;
using CouchGuys.Gameplay.Healing;
using CouchGuys.Player;
using FishNet;
using UnityEngine;

namespace CouchGuys.ProceduralGeneration
{
    [DisallowMultipleComponent]
    public sealed class ParkFountain : MonoBehaviour
    {
        public enum Phase { Idle, Building, Erupting }

        public enum RewardKind { Healing, Weapon }

        [System.Serializable]
        public sealed class RewardEntry
        {
            public RewardKind Kind;
            public HealingItemSettings HealingItem;
            public PlayerWeaponType Weapon;
            [Tooltip("Relative drop chance: this weight / total valid weights. With a total of 100, weights are percentages. Zero disables this entry.")]
            [Min(0f)] public float DropWeight = 1f;

            internal float Weight => DropWeight > 0f && !float.IsInfinity(DropWeight) &&
                (Kind == RewardKind.Healing ? HealingItem != null && HealingItem.PickupPrefab != null :
                    Kind == RewardKind.Weapon && System.Enum.IsDefined(typeof(PlayerWeaponType), Weapon))
                ? DropWeight : 0f;
        }

        [Header("Pressure Cycle")]
        [UnityEngine.Serialization.FormerlySerializedAs("m_idleSeconds")]
        [SerializeField, Min(.1f)] private float m_idleMinSeconds = 5f;
        [SerializeField, Min(.1f)] private float m_idleMaxSeconds = 10f;
        [SerializeField, Min(.1f)] private float m_buildSeconds = 2f;
        [SerializeField, Min(.1f)] private float m_eruptionSeconds = 3f;

        [Header("Player Launch")]
        [Tooltip("Vertical rise in metres at the player's configured gravity.")]
        [SerializeField, Min(.1f)] private float m_launchHeight = 12.5f;
        [SerializeField, Min(.05f)] private float m_launchRadius = .64f;
        [SerializeField, Min(.1f)] private float m_launchColumnHeight = 5.4f;
        [SerializeField, Min(.1f)] private float m_playerCooldown = 4f;

        [Header("Floating Rewards")]
        [Tooltip("All possible fountain drops. One reward is chosen per launch, weighted by Drop Weight. Empty or disabled lists spawn nothing.")]
        [SerializeField] private RewardEntry[] m_rewards;
        [Tooltip("Minimum clearance above the basin water, in fountain-local units.")]
        [SerializeField, Min(.01f)] private float m_rewardFloatHeight = .06f;
        [SerializeField, Min(0f)] private float m_rewardBobHeight = .025f;
        [SerializeField] private float m_rewardOrbitDegreesPerSecond = 12f;

        [Header("Fountain Audio")]
        [Tooltip("Saved looping 3D source. Configure its clip, volume and distance falloff on the AudioSource.")]
        [SerializeField] private AudioSource m_ambientAudio;
        [Tooltip("Saved non-looping 3D source played when the synchronized eruption begins.")]
        [SerializeField] private AudioSource m_eruptionAudio;
        [Tooltip("Saved 3D source played for each successfully spawned fountain weapon reward.")]
        [SerializeField] private AudioSource m_rewardAudio;
        [Tooltip("World-space distance from the local player at which fountain audio is active.")]
        [SerializeField, Min(1f)] private float m_audioDistance = 30f;

        [Header("Saved Effects")]
        [SerializeField] private Renderer m_centreStream;
        [SerializeField] private Renderer[] m_arcs;
        [SerializeField] private Renderer m_accents;
        [SerializeField] private ParticleSystem m_droplets;
        [SerializeField] private ParticleSystem m_ripples;
        [SerializeField, Min(.1f)] private float m_idleJetHeight = .66f;
        [SerializeField, Min(.1f)] private float m_geyserHeight = 5.4f;
        [Tooltip("Maximum height of the small warning spray before eruption, in fountain-local units.")]
        [SerializeField, Min(.1f)] private float m_buildSprayHeight = .8f;
        [SerializeField, Min(.1f)] private float m_flowRiseSeconds = .45f;
        [SerializeField, Min(.1f)] private float m_flowDrainSeconds = .9f;
        [SerializeField, Range(0, 40)] private int m_arcDroplets = 12;
        [SerializeField, Range(0, 32)] private int m_impactDroplets = 9;
        [SerializeField, Range(0, 160)] private int m_geyserDroplets = 70;
        [SerializeField, Range(0, 40)] private int m_surfaceFoam = 16;
        [SerializeField, Range(0, 6)] private int m_impactRipples = 2;
        [SerializeField, Min(1f)] private float m_effectDistance = 75f;

        internal const float WaterY = .232f;
        internal const float JetBaseY = .253f;
        private static readonly int FlowTime = Shader.PropertyToID("_FlowTime");
        private static readonly int Pressure = Shader.PropertyToID("_Pressure");
        private static readonly int FlowStrength = Shader.PropertyToID("_FlowStrength");
        private static readonly int FlowHead = Shader.PropertyToID("_FlowHead");
        private static readonly int FlowTail = Shader.PropertyToID("_FlowTail");
        private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        private readonly Collider[] m_offlineHits = new Collider[32];
        private ParticleSystem.Particle[] m_dropBuffer;
        private ParticleSystem.Particle[] m_ringBuffer;
        private MaterialPropertyBlock m_properties;
        private Color m_baseEmission;
        private float m_offset;
        private uint m_cycleSeed;
        private uint m_cycleIndex;
        private double m_cycleStart;
        private bool m_rendering = true;
        private Phase m_audioPhase;
        private bool m_audioCycleSampled;
        private ThirdPersonPlayerController m_offlineAudioPlayer;
        private float m_nextAudioPlayerSearch;

        private float IdleDuration(uint cycle) => Mathf.Lerp(Mathf.Max(.1f, m_idleMinSeconds),
            Mathf.Max(Mathf.Max(.1f, m_idleMinSeconds), m_idleMaxSeconds), Noise(unchecked(m_cycleSeed + cycle * 1664525u)));

        private void Awake()
        {
            SetGenerationSeed(0);
            if (m_accents != null) m_baseEmission = m_accents.sharedMaterial.GetColor(Emission);
            HideWaterEffects();
        }

        private void OnEnable() => WeaponPickup.FountainRewardSpawnedClient += OnRewardSpawned;

        private void OnRewardSpawned(Vector3 fountainPosition, UnityEngine.SceneManagement.Scene scene)
        {
            if (InstanceFinder.IsServerOnlyStarted || scene != gameObject.scene ||
                (fountainPosition - transform.position).sqrMagnitude > .01f || !HasNearbyLocalPlayer()) return;
            if (m_rewardAudio != null && m_rewardAudio.isActiveAndEnabled && m_rewardAudio.clip != null)
                m_rewardAudio.PlayOneShot(m_rewardAudio.clip);
        }

        public void SetGenerationSeed(int seed)
        {
            Vector3 centre = transform.position;
            uint key = unchecked((uint)seed ^ (uint)Mathf.RoundToInt(centre.x * 100f) * 73856093u ^
                                 (uint)Mathf.RoundToInt(centre.z * 100f) * 19349663u);
            m_offset = Noise(key);
            m_cycleSeed = key;
            m_cycleIndex = 0;
            m_cycleStart = 0d;
        }

        private static double Clock()
        {
            var manager = InstanceFinder.TimeManager;
            // Tick tracks the server on clients and is already authoritative on the host.
            return manager != null && (InstanceFinder.IsServerStarted || InstanceFinder.IsClientStarted)
                ? manager.TicksToTime(manager.Tick)
                : Time.timeAsDouble;
        }

        internal Phase SampleCycle(double clock, out float pressure, out float pulse, out double effectTime)
        {
            effectTime = System.Math.Max(0d, clock + m_offset *
                (Mathf.Max(m_idleMinSeconds, m_idleMaxSeconds) + m_buildSeconds + m_eruptionSeconds));
            if (effectTime < m_cycleStart)
            {
                m_cycleStart = 0d;
                m_cycleIndex = 0;
            }
            float idle = IdleDuration(m_cycleIndex);
            double length = idle + m_buildSeconds + m_eruptionSeconds;
            while (effectTime - m_cycleStart >= length)
            {
                m_cycleStart += length;
                idle = IdleDuration(++m_cycleIndex);
                length = idle + m_buildSeconds + m_eruptionSeconds;
            }
            double elapsed = effectTime - m_cycleStart;
            pressure = pulse = 0f;
            if (elapsed < idle) return Phase.Idle;

            elapsed -= idle;
            if (elapsed < m_buildSeconds)
            {
                float progress = (float)(elapsed / m_buildSeconds);
                pressure = .40f * Mathf.SmoothStep(0f, 1f, progress);
                // An integrated frequency ramp keeps pulses continuous as their cadence rises.
                float wave = .5f - .5f * Mathf.Cos(2f * Mathf.PI * m_buildSeconds *
                    (.65f * progress + 1.6f * progress * progress));
                pulse = progress * (.65f + 1.65f * wave);
                return Phase.Building;
            }

            float eruption = (float)((elapsed - m_buildSeconds) / m_eruptionSeconds);
            float rise = Mathf.SmoothStep(.40f, 1f, Mathf.InverseLerp(0f, .08f, eruption));
            float release = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.48f, 1f, eruption));
            pressure = rise * release;
            pulse = 1.65f * pressure;
            return Phase.Erupting;
        }

        private void FixedUpdate()
        {
            bool server = InstanceFinder.IsServerStarted;
            if (!server && InstanceFinder.IsClientStarted) return;
            if (SampleCycle(Clock(), out float pressure, out _, out _) != Phase.Erupting) return;

            float top = Mathf.Min(m_launchColumnHeight, JetHeight(pressure) + JetBaseY);
            if (server)
            {
                var players = PlayerHealth.Instances;
                for (int i = 0; i < players.Count; i++)
                {
                    PlayerHealth player = players[i];
                    if (player != null && player.gameObject.scene == gameObject.scene &&
                        InColumn(player.transform.position, top) &&
                        player.TryLaunchFromFountainServer(m_launchHeight, m_playerCooldown))
                        DropLaunchReward();
                }
            }
            else
            {
                Vector3 origin = transform.position;
                int count = Physics.OverlapCapsuleNonAlloc(origin, transform.TransformPoint(Vector3.up * top),
                    transform.TransformVector(Vector3.right * m_launchRadius).magnitude,
                    m_offlineHits, Physics.AllLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    var player = m_offlineHits[i].GetComponentInParent<ThirdPersonPlayerController>();
                    if (player != null && InColumn(player.transform.position, top))
                        player.TryLaunchFromFountain(m_launchHeight, m_playerCooldown);
                }
            }
        }

        private void DropLaunchReward()
        {
            RewardEntry reward = SelectReward(Random.value);
            if (reward == null) return;

            float angle = Random.Range(0f, 2f * Mathf.PI);
            float radius = Random.Range(1.18f, 1.68f);
            Vector3 surface = transform.TransformPoint(new Vector3(
                Mathf.Cos(angle) * radius, WaterY + m_rewardFloatHeight + m_rewardBobHeight,
                Mathf.Sin(angle) * radius));
            HealingItemSettings healing = reward.Kind == RewardKind.Healing ? reward.HealingItem : null;
            PlayerWeaponType type = reward.Kind == RewardKind.Weapon ? reward.Weapon : default;
            WeaponPickup.DropIntoFountainServer(type, healing, surface, gameObject.scene, transform.position,
                transform.TransformVector(Vector3.up * m_rewardBobHeight).magnitude, m_rewardOrbitDegreesPerSecond);
        }

        private RewardEntry SelectReward(float roll)
        {
            if (m_rewards == null) return null;
            double total = 0d;
            foreach (RewardEntry entry in m_rewards) total += entry?.Weight ?? 0f;
            if (total <= 0d) return null;

            double target = Mathf.Clamp01(roll) * total;
            RewardEntry last = null;
            foreach (RewardEntry entry in m_rewards)
            {
                float weight = entry?.Weight ?? 0f;
                if (weight <= 0f) continue;
                last = entry;
                if (target < weight) return entry;
                target -= weight;
            }
            // Random.value can include 1: keep that endpoint on the final valid entry.
            return last;
        }

        private bool InColumn(Vector3 position, float top)
        {
            Vector3 point = transform.InverseTransformPoint(position);
            return point.y >= -.12f && point.y <= top &&
                point.x * point.x + point.z * point.z <= m_launchRadius * m_launchRadius;
        }

        private float JetHeight(float pressure) => Mathf.Lerp(m_idleJetHeight, m_geyserHeight, pressure);

        private void LateUpdate()
        {
            if (InstanceFinder.IsServerOnlyStarted) return;
            UpdateAudio();
            var camera = Camera.main;
            bool visible = camera == null ||
                (camera.transform.position - transform.position).sqrMagnitude < m_effectDistance * m_effectDistance;
            if (visible != m_rendering)
            {
                m_rendering = visible;
                m_centreStream.enabled = visible;
                foreach (Renderer arc in m_arcs) arc.enabled = visible;
                if (!visible)
                {
                    m_droplets.Clear(false);
                    m_ripples.Clear(false);
                }
            }
            if (visible) RenderAt(Clock());
        }

        private void UpdateAudio()
        {
            Phase phase = SampleCycle(Clock(), out _, out _, out _);
            bool eruptionStarted = m_audioCycleSampled && phase == Phase.Erupting && m_audioPhase != Phase.Erupting;
            m_audioPhase = phase;
            m_audioCycleSampled = true;

            if (!HasNearbyLocalPlayer())
            {
                StopAudio();
                return;
            }

            if (m_ambientAudio != null && m_ambientAudio.isActiveAndEnabled && !m_ambientAudio.isPlaying)
                m_ambientAudio.Play();
            if (eruptionStarted && m_eruptionAudio != null && m_eruptionAudio.isActiveAndEnabled)
                m_eruptionAudio.Play();
        }

        private bool HasNearbyLocalPlayer()
        {
            float distanceSquared = m_audioDistance * m_audioDistance;
            if (InstanceFinder.IsClientStarted)
            {
                var players = PlayerHealth.Instances;
                for (int i = 0; i < players.Count; i++)
                {
                    PlayerHealth player = players[i];
                    if (player != null && player.IsOwner && player.isActiveAndEnabled &&
                        player.gameObject.scene == gameObject.scene &&
                        (player.transform.position - transform.position).sqrMagnitude <= distanceSquared)
                        return true;
                }
                return false;
            }

            if (m_offlineAudioPlayer == null && Time.unscaledTime >= m_nextAudioPlayerSearch)
            {
                m_nextAudioPlayerSearch = Time.unscaledTime + 1f;
                m_offlineAudioPlayer = FindFirstObjectByType<ThirdPersonPlayerController>();
            }
            return m_offlineAudioPlayer != null && m_offlineAudioPlayer.isActiveAndEnabled &&
                m_offlineAudioPlayer.gameObject.scene == gameObject.scene &&
                (m_offlineAudioPlayer.transform.position - transform.position).sqrMagnitude <= distanceSquared;
        }

        private void StopAudio()
        {
            if (m_ambientAudio != null && m_ambientAudio.isPlaying) m_ambientAudio.Stop();
            if (m_eruptionAudio != null && m_eruptionAudio.isPlaying) m_eruptionAudio.Stop();
            if (m_rewardAudio != null && m_rewardAudio.isPlaying) m_rewardAudio.Stop();
        }

        private void OnDisable()
        {
            WeaponPickup.FountainRewardSpawnedClient -= OnRewardSpawned;
            StopAudio();
            m_audioCycleSampled = false;
            HideWaterEffects();
        }

        private void HideWaterEffects()
        {
            if (m_centreStream != null) m_centreStream.enabled = false;
            if (m_arcs != null)
                foreach (Renderer arc in m_arcs)
                    if (arc != null) arc.enabled = false;
            if (m_droplets != null) m_droplets.Clear(false);
            if (m_ripples != null) m_ripples.Clear(false);
        }

        internal void RenderAt(double clock)
        {
            Phase phase = SampleCycle(clock, out float pressure, out float pulse, out double effectTime);
            m_properties ??= new MaterialPropertyBlock();
            if (m_baseEmission == default) m_baseEmission = m_accents.sharedMaterial.GetColor(Emission);
            m_accents.GetPropertyBlock(m_properties);
            m_properties.SetColor(Emission, m_baseEmission * (1f + pulse));
            m_accents.SetPropertyBlock(m_properties);

            float elapsed = (float)(effectTime - m_cycleStart);
            float eruptionTime = elapsed - IdleDuration(m_cycleIndex) - m_buildSeconds;
            float tailSeconds = Mathf.Max(m_flowDrainSeconds, 1.81f);
            // The previous cycle's last water is still travelling during the start of idle.
            if (phase == Phase.Idle && m_cycleIndex > 0 && elapsed < tailSeconds)
                eruptionTime = m_eruptionSeconds + elapsed;
            if (eruptionTime < -m_buildSeconds * .6f || eruptionTime >= m_eruptionSeconds + tailSeconds)
            {
                HideWaterEffects();
                return;
            }

            float strength = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, m_flowRiseSeconds, eruptionTime)) *
                (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(m_eruptionSeconds,
                    m_eruptionSeconds + m_flowDrainSeconds, eruptionTime)));
            m_centreStream.enabled = strength > .0001f;
            foreach (Renderer arc in m_arcs) arc.enabled = strength > .0001f;

            float flow = (float)(effectTime % 64d);
            float width = Mathf.Lerp(.15f, 1f, strength);
            float height = Mathf.Max(.001f, m_geyserHeight * strength);
            m_centreStream.transform.localScale = new Vector3(width, height, width);
            SetFlow(m_centreStream, flow, strength, strength, 1.05f, -.05f);
            float head = Mathf.Lerp(-.05f, 1.05f, Mathf.Clamp01(eruptionTime / m_flowDrainSeconds));
            float tail = Mathf.Lerp(-.05f, 1.05f,
                Mathf.Clamp01((eruptionTime - m_eruptionSeconds) / m_flowDrainSeconds));
            foreach (Renderer arc in m_arcs) SetFlow(arc, flow, .29f * strength, strength, head, tail);
            SampleParticles(effectTime, eruptionTime);
        }

        private void SetFlow(Renderer stream, float time, float pressure, float strength, float head, float tail)
        {
            stream.GetPropertyBlock(m_properties);
            m_properties.SetFloat(FlowTime, time);
            m_properties.SetFloat(Pressure, pressure);
            m_properties.SetFloat(FlowStrength, strength);
            m_properties.SetFloat(FlowHead, head);
            m_properties.SetFloat(FlowTail, tail);
            stream.SetPropertyBlock(m_properties);
        }

        public static Vector3 NozzleDirection(int index)
        {
            float angle = (45f + index * 90f) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        }

        public static Vector3 EvaluateArc(int index, float t)
        {
            Vector3 radial = NozzleDirection(index) * Mathf.Lerp(2.335f, .91f, t);
            radial.y = Mathf.Lerp(.496f, WaterY - .012f, t) + 3.05f * t * (1f - t);
            return radial;
        }

        private float SampleJetEmission(float elapsed)
        {
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, m_flowRiseSeconds, elapsed));
            float release = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(
                m_eruptionSeconds - Mathf.Min(m_flowDrainSeconds, m_eruptionSeconds * .5f), m_eruptionSeconds, elapsed));
            return rise * release;
        }

        private float SampleSprayEmission(float elapsed, out float height)
        {
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, m_flowRiseSeconds, elapsed));
            float warning = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-m_buildSeconds * .6f, 0f, elapsed));
            height = Mathf.Lerp(m_buildSprayHeight * warning, m_geyserHeight, rise);
            float release = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(
                m_eruptionSeconds - Mathf.Min(m_flowDrainSeconds, m_eruptionSeconds * .5f), m_eruptionSeconds, elapsed));
            return Mathf.Lerp(.2f * warning, 1f, rise) * release;
        }

        private void SampleParticles(double time, float eruptionTime)
        {
            m_dropBuffer ??= new ParticleSystem.Particle[m_droplets.main.maxParticles];
            m_ringBuffer ??= new ParticleSystem.Particle[m_ripples.main.maxParticles];
            int drops = 0, rings = 0;
            for (int jet = 0; jet < 4; jet++)
            {
                uint salt = (uint)(jet * 691);
                Vector3 impact = EvaluateArc(jet, 1f);
                impact.y = WaterY + .026f;
                for (int i = 0; i < m_arcDroplets; i++)
                {
                    float age = Age(time, .73f, i, m_arcDroplets, salt, out uint key);
                    float emission = SampleJetEmission(eruptionTime - age * .73f);
                    Vector3 point = EvaluateArc(jet, age) + Scatter(key) * (.038f + age * .05f);
                    Write(m_dropBuffer, ref drops, point, .04f + .043f * Noise(key + 2), .83f * emission, key);
                }
                for (int i = 0; i < m_impactDroplets; i++)
                {
                    float age = Age(time, .45f, i, m_impactDroplets, salt + 733u, out uint key);
                    float emission = SampleJetEmission(eruptionTime - .73f - age * .45f);
                    Vector3 point = impact + Scatter(key) * (age * .39f);
                    point.y += 1.0f * age * (1f - age);
                    Write(m_dropBuffer, ref drops, point, Mathf.Lerp(.087f, .026f, age), .9f * (1f - age) * emission, key);
                }
                for (int i = 0; i < m_impactRipples; i++)
                    Ripple(time, i, m_impactRipples, salt + 36u, impact, .7f, 1f, eruptionTime - .73f, ref rings);
            }

            int geyserDrops = m_geyserDroplets;
            for (int i = 0; i < geyserDrops; i++)
            {
                float age = Age(time, .69f, i, geyserDrops, 2933u, out uint key);
                // Sample pressure at birth so airborne droplets finish their paths after shutoff.
                float pressure = SampleSprayEmission(eruptionTime - age * .69f, out float height);
                if (pressure <= 0f) continue;
                float presence = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.02f, .32f, .17f + pressure - Noise(key + 5)));
                if (presence <= 0f) continue;
                Vector3 point = Scatter(key) * (.06f + (.14f + .61f * pressure) * age);
                point.y = JetBaseY + 4f * age * (1f - age) * height * (.55f + .60f * Noise(key + 2));
                Write(m_dropBuffer, ref drops, point, (.095f + .13f * pressure) * (1f - age * .70f),
                    presence * pressure * (1f - age) * .84f, key);
            }
            for (int i = 0; i < m_surfaceFoam; i++)
            {
                float age = Age(time, .52f, i, m_surfaceFoam, 5461u, out uint key);
                float pressure = SampleJetEmission(eruptionTime - age * .52f);
                Vector3 point = Scatter(key) * (.12f + (.20f + .59f * pressure) * age);
                point.y = WaterY + .048f + age * (1f - age) * (.24f + pressure * .69f);
                Write(m_dropBuffer, ref drops, point, .08f + .085f * pressure,
                    (.37f + .60f * pressure) * pressure * (1f - age), key);
            }
            for (int i = 0; i < m_impactRipples; i++)
                Ripple(time, i, m_impactRipples, 26611u, Vector3.up * (WaterY + .022f),
                    1.3f, .8f, eruptionTime, ref rings);

            Present(m_droplets, m_dropBuffer, drops);
            Present(m_ripples, m_ringBuffer, rings);
        }

        private void Ripple(double time, int i, int count, uint salt, Vector3 centre, float size, float alpha,
            float eruptionTime, ref int rings)
        {
            float age = Age(time, 1.08f, i, count, salt, out uint key);
            Write(m_ringBuffer, ref rings, centre + Vector3.up * (.004f * i), .16f + age * size,
                Mathf.Sin(age * Mathf.PI) * .62f * alpha * SampleJetEmission(eruptionTime - age * 1.08f), key);
        }

        private static void Present(ParticleSystem system, ParticleSystem.Particle[] buffer, int count)
        {
            if (!system.isPaused)
            {
                system.Play(false);
                system.Pause(false);
            }
            system.SetParticles(buffer, count);
        }

        private static void Write(ParticleSystem.Particle[] buffer, ref int count, Vector3 point, float size, float alpha, uint key)
        {
            if (alpha <= .001f) return;
            if (count >= buffer.Length) return;
            buffer[count++] = new ParticleSystem.Particle
            {
                position = point, startSize = size, startLifetime = 1f, remainingLifetime = 1f,
                startColor = new Color(.67f, .94f, 1f, alpha), randomSeed = key | 1u
            };
        }

        private static float Age(double clock, float life, int i, int count, uint salt, out uint key)
        {
            double phase = clock / life + (double)i / count + Noise(salt);
            double generation = System.Math.Floor(phase);
            key = unchecked((uint)(long)generation * 1664525u + (uint)i * 1013904223u + salt);
            return (float)(phase - generation);
        }

        private static Vector3 Scatter(uint key)
        {
            float theta = Noise(key) * Mathf.PI * 2f;
            float radius = Mathf.Sqrt(Noise(key + 1));
            return new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta)) * radius;
        }

        private static float Noise(uint value)
        {
            unchecked
            {
                value = (value ^ (value >> 16)) * 0x7feb352du;
                value = (value ^ (value >> 15)) * 0x846ca68bu;
                return ((value ^ (value >> 16)) & 0x00ffffffu) / 16777216f;
            }
        }
    }
}
