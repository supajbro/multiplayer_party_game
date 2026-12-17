using UnityEngine;

namespace CouchGuys.Player
{
    public sealed partial class CouchGuyAnimationDriver
    {
        [System.Serializable]
        public sealed class VisualSettings
        {
            public bool Enabled;
            public Animator m_animator;
            public Transform m_rigRoot;
            public Transform m_torsoBone;
            public Transform m_headBone;
            public Transform m_upperArmLeft;
            public Transform m_lowerArmLeft;
            public Transform m_upperArmRight;
            public Transform m_lowerArmRight;
            public Transform m_weaponHand;
            public Transform m_handLeft;
            public Transform m_handRight;
            public float m_fullMoveSpeed;
            public float m_movementDampTime;
            public float m_teleportSpeed;
            public float m_maximumAnimatedSpeed;
        }
        private bool m_visualAwake;

        public void ApplyCharacterVisual(VisualSettings settings)
        {
            bool initialized = m_visualAwake;
            if (initialized) enabled = false;
            m_animator = settings.m_animator;
            m_rigRoot = settings.m_rigRoot;
            m_torsoBone = settings.m_torsoBone;
            m_headBone = settings.m_headBone;
            m_upperArmLeft = settings.m_upperArmLeft;
            m_lowerArmLeft = settings.m_lowerArmLeft;
            m_upperArmRight = settings.m_upperArmRight;
            m_lowerArmRight = settings.m_lowerArmRight;
            m_weaponHand = settings.m_weaponHand;
            m_handLeft = settings.m_handLeft;
            m_handRight = settings.m_handRight;
            m_fullMoveSpeed = settings.m_fullMoveSpeed;
            m_movementDampTime = settings.m_movementDampTime;
            m_teleportSpeed = settings.m_teleportSpeed;
            m_maximumAnimatedSpeed = settings.m_maximumAnimatedSpeed;
            if (initialized)
            {
                m_hasWeaponParameters = false;
                m_hasWeaponAimParameter = false;
                m_punchLayer = -1;
                m_batLayer = -1;
                CacheReferences();
            }
            enabled = settings.Enabled;
        }
    }
}

namespace CouchGuys.Player
{
    public sealed partial class RobotHoverVFX
    {
        [System.Serializable]
        public sealed class VisualSettings
        {
            public bool Enabled;
            public RobotHoverVFXSettings m_settings;
            public Transform m_robotVisual;
            public Transform m_hoverRing;
            public Transform m_ringPivot;
            public Transform m_ringEffects;
            public ParticleSystem m_energyRipples;
            public ParticleSystem m_floatingParticles;
            public Renderer m_groundGlow;
            public float m_landingCompression;
            public float m_landingRecovery;
        }
        private bool m_visualAwake;

        public void ApplyCharacterVisual(VisualSettings settings)
        {
            bool initialized = m_visualAwake;
            if (initialized) enabled = false;
            m_settings = settings.m_settings;
            m_robotVisual = settings.m_robotVisual;
            m_hoverRing = settings.m_hoverRing;
            m_ringPivot = settings.m_ringPivot;
            m_ringEffects = settings.m_ringEffects;
            m_energyRipples = settings.m_energyRipples;
            m_floatingParticles = settings.m_floatingParticles;
            m_groundGlow = settings.m_groundGlow;
            m_landingCompression = settings.m_landingCompression;
            m_landingRecovery = settings.m_landingRecovery;
            if (initialized)
            {
                m_ringRenderers = System.Array.Empty<Renderer>();
                m_groundFound = false;
                m_groundAlpha = 0f;
                m_ringDetached = false;
                RefreshCharacterVisual();
            }
            enabled = settings.Enabled;
        }
    }
}

namespace CouchGuys.Player
{
    public sealed partial class PlayerEmotePlayback
    {
        [System.Serializable]
        public sealed class VisualSettings
        {
            public bool Enabled;
            public Animator m_animator;
            public Vector3 m_visualCentre;
            public Transform[] m_bones;
            public ClipOverride[] m_clipOverrides;
        }
        private bool m_visualAwake;

        public void ApplyCharacterVisual(VisualSettings settings)
        {
            RestorePose();
            bool initialized = m_visualAwake;
            if (initialized) enabled = false;
            m_animator = settings.m_animator;
            m_visualCentre = settings.m_visualCentre;
            m_bones = settings.m_bones;
            m_clipOverrides = settings.m_clipOverrides;
            if (initialized)
            {
                RefreshCharacterVisual();
            }
            enabled = settings.Enabled;
        }
    }
}

