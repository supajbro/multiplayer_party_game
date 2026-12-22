using UnityEngine;

namespace CouchGuys.Player
{
    public sealed partial class CouchGuyAnimationDriver
    {
        [Header("Expressive movement (degrees)")]
        [SerializeField, Range(0, 25)] private float m_startStopLean = 17f;
        [SerializeField, Range(0, 12)] private float m_carryRock = 5f;
        [SerializeField, Range(0, 25)] private float m_hitFlinch = 14f;
        [Header("Held by a teammate")]
        [SerializeField, Range(0, 65)] private float m_armSwing = 34f;
        [SerializeField, Range(0, 75)] private float m_struggleSwing = 56f;
        [SerializeField, Range(.2f, 3f)] private float m_swingFrequency = 1.15f;

        private PlayerEmoteController m_emotes;
        private PlayerStamina m_stamina;
        private Vector3 m_motionVelocity, m_fastVelocity, m_slowVelocity;
        private int m_lastGripCount;
        private float m_recoilPitch, m_recoilSpeed;
        private float m_hitTime, m_swingPhase, m_heldBlend, m_struggleBlend, m_effortPhase;

        private void ResetBodyMotion()
        {
            m_emotes = GetComponent<PlayerEmoteController>();
            m_stamina = GetComponent<PlayerStamina>();
            m_batHealth = GetComponent<PlayerHealth>();
            m_motionVelocity = m_fastVelocity = m_slowVelocity = Vector3.zero;
            m_swingPhase = m_heldBlend = m_struggleBlend = m_effortPhase = 0f;
            m_hitTime = float.NegativeInfinity;
        }

        private void ApplyBodyMotion(float dt)
        {
            if (IsInVehicle || m_trolleyLeftGrip != null || UI.GameSettings.ReducedMotion ||
                (m_batHealth != null && m_batHealth.IsKnockedDown) ||
                (m_emotes != null && m_emotes.IsEmoting))
            {
                m_fastVelocity = m_slowVelocity = Vector3.zero;
                m_heldBlend = m_struggleBlend = 0f;
                return;
            }

            // Two response times give a short overshoot at starts and stops without
            // differentiating noisy network position samples or reacting to camera yaw.
            m_fastVelocity = Vector3.Lerp(m_fastVelocity, m_motionVelocity, 1f - Mathf.Exp(-17f * dt));
            m_slowVelocity = Vector3.Lerp(m_slowVelocity, m_motionVelocity, 1f - Mathf.Exp(-4f * dt));
            Vector3 travel = transform.InverseTransformDirection(m_fastVelocity) / m_fullMoveSpeed;
            Vector3 surge = transform.InverseTransformDirection(m_fastVelocity - m_slowVelocity) / m_fullMoveSpeed;
            bool held = m_couchCarrier != null && m_couchCarrier.HeldByTeammate;
            bool struggling = held && m_couchCarrier.Struggling;
            m_heldBlend = Mathf.MoveTowards(m_heldBlend, held ? 1f : 0f, dt * 8f);
            m_struggleBlend = Mathf.MoveTowards(m_struggleBlend, struggling ? 1f : 0f, dt * 9f);

            // Keep precision poses and their muzzle alignment intact.
            if (!held && !m_wasCarrying && (m_equippedWeapon > 0 || m_batEquipped || m_holdingItem ||
                m_pointing || Time.time < m_punchUntil))
            {
                m_heldBlend = 0f;
                return;
            }

            Vector3 lean = Vector3.ClampMagnitude(surge * 1.55f + travel * .27f, 1f) * m_startStopLean;
            float pitch = lean.z, roll = -lean.x, twist = 0f;
            if (m_wasCarrying)
            {
                float speed = Mathf.Clamp01(travel.magnitude);
                float effort = m_stamina != null && m_stamina.IsExhausted ? 1.4f : 1f;
                m_effortPhase = Mathf.Repeat(m_effortPhase + dt * (5f + speed * 6f), 2f * Mathf.PI);
                float rock = m_carryRock * effort * (.2f + .8f * speed);
                roll += Mathf.Sin(m_effortPhase) * rock;
                pitch += rock * (.8f - .4f * Mathf.Cos(2f * m_effortPhase));
                twist = Mathf.Cos(m_effortPhase) * rock;
            }

            var couch = m_couchCarrier != null ? m_couchCarrier.CarriedCouch : null;
            if (couch != null && !couch.IsSled)
            {
                int grips = couch.ActiveCarrierCount;
                if (grips < m_lastGripCount) m_recoilSpeed -= 225f;
                m_lastGripCount = grips;
                float step = Mathf.Min(.033f, dt);
                float tension = Mathf.Clamp(-surge.z * 28f, -16f, 16f);
                m_recoilSpeed += ((tension - m_recoilPitch) * 180f - m_recoilSpeed * 9f) * step;
                m_recoilPitch = Mathf.Clamp(m_recoilPitch + m_recoilSpeed * step, -20f, 20f);
                pitch += m_recoilPitch;
                roll += Mathf.Clamp(-surge.x * 18f, -12f, 12f);
            }
            else
            {
                m_lastGripCount = 0;
                m_recoilPitch = m_recoilSpeed = 0f;
            }

            float age = Time.time - m_hitTime;
            if (age < .45f)
            {
                float recoil = Mathf.Sin(age * 19f) * Mathf.Exp(-6f * age) * m_hitFlinch;
                pitch -= recoil;
                roll += recoil * .65f;
            }

            if (m_heldBlend > 0f)
            {
                float frequency = m_swingFrequency * (1f + m_struggleBlend);
                m_swingPhase = Mathf.Repeat(m_swingPhase + dt * frequency * 2f * Mathf.PI, 2f * Mathf.PI);
                roll = Mathf.Lerp(roll, Mathf.Sin(m_swingPhase - .6f) * 9f + lean.x * .65f, m_heldBlend);
                pitch = Mathf.Lerp(pitch, -8f - lean.z * .55f, m_heldBlend);
                twist += Mathf.Cos(m_swingPhase) * 10f * m_heldBlend;
            }
            else m_swingPhase = 0f;

            RotateInPlayerSpace(m_torsoBone, pitch, twist, roll);
            RotateInPlayerSpace(m_headBone, -.62f * pitch, -.5f * twist, -.7f * roll);

            if (m_heldBlend <= 0f) return;
            float drag = Mathf.Clamp(-travel.z * 12f - surge.z * 16f, -22f, 22f);
            SwingArm(m_upperArmLeft, m_lowerArmLeft, m_handLeft, drag);
            SwingArm(m_upperArmRight, m_lowerArmRight, m_handRight, drag);
        }

