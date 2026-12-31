using UnityEngine;
using UnityEngine.InputSystem;

namespace CouchGuys.Input
{
    /// <summary>
    /// Owns the local player's input action map and exposes intent to gameplay systems.
    /// Keeping device input here makes movement and camera logic independent of bindings.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerInputReader : MonoBehaviour
    {
        private const string PlayerMapName = "Player";

        [Header("Input Actions")]
        [SerializeField] private InputActionAsset m_inputActions;

        [Header("Hotbar")]
        [SerializeField] private bool m_invertHotbarScroll;

        private InputActionMap m_playerMap;
        private InputAction m_moveAction;
        private InputAction m_lookAction;
        private InputAction m_jumpAction;
        private InputAction m_sprintAction;
        private InputAction m_interactAction;
        private InputAction m_shootAction;
        private InputAction m_reloadAction;
        private InputAction m_pistolAction;
        private InputAction m_assaultRifleAction;
        private InputAction m_shotgunAction;
        private InputAction m_teleportToDeliveryAction;
        private InputActionAsset m_runtimeInputActions;
        private bool m_gameplaySuppressed;
        private bool m_scriptedRide;
        private bool m_emoteWheelOpen;
        private InputAction m_emoteAction;
        private int m_consumedInteractFrame = -1;

        // Consumers claim a press only after selecting their interaction. Reading intent
        // for prompts/priority checks must not consume it.
        public bool TryConsumeInteractPress(bool vehicle = false)
        {
            if (!(vehicle ? VehicleInteractPressedThisFrame : InteractPressedThisFrame)) return false;
            m_consumedInteractFrame = Time.frameCount;
            return true;
        }
        public bool GameplaySuppressionRequested => m_gameplaySuppressed;
        public bool ScriptedRideActive => m_scriptedRide;
        private Player.PlayerCouchCarrier m_carrier;
        private bool GrabBusy => m_carrier != null && m_carrier.InTeammateGrab;
        internal bool BreakFreeHeld => (m_jumpAction?.IsPressed() ?? false) || Gamepad.current?.buttonSouth.isPressed == true;
        internal bool GrabInteract => m_consumedInteractFrame != Time.frameCount &&
            ((m_interactAction?.WasPressedThisFrame() ?? false) || Gamepad.current?.buttonNorth.wasPressedThisFrame == true);
        internal bool AimingCouch { get; set; }
        internal float CouchHeading { get; set; }
        internal bool CouchInputAvailable => isActiveAndEnabled && !MenuBlocked && !m_gameplaySuppressed &&
            !m_emoteWheelOpen && Time.timeScale > 0 && (Application.isFocused || Application.isBatchMode);
        internal bool CouchPad => Gamepad.current != null && (Gamepad.current.buttonWest.isPressed ||
            Gamepad.current.rightTrigger.isPressed || Gamepad.current.rightStick.IsActuated(.15f));
        internal bool CouchInteract => CouchInputAvailable && m_consumedInteractFrame != Time.frameCount &&
            (VehicleInteractPressedThisFrame || (Gamepad.current?.buttonWest.wasPressedThisFrame ?? false));
        internal void ConsumeCouchInteract() => m_consumedInteractFrame = Time.frameCount;
        internal bool CouchFireDown => (m_shootAction?.WasPressedThisFrame() ?? false) ||
            (Gamepad.current?.rightTrigger.wasPressedThisFrame ?? false);
        internal bool CouchFireHeld => VehicleShootHeld || (Gamepad.current?.rightTrigger.isPressed ?? false);
        internal Vector2 CouchLook => VehicleLook + CouchGuys.UI.GameSettings.AdjustLook(
            Gamepad.current?.rightStick.ReadValue() ?? Vector2.zero, true) * (1000f * Time.deltaTime);
        private bool GameplaySuppressed => AimingCouch || m_gameplaySuppressed || MenuBlocked || m_emoteWheelOpen;
        public bool CanOpenEmoteWheel => !GrabBusy && !AimingCouch && isActiveAndEnabled && (!m_gameplaySuppressed || m_scriptedRide) && !MenuBlocked && !m_emoteWheelOpen && Time.timeScale > 0f;
        public bool CanContinueEmoteWheel => isActiveAndEnabled && (!m_gameplaySuppressed || m_scriptedRide) && !MenuBlocked && Time.timeScale > 0f;
        public bool EmotePressedThisFrame => m_emoteAction?.WasPressedThisFrame() ?? false;
        public bool EmoteHeld => m_emoteAction?.IsPressed() ?? false;
        public void SetEmoteWheelOpen(bool open) => m_emoteWheelOpen = open;
        public bool EmoteInterruptedByInput => (!m_scriptedRide && ((m_moveAction?.ReadValue<Vector2>().sqrMagnitude ?? 0f) > .01f ||
            (m_jumpAction?.IsPressed() ?? false))) || (m_shootAction?.IsPressed() ?? false) ||
            (m_interactAction?.IsPressed() ?? false) || (m_reloadAction?.WasPressedThisFrame() ?? false) ||
            (Keyboard.current?.escapeKey.wasPressedThisFrame ?? false) ||
            (Keyboard.current?.qKey.wasPressedThisFrame ?? false) ||
            (Keyboard.current?.digit1Key.wasPressedThisFrame ?? false) ||
            (Keyboard.current?.digit2Key.wasPressedThisFrame ?? false) ||
            (Keyboard.current?.digit3Key.wasPressedThisFrame ?? false) ||
            (Keyboard.current?.digit4Key.wasPressedThisFrame ?? false) ||
            (Keyboard.current?.digit5Key.wasPressedThisFrame ?? false);
        private bool MenuBlocked => CouchGuys.UI.LoadingScreenController.BlocksGameplayInput ||
            CouchGuys.Networking.GameplaySessionController.BlocksLocalInput ||
            CouchGuys.Networking.PlayerDebugMenu.IsOpen || CouchGuys.UI.DispatcherMenuController.IsLocalInteractionActive;

        public Vector2 Move => !GameplaySuppressed ? m_moveAction?.ReadValue<Vector2>() ?? Vector2.zero : Vector2.zero;
        /// <summary>Unfiltered movement intent for a system which has temporarily taken gameplay control.</summary>
        public Vector2 VehicleMove => MenuBlocked ? Vector2.zero : m_moveAction?.ReadValue<Vector2>() ?? Vector2.zero;
        public bool CanDriveTrolley => isActiveAndEnabled && !GameplaySuppressed && Time.timeScale > 0f;
        /// <summary>Unfiltered look intent while seated in a vehicle.</summary>
        public Vector2 VehicleLook => MenuBlocked || m_emoteWheelOpen ? Vector2.zero : AdjustedLook();
        public bool ScriptedRideJumpPressedThisFrame => m_scriptedRide && !MenuBlocked && !m_emoteWheelOpen && (m_jumpAction?.WasPressedThisFrame() ?? false);
        /// <summary>Unfiltered interact state used to support hold-to-enter/exit while player gameplay is suppressed.</summary>
        public bool VehicleInteractHeld => !GrabBusy && !MenuBlocked && (m_interactAction?.IsPressed() ?? false);
        public bool VehicleInteractPressedThisFrame => !GrabBusy && m_consumedInteractFrame != Time.frameCount && !MenuBlocked && (m_interactAction?.WasPressedThisFrame() ?? false);
        public bool VehicleHornPressedThisFrame => !MenuBlocked && (Mouse.current?.leftButton.wasPressedThisFrame ?? false);
        public bool VehicleShootHeld => !MenuBlocked && (m_shootAction?.IsPressed() ?? false);
        public Vector2 Look => !GameplaySuppressed ? AdjustedLook() : Vector2.zero;
        private Vector2 AdjustedLook() => CouchGuys.UI.GameSettings.AdjustLook(m_lookAction?.ReadValue<Vector2>() ?? Vector2.zero, m_lookAction?.activeControl?.device is Gamepad);
        internal bool CanRequestJump => isActiveAndEnabled && !GameplaySuppressed && Time.timeScale > 0f;
        public bool JumpPressedThisFrame => CanRequestJump && (m_jumpAction?.WasPressedThisFrame() ?? false);
        // Downed movement is suppressed, but the give-up hold must remain available.
        public bool GiveUpHeld => isActiveAndEnabled && !MenuBlocked && !m_emoteWheelOpen &&
            Application.isFocused && Time.timeScale > 0f && (Keyboard.current?.spaceKey.isPressed ?? false);
        public bool SprintHeld => !GameplaySuppressed && (m_sprintAction?.IsPressed() ?? false);
        internal bool CarryInteractHeld => VehicleInteractHeld || Gamepad.current?.buttonNorth.isPressed == true;
        public bool InteractPressedThisFrame => !GrabBusy && !GameplaySuppressed && GrabInteract;
        public bool ShootHeld => !GrabBusy && !GameplaySuppressed && (m_shootAction?.IsPressed() ?? false);
        public bool ShootPressedThisFrame => !GrabBusy && !GameplaySuppressed && (m_shootAction?.WasPressedThisFrame() ?? false);
        public bool DropWeaponPressedThisFrame => !GameplaySuppressed && (Keyboard.current?.qKey.wasPressedThisFrame ?? false);
        public bool DropWeaponHeld => !GameplaySuppressed && (Keyboard.current?.qKey.isPressed ?? false);
        public bool DropWeaponReleasedThisFrame => !GameplaySuppressed && (Keyboard.current?.qKey.wasReleasedThisFrame ?? false);
        public bool CanReleaseCarriedItem => isActiveAndEnabled && !GameplaySuppressed && Time.timeScale > 0f;
        public bool ReloadPressedThisFrame => !GameplaySuppressed && (m_reloadAction?.WasPressedThisFrame() ?? false);
        public int HotbarSelectionPressedThisFrame
        {
            get
            {
                if (GameplaySuppressed) return -1;
                if (m_pistolAction?.WasPressedThisFrame() ?? false) return 0;
                if (m_assaultRifleAction?.WasPressedThisFrame() ?? false) return 1;
                if (m_shotgunAction?.WasPressedThisFrame() ?? false) return 2;
                if (Keyboard.current?.digit4Key.wasPressedThisFrame ?? false) return 3;
                if (Keyboard.current?.digit5Key.wasPressedThisFrame ?? false) return 4;
                return -1;
            }
        }
        // Read once by the owning weapon controller; scroll deltas reset every input update.
        public int HotbarScrollDirection
        {
            get
            {
                if (!isActiveAndEnabled || GameplaySuppressed || Time.timeScale <= 0f ||
                    Cursor.lockState != CursorLockMode.Locked) return 0;
                var ui = UnityEngine.EventSystems.EventSystem.current;
                if (ui != null && (ui.IsPointerOverGameObject() || ui.currentSelectedGameObject != null)) return 0;
                float scroll = Mouse.current?.scroll.ReadValue().y ?? 0f;
                int direction = scroll > 0f ? -1 : scroll < 0f ? 1 : 0;
                return m_invertHotbarScroll ^ CouchGuys.UI.GameSettings.Enabled(CouchGuys.UI.SettingKey.ReverseScroll) ? -direction : direction;
            }
        }
        public int WeaponSelectionPressedThisFrame => HotbarSelectionPressedThisFrame < 3
            ? HotbarSelectionPressedThisFrame
            : -1;
        public bool TeleportToDeliveryPressedThisFrame =>
            !GameplaySuppressed && (m_teleportToDeliveryAction?.WasPressedThisFrame() ?? false);
        public bool TestResourcesPressedThisFrame =>
            !GameplaySuppressed && CouchGuys.Networking.NetworkPlayerOwnership.LocalPlayer != null &&
            CouchGuys.Networking.NetworkPlayerOwnership.LocalPlayer.CanUseDebugFeatures &&
            (Keyboard.current?.lKey.wasPressedThisFrame ?? false);
        public bool CanNavigateDeliveries => isActiveAndEnabled && !MenuBlocked && !m_emoteWheelOpen;
        public bool CanShowMap => isActiveAndEnabled && !GameplaySuppressed;
        public void SetGameplaySuppressed(bool suppressed)
        {
            m_gameplaySuppressed = suppressed;
        }

        public void SetScriptedRideActive(bool active)
        {
            m_scriptedRide = active;
            m_gameplaySuppressed = active;
        }

        private void Awake()
        {
            m_carrier = GetComponent<Player.PlayerCouchCarrier>();
            if (m_inputActions != null)
            {
                // Each network player needs an independent action-map instance. Disabling a
                // remote player's reader must never disable the local owner's shared asset.
                m_runtimeInputActions = Instantiate(m_inputActions);
                m_inputActions = m_runtimeInputActions;
            }

            CacheActions();
        }

        private void OnEnable()
        {
            CacheActions();
            m_playerMap?.Enable();
        }

        private void OnDisable()
        {
            m_playerMap?.Disable();
        }

        private void OnDestroy()
        {
            if (m_runtimeInputActions != null)
            {
                Destroy(m_runtimeInputActions);
            }
        }

        private void CacheActions()
        {
            if (m_inputActions == null || m_playerMap != null)
            {
                return;
            }

            m_playerMap = m_inputActions.FindActionMap(PlayerMapName, true);
            m_moveAction = m_playerMap.FindAction("Move", true);
            m_lookAction = m_playerMap.FindAction("Look", true);
            m_jumpAction = m_playerMap.FindAction("Jump", true);
            m_sprintAction = m_playerMap.FindAction("Sprint", true);
            m_interactAction = m_playerMap.FindAction("Interact", true);
            m_shootAction = m_playerMap.FindAction("Shoot", true);
            m_reloadAction = m_playerMap.FindAction("Reload", true);
            m_pistolAction = m_playerMap.FindAction("Equip Pistol", true);
            m_assaultRifleAction = m_playerMap.FindAction("Equip Assault Rifle", true);
            m_shotgunAction = m_playerMap.FindAction("Equip Shotgun", true);
            m_teleportToDeliveryAction = m_playerMap.FindAction("Teleport To Delivery", true);
            m_emoteAction = m_playerMap.FindAction("Emote", true);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (m_inputActions == null)
            {
                return;
            }

            m_inputActions.FindActionMap(PlayerMapName, true);
        }
#endif
    }
}