namespace CouchGuys.Player
{
    public sealed partial class WheeliePlayerPresentation
    {
        [System.Serializable]
        public sealed class VisualSettings
        {
            public bool Enabled;
            public Transform m_wheel;
            public Transform m_waist;
            public float m_wheelRadius;
            public Vector3 m_wheelAxis;
            public float m_movementLean;
            public Transform m_rightUpperArm;
            public Transform m_rightElbow;
            public Transform m_rightForearm;
            public Transform m_rightWrist;
            public Transform m_leftUpperArm;
            public Transform m_leftElbow;
            public Transform m_leftForearm;
            public Transform m_leftWrist;
        }
        private bool m_visualAwake;

        public void ApplyCharacterVisual(VisualSettings settings)
        {
            bool initialized = m_visualAwake;
            if (initialized) enabled = false;
            m_wheel = settings.m_wheel;
            m_waist = settings.m_waist;
            m_wheelRadius = settings.m_wheelRadius;
            m_wheelAxis = settings.m_wheelAxis;
            m_movementLean = settings.m_movementLean;
            m_rightUpperArm = settings.m_rightUpperArm;
            m_rightElbow = settings.m_rightElbow;
            m_rightForearm = settings.m_rightForearm;
            m_rightWrist = settings.m_rightWrist;
            m_leftUpperArm = settings.m_leftUpperArm;
            m_leftElbow = settings.m_leftElbow;
            m_leftForearm = settings.m_leftForearm;
            m_leftWrist = settings.m_leftWrist;
            if (initialized)
            {
                RefreshCharacterVisual();
            }
            enabled = settings.Enabled;
        }
    }
}

namespace CouchGuys.Gameplay.Vehicles
{
    public sealed partial class HoverAudioEmitter
    {
        [System.Serializable]
        public sealed class VisualSettings
        {
            public bool Enabled;
            public AudioSource m_source;
            public float m_mountedVolumeMultiplier;
        }
        private bool m_visualAwake;

        public void ApplyCharacterVisual(VisualSettings settings)
        {
            bool initialized = m_visualAwake;
            if (initialized) enabled = false;
            m_source = settings.m_source;
            m_mountedVolumeMultiplier = settings.m_mountedVolumeMultiplier;
            if (initialized)
            {
                RefreshCharacterVisual();
            }
            enabled = settings.Enabled;
        }
    }
}

namespace CouchGuys.Player
{
    public sealed partial class PlayerNametag
    {
        [System.Serializable]
        public sealed class VisualSettings
        {
            public bool Enabled;
            public Transform m_head;
        }
        private bool m_visualAwake;

        public void ApplyCharacterVisual(VisualSettings settings)
        {
            bool initialized = m_visualAwake;
            if (initialized) enabled = false;
            m_head = settings.m_head;
            if (initialized)
            {
                RefreshCharacterVisual();
            }
            enabled = settings.Enabled;
        }
    }
}

namespace CouchGuys.Player
{
    public partial class RobotFaceDisplay
    {
        [System.Serializable]
        public sealed class VisualSettings
        {
            public bool Enabled;
            public RobotFaceDisplaySettings m_displaySettings;
            public Renderer m_faceRenderer;
            public int m_materialIndex;
            public Renderer[] m_legacyGraphics;
            public bool m_useCRT;
        }
        public void ApplyCharacterVisual(VisualSettings settings)
        {
            RestoreOriginalDisplay();
            m_displaySettings = settings.m_displaySettings;
            m_faceRenderer = settings.m_faceRenderer;
            m_materialIndex = settings.m_materialIndex;
            m_legacyGraphics = settings.m_legacyGraphics;
            m_useCRT = settings.m_useCRT;
            enabled = settings.Enabled;
            if (m_properties != null && enabled) BindScreen();
        }
    }
}

namespace CouchGuys.Gameplay.Weapons
{
    public sealed partial class PlayerWeaponController
    {
        [System.Serializable]
        public sealed class VisualSettings
        {
            public Transform[] m_weaponModels;
            public Transform[] m_muzzles;
            public Transform[] m_healingModels;
            public Transform m_jetpackModel;
        }
        public void ApplyCharacterVisual(VisualSettings settings)
        {
            StopJetpackAudio();
            m_weaponModels = settings.m_weaponModels;
            m_muzzles = settings.m_muzzles;
            m_healingModels = settings.m_healingModels;
            m_jetpackModel = settings.m_jetpackModel;
            m_jetpackAudio = null;
            if (m_jetpackSmoke != null) m_jetpackSmoke.Follow(m_jetpackModel);
            ResolveModelReferences();
            ApplyEquippedWeapon(m_equippedIndex.Value);
        }
    }
}

namespace CouchGuys.Networking
{
    public sealed partial class NetworkPlayerOwnership
    {
        public void ApplyCharacterRenderer(Renderer identityRenderer, Transform cameraBodyRoot)
        {
            m_playerRenderer = identityRenderer;
            ResolveReferences();
            // The owned camera rig can already be detached from the player when an observer applies its spawn state.
            if (m_cameraController != null) m_cameraController.SetPlayerVisualRoot(cameraBodyRoot);
            if (IsClientInitialized) ApplyIdentityColour();
        }
    }
}