        private void RotateInPlayerSpace(Transform bone, float pitch, float yaw, float roll)
        {
            if (bone == null) return;
            Quaternion basis = transform.rotation;
            bone.rotation = basis * Quaternion.Euler(pitch, yaw, roll) * Quaternion.Inverse(basis) * bone.rotation;
        }

        private void SwingArm(Transform upper, Transform lower, Transform hand, float drag)
        {
            if (upper == null || lower == null || hand == null) return;
            // Imported rigs disagree on left/right naming and bone axes. Work from
            // the actual shoulder position and aim each segment in player space.
            float side = Mathf.Sign(transform.InverseTransformPoint(upper.position).x);
            float phase = m_swingPhase + (side < 0f ? Mathf.PI : 0f);
            float amplitude = Mathf.Lerp(m_armSwing, m_struggleSwing, m_struggleBlend);
            float spread = side * (23f + 13f * m_struggleBlend + 7f * Mathf.Cos(phase));
            AimSegment(upper, lower, drag + amplitude * Mathf.Sin(phase), spread);
            // The forearm trails the shoulder and folds forward at the elbow.
            AimSegment(lower, hand, drag + 24f + amplitude * Mathf.Sin(phase - .42f), spread * .6f);
        }

        private void AimSegment(Transform bone, Transform end, float swing, float spread)
        {
            Vector3 direction = transform.rotation * Quaternion.Euler(-swing, 0f, spread) * Vector3.down;
            Quaternion delta = Quaternion.FromToRotation(end.position - bone.position, direction);
            bone.rotation = Quaternion.Slerp(Quaternion.identity, delta, m_heldBlend) * bone.rotation;
        }
    }
}
