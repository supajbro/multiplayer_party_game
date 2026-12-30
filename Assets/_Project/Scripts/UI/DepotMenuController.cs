using System;
using System.Collections;
using System.Collections.Generic;
using CouchGuys.Networking;
using CouchGuys.Player;
using FishNet;
using Steamworks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.UI;

namespace CouchGuys.UI
{
    /// <summary>Switches saved prefab pages and applies state. Never constructs a UI hierarchy.</summary>
    [DisallowMultipleComponent]
    public sealed class DepotMenuController : MonoBehaviour
    {
        [Header("Saved pages")]
        [SerializeField] private DepotLogoIntro m_introPrefab;
        private DepotLogoIntro m_intro;
        public DepotMenuPage EnterPage;
        public DepotMenuPage HomePage;
        public DepotMenuPage HostPage;
        public DepotMenuPage JoinPage;
        public DepotMenuPage LobbyPage;
        public DepotMenuPage CustomisePage;
        public DepotMenuPage SettingsPage;
        [Header("Shared chrome")]
        public RectTransform Logo;
        public Vector2 HomeLogoPosition = new Vector2(96, -56);
        public Vector2 HomeLogoSize = new Vector2(370, 196);
        public TMP_Text ScreenTitle;
        public TMP_Text HintLabel;
        public TMP_Text InputPrompts;
        public TMP_Text ConnectionLabel;
        public TMP_Text EnterPrompt;
        public Color ConnectionTextColor = new Color32(255, 243, 216, 255);
        public Color ErrorTextColor = new Color32(255, 130, 117, 255);
        public Button SettingsButton;
        public Button HostButton;
        public Button JoinButton;
        public Button CustomiseButton;
        public Button ExitGameButton;
        [Header("Host")]
        public Button PublicButton;
        public Button FriendsButton;
        public Button[] PlayerLimitButtons;
        public TMP_Text VisibilityDescription;
        public Button CreateButton;
        public TMP_Text CreateLabel;
        public Button HostBack;
        [Header("Host presentation")]
        public TMP_Text HostTitle;
        public TMP_Text HostCharacterName;
        public RectTransform HostShowcaseAnchor;
        [Min(.1f)] public float HostShowcaseScale = 1f;
        [Min(1f)] public float HostShowcaseDepth = 16f;
        public Vector3 HostShowcaseEulerOffset;
        [Range(.1f, 1f)] public float HostRingScale = 1f;
        public Vector2 HostLogoPosition = new Vector2(24, 0);
        public Vector2 HostLogoSize = new Vector2(360, 191);
        public string HostHint = "Set up your next delivery shift.";
        [Header("Browser")]
        public Transform BrowserRows;
        public ScrollRect BrowserScroll;
        public DepotLobbyRow RowPrefab;
        public TMP_Text BrowserMessage;
        public Button RefreshButton;
        public Button BrowserHostButton;
        public Button JoinBack;
        [Header("Join presentation")]
        public TMP_Text JoinTitle;
        public TMP_Text JoinCharacterName;
        public TMP_Text BrowserCount;
        public TMP_Text BrowserEmptyTitle;
        public GameObject BrowserColumnHeadings;
        public GameObject BrowserEmptyPanel;
        public RectTransform JoinShowcaseAnchor;
        [Min(.1f)] public float JoinShowcaseScale = 1.95f;
        [Tooltip("Per-character preview scale multipliers, in PlayerCharacters order. Wider robots need additional clearance.")]
        public float[] JoinCharacterScales = Array.Empty<float>();
        [Min(1f)] public float JoinShowcaseDepth = 16f;
        public Vector3 JoinShowcaseEulerOffset = new Vector3(0,8,0);
        [Range(.1f,1f)] public float JoinRingScale = .65f;
        public Vector2 JoinLogoPosition = Vector2.zero;
        public Vector2 JoinLogoSize = new Vector2(180,96);
        public Material JoinRingMaterial;
        [Header("Crew lobby")]
        public TMP_Text[] CrewNames;
        public TMP_Text CrewCount;
        public TMP_Text LobbyMessage;
        public Button InviteButton;
        public Button StartButton;
        public Button LeaveButton;
        public PartyLobbyView CrewView;
        [Tooltip("Scene instance of the saved ring and robot staging prefab.")]
        public PartyLobbyStage CrewStage;
        [Header("Customise")]
        public TMP_Text CharacterName;
        public TMP_Text CharacterDescription;
        public TMP_Text CharacterIndex;
        public TMP_Text HomeCharacterName;
        public CharacterSelectionView SelectionView;
        [Header("Home showcase")]
        [Tooltip("Saved UI anchor for the solo preview's ring. Follows the canvas at every aspect ratio.")]
        public RectTransform HomeShowcaseAnchor;
        [Min(.1f)] public float HomeShowcaseScale = 1f;
        [Min(1f)] public float HomeShowcaseDepth = 16f;
        public Vector3 HomeShowcaseEulerOffset;
        [Range(.1f, 1f)] public float HomeRingScale = 1f;
        public bool UseRichInputPrompts;
        [Header("Saved input keycaps")]
        public TMP_Text NavigateKeyLabel;
        public TMP_Text ConfirmKeyLabel;
        public TMP_Text BackKeyLabel;
        [Header("Customise controls")]
        public Button PreviousCharacter;
        public Button NextCharacter;
        public Button CustomiseDone;
        [Header("Settings")]
        public Slider VolumeSlider;
        public Toggle ReducedMotionToggle;
        public Button SettingsBack;
        public SharedSettingsMenuView SharedSettingsPrefab;
        private SharedSettingsMenuView m_sharedSettings;
        [Header("Scene bindings (overrides on the scene instance)")]
        public Camera MenuCamera;
        public Transform CharacterAnchor;
        public Transform CharacterStart;
        public Transform CharacterEnd;
        public GameObject OriginalCharacter;
        public PlayerCharacterCatalog Characters;
        public GameObject SteamBootstrapPrefab;
        [Header("Motion and sound")]
        [Min(.01f)] public float PageDuration = .28f;
        public Vector2 PageOffset = new Vector2(-40, 0);
        [Min(.01f)] public float CameraDuration = .55f;
        [Min(.01f)] public float EntranceDuration = .85f;
        public Vector3 CharacterFocusOffset = new Vector3(0, 2.2f, 0);
        [Range(10, 90)] public float CustomiseFieldOfView = 42;
        public float BrowserCharacterOffset = 1.7f;
        [Range(.25f, 1f)] public float BrowserCharacterScale = .72f;
        public AudioSource UiAudio;
        public AudioClip ConfirmClip;
        [Range(0, 1)] public float ConfirmVolume = .3f;

        public bool ReducedMotion => GameSettings.ReducedMotion;
        private static bool s_entered;
        private DepotMenuPage m_page;
        private SteamLobbyController m_lobby;
        private IDisposable m_inputSubscription;
        private bool m_transitioning, m_waiting, m_gamepad;
        [SerializeField] private bool m_public = true;
        [SerializeField, Range(2, 4)] private int m_limit = 4;
        private GameObject m_returnSelection;
        private DepotMenuPage m_settingsReturn;
        private GameObject m_preview;
        private Quaternion m_cameraRotation;
        private float m_cameraFov;
        private Vector3 m_characterScale;
        private Vector2 m_enterLogoPosition, m_enterLogoSize;
        private Vector2 m_defaultPromptPosition;
        private Vector3 m_soloRingScale = Vector3.one;
        private Renderer m_soloRingRenderer;
        private Material m_soloRingMaterial;
        private float m_nextStatus;
        private readonly List<DepotLobbyRow> m_rows = new();
        private Vector2 m_lastBrowserViewportSize;
        private DepotLobbyRow m_lastBrowserSelection;

        // With domain reload disabled, static fields survive exiting Play mode.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEntry() => s_entered = false;

        private void Awake()
        {
            GameLaunchContext.EnterMainMenu();
            if (!s_entered && m_introPrefab != null)
            {
                Logo.gameObject.SetActive(false);
                m_intro = Instantiate(m_introPrefab, transform, false);
            }
            SteamLobbyDebugInterface.IsVisible = false;
            foreach (var page in Pages()) page.gameObject.SetActive(false);
            if (MenuCamera != null) { m_cameraRotation = MenuCamera.transform.rotation; m_cameraFov = MenuCamera.fieldOfView; }
            if (CharacterAnchor != null) m_characterScale = CharacterAnchor.localScale;
            if (CrewStage != null && CrewStage.SoloSelectionRing != null)
            {
                m_soloRingScale = CrewStage.SoloSelectionRing.localScale;
                m_soloRingRenderer = CrewStage.SoloSelectionRing.GetComponent<Renderer>();
                if (m_soloRingRenderer != null) m_soloRingMaterial = m_soloRingRenderer.sharedMaterial;
            }
            m_enterLogoPosition = Logo.anchoredPosition; m_enterLogoSize = Logo.sizeDelta;
            m_defaultPromptPosition = InputPrompts.rectTransform.anchoredPosition;
            VolumeSlider.SetValueWithoutNotify(GameSettings.Get(SettingKey.MasterVolume));
            ReducedMotionToggle.SetIsOnWithoutNotify(GameSettings.ReducedMotion);
            Bind(HostButton, OpenHost); Bind(JoinButton, OpenJoin); Bind(CustomiseButton, OpenCustomise);
            Bind(ExitGameButton, Application.Quit);
            Bind(SettingsButton, OpenSettings); Bind(HostBack, Back); Bind(JoinBack, Back);
            Bind(PublicButton, () => SetVisibility(true)); Bind(FriendsButton, () => SetVisibility(false));
            for (int i = 0; i < PlayerLimitButtons.Length; i++) { int limit = i + 2; Bind(PlayerLimitButtons[i], () => SetLimit(limit)); }
            Bind(CreateButton, CreateLobby); Bind(RefreshButton, Refresh); Bind(BrowserHostButton, OpenHost);
            Bind(InviteButton, () => m_lobby?.InviteFriends()); Bind(StartButton, () =>
            {
                if (m_lobby == null) return;
                if (m_lobby.IsLocalLobbyOwner) m_lobby.StartGame(); else m_lobby.ToggleMenuReady();
            });
            if (CrewView != null)
            {
                Bind(CrewView.ChangeRobot, OpenCustomise);
                foreach (var card in CrewView.Cards) Bind(card.Invite, () => m_lobby?.InviteFriends());
            }
            Bind(LeaveButton, LeaveLobby); Bind(PreviousCharacter, () => SelectCharacter(-1));
            Bind(NextCharacter, () => SelectCharacter(1)); Bind(CustomiseDone, Back); Bind(SettingsBack, CloseSettings);
            if (SelectionView != null)
            {
                Bind(SelectionView.BackButton, Back);
                if (SelectionView.ColourButtons.Length > 0)
                {
                    // Automatic navigation changes its target with the screen aspect ratio.
                    CustomiseDone.navigation = new Navigation
                    {
                        mode = Navigation.Mode.Explicit,
                        selectOnUp = SelectionView.ColourButtons[0],
                        selectOnRight = PreviousCharacter
                    };
                }
                for (int i = 0; i < SelectionView.ColourButtons.Length; i++)
                {
                    var preset = RobotPalette.Swatch(i);
                    Bind(SelectionView.ColourButtons[i], () =>
                    {
                        Characters.SelectColour(preset);
                        RefreshColour();
                        SelectionView.Present(Characters);
                        PublishAppearance();
                    });
                }
                foreach (var choice in SelectionView.Choices)
                {
                    string id = choice.CharacterId;
                    Bind(choice.Button, () => SelectCharacterIndex(Characters.FindIndex(id)));
                }
            }
            VolumeSlider.onValueChanged.AddListener(SetVolume);
            ReducedMotionToggle.onValueChanged.AddListener(SetReducedMotion);
            // Start waits a frame to drain input. Hide the stage and home controls before that first render.
            if (!s_entered) SetChrome(EnterPage);
            SetVisibility(m_public); SetLimit(m_limit); ShowCharacter();
            if (s_entered && CharacterAnchor != null) CharacterAnchor.gameObject.SetActive(true);
            if (CharacterAnchor != null && CharacterEnd != null)
                CharacterAnchor.SetPositionAndRotation(CharacterEnd.position, CharacterEnd.rotation);
        }

        private IEnumerator Start()
        {
            yield return null; // Consume the input that loaded the scene.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--wheelie-validation") < 0 &&
                InstanceFinder.NetworkManager == null && SteamBootstrapPrefab != null) Instantiate(SteamBootstrapPrefab);
            m_inputSubscription = InputSystem.onAnyButtonPress.Call(control =>
            {
                m_gamepad = control.device is Gamepad;
                UpdatePrompts();
                if (m_waiting) Begin();
            });
            if (s_entered) { SetLogo(1); ShowImmediate(HomePage); }
            else
            {
                ShowImmediate(EnterPage); m_waiting = true;
                if (CharacterAnchor != null) CharacterAnchor.gameObject.SetActive(false);
            }
            UpdatePrompts();
            StartCoroutine(BindLobby());
            if (m_intro != null)
            {
                EnterPage.Group.alpha = 0f;
                yield return m_intro.Play(ReducedMotion);
            }
        }

        private IEnumerable<DepotMenuPage> Pages()
        {
            yield return EnterPage; yield return HomePage; yield return HostPage; yield return JoinPage;
            yield return LobbyPage; yield return CustomisePage; yield return SettingsPage;
        }

        private IEnumerator BindLobby()
        {
            while (m_lobby == null) { m_lobby = FindFirstObjectByType<SteamLobbyController>(); yield return null; }
            m_lobby.StateChanged += LobbyChanged;
            m_lobby.LobbiesChanged += RebuildBrowser;
            LobbyChanged();
        }

        private void Bind(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button == null) return;
            // The project's saved UIButtonAudio service supplies button clicks globally.
            button.onClick.AddListener(() => { if (!m_transitioning) action(); });
        }
        private void PlayConfirm() { if (UiAudio != null && ConfirmClip != null) UiAudio.PlayOneShot(ConfirmClip, ConfirmVolume * GameSettings.UiGain); }
        public void ShowHint(string text)
        {
            if (m_page == HostPage && HostTitle != null) { HintLabel.text = HostHint; return; }
            if (!string.IsNullOrWhiteSpace(text)) HintLabel.text = text;
        }

        public void Begin()
        {
            if (!m_waiting || m_transitioning || (m_intro != null && !m_intro.Ready)) return;
            m_waiting = false; s_entered = true; PlayConfirm();
            StartCoroutine(Enter());
        }

        private IEnumerator Enter()
        {
            m_transitioning = true;
            EnterPage.Group.interactable = false; EnterPage.Group.blocksRaycasts = false;
            HomePage.gameObject.SetActive(true); HomePage.Group.interactable = false; HomePage.Group.blocksRaycasts = false;
            SetChrome(HomePage);
            if (CharacterAnchor != null) CharacterAnchor.gameObject.SetActive(true);
            var animator = CharacterAnchor != null ? CharacterAnchor.GetComponentInChildren<Animator>() : null;
            if (animator != null && !ReducedMotion && animator.HasState(0, Animator.StringToHash("Walk"))) animator.Play("Walk");
            var homeLogo = Logo.GetComponent<CanvasRenderer>();
            if (m_intro != null)
            {
                homeLogo.SetAlpha(0f);
                Logo.gameObject.SetActive(true);
            }
            float duration = ReducedMotion ? .12f : EntranceDuration;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                float p = Mathf.SmoothStep(0, 1, t / duration);
                if (m_intro != null)
                {
                    m_intro.FadeOut(Mathf.Clamp01(p * 2f));
                    homeLogo.SetAlpha(Mathf.Clamp01(p * 2f - 1f));
                }
                SetLogo(p); EnterPage.Group.alpha = m_intro != null ? 0f : 1 - p; HomePage.Group.alpha = p;
                if (CharacterAnchor != null && CharacterStart != null && CharacterEnd != null)
                {
                    CharacterAnchor.position = Vector3.Lerp(ReducedMotion ? CharacterPosition(HomePage) : CharacterStart.position, CharacterPosition(HomePage), p);
                    CharacterAnchor.rotation = Quaternion.Slerp(CharacterStart.rotation, CharacterRotation(HomePage), ReducedMotion ? 1 : p);
                    CharacterAnchor.localScale = Vector3.Lerp(m_characterScale, CharacterScale(HomePage), p);
                }
                yield return null;
            }
            if (CharacterAnchor != null && CharacterEnd != null) CharacterAnchor.SetPositionAndRotation(CharacterPosition(HomePage), CharacterRotation(HomePage));
            if (animator != null && animator.HasState(0, Animator.StringToHash("Idle"))) animator.CrossFadeInFixedTime("Idle", .15f);
            if (m_intro != null)
            {
                homeLogo.SetAlpha(1f);
                Destroy(m_intro.gameObject);
            }
            SetLogo(1); EnterPage.gameObject.SetActive(false);
            yield return null; // The enter press cannot also activate Host.
            m_transitioning = false; ShowImmediate(HomePage);
        }

        private void SetLogo(float p) { Logo.anchoredPosition = Vector2.Lerp(m_enterLogoPosition, HomeLogoPosition, p); Logo.sizeDelta = Vector2.Lerp(m_enterLogoSize, HomeLogoSize, p); }
        private void Update()
        {
            if (SharedSettingsMenuView.IsOpen) return;
            if (m_page == null) return;
            if (!m_transitioning && !m_waiting && !LoadingScreenController.BlocksGameplayInput &&
                ((Keyboard.current?.escapeKey.wasPressedThisFrame ?? false) || (Gamepad.current?.buttonEast.wasPressedThisFrame ?? false))) Back();
            if (Time.unscaledTime < m_nextStatus) return;
            m_nextStatus = Time.unscaledTime + .25f;
            UpdateServiceState();
            if (!m_transitioning && !m_waiting && m_lobby != null && m_lobby.IsInLobby && m_page != LobbyPage && m_page != SettingsPage && m_page != CustomisePage)
                Navigate(LobbyPage);
        }

        private void RememberSelection()
        {
            if (m_page == HomePage) m_returnSelection = EventSystem.current?.currentSelectedGameObject;
        }
        private void LateUpdate()
        {
            if (m_page == LobbyPage && CrewStage != null && CrewView != null) CrewStage.AlignWithCards(MenuCamera, CrewView);
            if (m_page == JoinPage && BrowserScroll != null)
            {
                var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
                var row = selected != null ? selected.GetComponentInParent<DepotLobbyRow>() : null;
                var size = BrowserScroll.viewport.rect.size;
                if (row != null && (row != m_lastBrowserSelection || size != m_lastBrowserViewportSize))
                    EnsureRowVisible(row.JoinButton.GetComponent<DepotMenuButton>());
                m_lastBrowserSelection = row;
                m_lastBrowserViewportSize = size;
            }
            if (!m_transitioning && CharacterAnchor != null && ShowcaseAnchor(m_page) != null)
            {
                CharacterAnchor.SetPositionAndRotation(CharacterPosition(m_page), CharacterRotation(m_page));
                CharacterAnchor.localScale = CharacterScale(m_page);
            }
        }
        public void OpenHost() { RememberSelection(); Navigate(HostPage); }
        public void OpenJoin() { RememberSelection(); Navigate(JoinPage); Refresh(); }
        public void OpenCustomise() { RememberSelection(); Navigate(CustomisePage); }
        public void OpenSettings()
        {
            if (m_page != HomePage) return;
            if (SharedSettingsPrefab == null) { Debug.LogError("Shared settings prefab is not assigned.", this); return; }
            if (m_sharedSettings == null)
            {
                m_sharedSettings = Instantiate(SharedSettingsPrefab, transform);
                // Keep the depot input module processing the same pointer and navigation actions across the modal.
                var menuEvents = GetComponentInChildren<EventSystem>();
                if (menuEvents != null)
                {
                    m_sharedSettings.MenuEvents.gameObject.SetActive(false);
                    m_sharedSettings.MenuEvents = menuEvents;
                }
            }
            m_sharedSettings.Open(SettingsButton.gameObject);
        }
        public void CloseSettings() { PlayerPrefs.Save(); Navigate(m_settingsReturn != null ? m_settingsReturn : HomePage, m_returnSelection); }
        public void Back()
        {
            if (SharedSettingsMenuView.BlocksBackThisFrame || m_transitioning || m_waiting || LoadingScreenController.BlocksGameplayInput) return;
            if (m_page == SettingsPage) { CloseSettings(); return; }
            if (m_page == CustomisePage && m_lobby != null && m_lobby.IsInLobby) { Navigate(LobbyPage); return; }
            if (m_page == LobbyPage) { LeaveLobby(); return; }
            if (m_lobby != null && m_lobby.IsLobbyOperationPending) return;
            if (m_page != HomePage) Navigate(HomePage, m_returnSelection);
        }

        private void Navigate(DepotMenuPage page, GameObject selection = null)
        {
            if (m_transitioning || page == null || page == m_page) return;
            StartCoroutine(ChangePage(page, selection));
        }
        private IEnumerator ChangePage(DepotMenuPage next, GameObject selection)
        {
            m_transitioning = true;
            EventSystem.current?.SetSelectedGameObject(null);
            DepotMenuPage previous = m_page;
            previous.Group.interactable = false; previous.Group.blocksRaycasts = false;
            next.gameObject.SetActive(true); next.Group.alpha = 0;
            next.Group.interactable = false; next.Group.blocksRaycasts = false;
            Vector2 logoPositionStart = Logo.anchoredPosition, logoSizeStart = Logo.sizeDelta;
            SetChrome(next);
            Vector2 logoPositionEnd = Logo.anchoredPosition, logoSizeEnd = Logo.sizeDelta;
            bool cameraMove = SelectionView == null && (previous == CustomisePage || next == CustomisePage);
            Quaternion startRotation = MenuCamera != null ? MenuCamera.transform.rotation : Quaternion.identity;
            float startFov = MenuCamera != null ? MenuCamera.fieldOfView : 58;
            Vector3 characterStart = CharacterAnchor != null ? CharacterAnchor.position : Vector3.zero;
            Vector3 scaleStart = CharacterAnchor != null ? CharacterAnchor.localScale : Vector3.one;
            Quaternion endRotation = next == CustomisePage && MenuCamera != null && CharacterAnchor != null
                ? Quaternion.LookRotation(CharacterPosition(next) + CharacterFocusOffset - MenuCamera.transform.position, Vector3.up) : m_cameraRotation;
            Quaternion characterRotationStart = CharacterAnchor != null ? CharacterAnchor.rotation : Quaternion.identity;
            float duration = ReducedMotion ? .12f : cameraMove ? CameraDuration : PageDuration;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                float p = Mathf.SmoothStep(0, 1, t / duration);
                Logo.anchoredPosition = Vector2.Lerp(logoPositionStart, logoPositionEnd, p);
                Logo.sizeDelta = Vector2.Lerp(logoSizeStart, logoSizeEnd, p);
                previous.Group.alpha = 1 - p; next.Group.alpha = p;
                ((RectTransform)next.transform).anchoredPosition = ReducedMotion ? Vector2.zero : PageOffset * (1 - p);
                if (CharacterAnchor != null && CharacterEnd != null)
                {
                    CharacterAnchor.position = Vector3.Lerp(characterStart, CharacterPosition(next), ReducedMotion ? 1 : p);
                    CharacterAnchor.localScale = Vector3.Lerp(scaleStart, CharacterScale(next), ReducedMotion ? 1 : p);
                    CharacterAnchor.rotation = Quaternion.Slerp(characterRotationStart, CharacterRotation(next), ReducedMotion ? 1 : p);
                }
                if (cameraMove && MenuCamera != null)
                {
                    MenuCamera.transform.rotation = Quaternion.Slerp(startRotation, endRotation, ReducedMotion ? 1 : p);
                    MenuCamera.fieldOfView = Mathf.Lerp(startFov, next == CustomisePage ? CustomiseFieldOfView : m_cameraFov, ReducedMotion ? 1 : p);
                }
                yield return null;
            }
            if (cameraMove && MenuCamera != null) { MenuCamera.transform.rotation = endRotation; MenuCamera.fieldOfView = next == CustomisePage ? CustomiseFieldOfView : m_cameraFov; }
            previous.gameObject.SetActive(false);
            ((RectTransform)previous.transform).anchoredPosition = Vector2.zero;
            m_transitioning = false; ShowImmediate(next, selection);
        }
        private void ShowImmediate(DepotMenuPage page, GameObject selection = null)
        {
            m_page = page; page.gameObject.SetActive(true); page.Group.alpha = 1;
            ((RectTransform)page.transform).anchoredPosition = Vector2.zero;
            page.Group.interactable = true; page.Group.blocksRaycasts = true;
            SetChrome(page);
            if (CharacterAnchor != null && CharacterEnd != null)
            {
                CharacterAnchor.SetPositionAndRotation(CharacterPosition(page), CharacterRotation(page));
                CharacterAnchor.localScale = CharacterScale(page);
            }
            UpdateServiceState();
            if (page == JoinPage && selection == null)
                foreach (var row in m_rows)
                    if (row.JoinButton.IsInteractable()) { selection = row.JoinButton.gameObject; break; }
            var target = selection != null ? selection : page.FirstSelected != null ? page.FirstSelected.gameObject : null;
            if (target != null && target.activeInHierarchy && target.GetComponent<Selectable>().IsInteractable()) EventSystem.current?.SetSelectedGameObject(target);
            else
            {
                EventSystem.current?.SetSelectedGameObject(null);
                foreach (var candidate in page.GetComponentsInChildren<Selectable>())
                    if (candidate.IsInteractable()) { EventSystem.current?.SetSelectedGameObject(candidate.gameObject); break; }
            }
        }
        private void SetChrome(DepotMenuPage page)
        {
            bool crew = page == LobbyPage;
            if (CrewStage != null) CrewStage.SetLobbyVisible(crew);
            if (CharacterAnchor != null) CharacterAnchor.gameObject.SetActive(!crew && page != EnterPage);
            if (CrewStage != null && CrewStage.SoloRing != null) CrewStage.SoloRing.SetActive(!crew && page != EnterPage);
            if (CrewStage != null && CrewStage.SoloSelectionRing != null)
                CrewStage.SoloSelectionRing.localScale = m_soloRingScale * (page == HomePage ? HomeRingScale : page == HostPage ? HostRingScale : page == JoinPage && JoinTitle != null ? JoinRingScale : 1f);
            if (page == CustomisePage && SelectionView != null && CrewStage != null && CrewStage.SoloSelectionRing != null)
                CrewStage.SoloSelectionRing.localScale = m_soloRingScale * SelectionView.RingScale;
            if (m_soloRingRenderer != null)
                m_soloRingRenderer.sharedMaterial = page == JoinPage && JoinRingMaterial != null ? JoinRingMaterial : m_soloRingMaterial;
            if (page == CustomisePage && SelectionView != null && SelectionView.RingMaterial != null && m_soloRingRenderer != null)
                m_soloRingRenderer.sharedMaterial = SelectionView.RingMaterial;
            if (page != EnterPage)
            {
                Logo.anchoredPosition = page == HostPage && HostTitle != null ? HostLogoPosition : HomeLogoPosition;
                Logo.sizeDelta = page == HostPage && HostTitle != null ? HostLogoSize : HomeLogoSize;
                if (crew && CrewView != null && CrewView.Title != null)
                {
                    Logo.anchoredPosition = CrewView.LogoPosition;
                    Logo.sizeDelta = CrewView.LogoSize;
                }
                if (page == JoinPage && JoinTitle != null)
                {
                    Logo.anchoredPosition = JoinLogoPosition;
                    Logo.sizeDelta = JoinLogoSize;
                }
                if (page == CustomisePage && SelectionView != null)
                {
                    Logo.anchoredPosition = SelectionView.LogoPosition;
                    Logo.sizeDelta = SelectionView.LogoSize;
                }
            }
            ScreenTitle.text = page == HomePage || page == EnterPage ? "" : page == HostPage ? (HostTitle == null ? "HOST GAME" : "") : page == JoinPage ? (JoinTitle != null ? "" : "JOIN GAME") :
                page == LobbyPage ? (CrewView != null && CrewView.Title != null ? "" : "YOUR CREW") : page == CustomisePage ? (SelectionView != null ? "" : "CUSTOMISE") : "SETTINGS";
            SettingsButton.gameObject.SetActive(page == HomePage);
            InputPrompts.gameObject.SetActive(false);
            HintLabel.gameObject.SetActive(page != EnterPage && !crew && !(page == JoinPage && JoinTitle != null));
            ConnectionLabel.gameObject.SetActive(!crew && (page != EnterPage || m_intro == null));
            if(page == CustomisePage && SelectionView != null) { HintLabel.gameObject.SetActive(false); ConnectionLabel.gameObject.SetActive(false); }
            InputPrompts.rectTransform.anchoredPosition = crew && CrewView != null && CrewView.Title != null ? CrewView.PromptPosition : m_defaultPromptPosition;
            if(page == CustomisePage && SelectionView != null) InputPrompts.rectTransform.anchoredPosition = SelectionView.PromptPosition;
            HintLabel.text = page == EnterPage ? "Clock in. Team up. Move couches." : page == HomePage ? "Get your crew together. There are couches to move." : page == HostPage ? HostHint :
                page == JoinPage ? "Find a public game, or join a friend through Steam." : page == LobbyPage ? "Your next delivery starts here." :
                page == CustomisePage ? "Choose your character. Changes save automatically." : "Make yourself comfortable.";
            UpdatePrompts();
        }
        private RectTransform ShowcaseAnchor(DepotMenuPage page) => page == HomePage ? HomeShowcaseAnchor : page == HostPage ? HostShowcaseAnchor : page == JoinPage ? JoinShowcaseAnchor : page == CustomisePage && SelectionView != null ? SelectionView.PreviewAnchor : null;
        private Vector3 CharacterPosition(DepotMenuPage page)
        {
            var anchor = ShowcaseAnchor(page);
            if (anchor != null && MenuCamera != null)
            {
                var canvas = anchor.GetComponentInParent<Canvas>();
                var uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                var screen = RectTransformUtility.WorldToScreenPoint(uiCamera, anchor.position);
                return MenuCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, page == HostPage ? HostShowcaseDepth : page == JoinPage ? JoinShowcaseDepth : page == CustomisePage && SelectionView != null ? SelectionView.PreviewDepth : HomeShowcaseDepth));
            }
            return CharacterEnd.position + ((page == JoinPage || page == LobbyPage) ? m_cameraRotation * Vector3.right * BrowserCharacterOffset : Vector3.zero);
        }
        private Quaternion CharacterRotation(DepotMenuPage page) => CharacterEnd.rotation *
            (page == HomePage ? Quaternion.Euler(HomeShowcaseEulerOffset) : page == HostPage ? Quaternion.Euler(HostShowcaseEulerOffset) : page == JoinPage ? Quaternion.Euler(JoinShowcaseEulerOffset) : page == CustomisePage && SelectionView != null ? Quaternion.Euler(SelectionView.PreviewEuler) : Quaternion.identity);
        private Vector3 CharacterScale(DepotMenuPage page)
        {
            var anchor = ShowcaseAnchor(page);
            if (anchor != null && MenuCamera != null)
            {
                var canvas = anchor.GetComponentInParent<Canvas>();
                float joinScale = JoinShowcaseScale;
                if (page == JoinPage && Characters != null && JoinCharacterScales != null && Characters.SelectedIndex >= 0 && Characters.SelectedIndex < JoinCharacterScales.Length)
                    joinScale *= Mathf.Max(.1f, JoinCharacterScales[Characters.SelectedIndex]);
                if (page == CustomisePage && SelectionView != null)
                    return m_characterScale * (SelectionView.ScaleFor(Characters.SelectedIndex) * canvas.scaleFactor * 1080f / Mathf.Max(1, MenuCamera.pixelHeight));
                return m_characterScale * ((page == HostPage ? HostShowcaseScale : page == JoinPage ? joinScale : HomeShowcaseScale) * canvas.scaleFactor * 1080f / Mathf.Max(1, MenuCamera.pixelHeight));
            }
            return m_characterScale * ((page == JoinPage || page == LobbyPage) ? BrowserCharacterScale : 1f);
        }
        private void UpdatePrompts()
        {
            EnterPrompt.text = m_gamepad ? "Press any button" : "Press any key or click to start";
            if (m_intro != null) m_intro.SetPrompt(EnterPrompt.text);
            string confirm = Gamepad.current?.buttonSouth.shortDisplayName ?? "A";
            string back = Gamepad.current?.buttonEast.shortDisplayName ?? "B";
            // Generic gamepads expose long control names rather than compact button legends.
            if (string.IsNullOrWhiteSpace(confirm) || confirm.Length > 6) confirm = "A";
            if (string.IsNullOrWhiteSpace(back) || back.Length > 6) back = "B";
            if (NavigateKeyLabel != null && ConfirmKeyLabel != null && BackKeyLabel != null)
            {
                InputPrompts.text = string.Empty;
                NavigateKeyLabel.text = m_gamepad ? "D-pad" : "\u2191 \u2193 \u2190 \u2192";
                ConfirmKeyLabel.text = m_gamepad ? confirm : "Enter";
                BackKeyLabel.text = m_gamepad ? back : "Esc";
                return;
            }
            InputPrompts.text = m_gamepad ? $"D-pad  Navigate     {confirm}  Confirm     {back}  Back" : "Arrow keys  Navigate     Enter  Confirm     Esc  Back";
            if (UseRichInputPrompts)
                InputPrompts.text = m_gamepad
                    ? $"<mark=#FFF3D820> D-pad </mark>  Navigate     <mark=#FFF3D820> {confirm} </mark>  Confirm     <mark=#FFF3D820> {back} </mark>  Back"
                    : "<mark=#FFF3D820> \u2191 \u2193 \u2190 \u2192 </mark>  Navigate     <mark=#FFF3D820> Enter </mark>  Confirm     <mark=#FFF3D820> Esc </mark>  Back";
        }

        public void SetVisibility(bool isPublic)
        {
            m_public = isPublic;
            PublicButton.GetComponent<DepotMenuButton>().SetChosen(isPublic);
            FriendsButton.GetComponent<DepotMenuButton>().SetChosen(!isPublic);
            VisibilityDescription.text = isPublic ? "Anyone can find your game in the public browser." : "Friends can find your game through Steam and accept invitations.";
        }
        public void SetLimit(int value)
        {
            m_limit = Mathf.Clamp(value, 2, 4);
            for (int i = 0; i < PlayerLimitButtons.Length; i++) PlayerLimitButtons[i].GetComponent<DepotMenuButton>().SetChosen(i + 2 == m_limit);
            if (CreateButton != null && CreateButton.navigation.mode == Navigation.Mode.Explicit)
            {
                var navigation = CreateButton.navigation;
                navigation.selectOnUp = PlayerLimitButtons[m_limit - 2];
                CreateButton.navigation = navigation;
            }
        }
        public void CreateLobby()
        {
            if (m_lobby == null || m_lobby.IsLobbyOperationPending) return;
            m_lobby.HostLobby(m_public, m_limit); UpdateServiceState();
        }
        public void Refresh()
        {
            if (m_lobby == null || m_lobby.IsLobbyOperationPending || m_lobby.IsSearchingLobbies) return;
            m_lobby.RefreshLobbies(); UpdateServiceState();
        }
        public void LeaveLobby()
        {
            if (m_lobby != null && m_lobby.IsGameLoading) return;
            m_lobby?.LeaveLobby(); Navigate(HomePage, m_returnSelection);
        }
        private void LobbyChanged() { UpdateServiceState(); }
        private void UpdateServiceState()
        {
            bool ready = m_lobby != null && m_lobby.IsSteamReady;
            bool busy = m_lobby != null && m_lobby.IsLobbyOperationPending;
            bool searching = m_lobby != null && m_lobby.IsSearchingLobbies;
            ConnectionLabel.color = m_lobby != null && m_lobby.HasStatusError ? ErrorTextColor : ConnectionTextColor;
            ConnectionLabel.text = m_lobby == null ? "Connecting to Steam..." : m_lobby.HasStatusError ? m_lobby.Status : !ready ? m_lobby.Status :
                busy ? m_lobby.Status : searching ? "Finding public games..." : m_lobby.IsInLobby ? "Steam connected  /  Crew lobby" : "Steam connected";
            CreateButton.interactable = ready && !busy;
            CreateLabel.text = busy && m_page == HostPage ? "Creating lobby..." : "Create Lobby";
            RefreshButton.interactable = ready && !busy && !searching;
            HostBack.interactable = JoinBack.interactable = !busy;
            PublicButton.interactable = FriendsButton.interactable = !busy;
            foreach (var button in PlayerLimitButtons) button.interactable = !busy;
            UpdateBrowserPresentation(ready, busy, searching, m_lobby != null && m_lobby.HasStatusError ? m_lobby.Status : null);
            if (m_lobby != null && m_lobby.IsInLobby)
            {
                var members = m_lobby.GetCrewMembers();
                int capacity = m_lobby.GetLobbyMemberLimit(m_lobby.CurrentLobby);
                CrewCount.text = $"{members.Count} / {capacity} crew members";
                if (CrewView != null)
                {
                    CrewView.Visibility.text = m_lobby.LobbyVisibility + (CrewView.Title != null ? "  Ã‚Â·" : "");
                    CrewView.Present(members, capacity, Characters, m_lobby.IsGameLoading);
                }
                if (CrewStage != null && m_page == LobbyPage) CrewStage.Present(members, capacity, Characters);
                bool owner = m_lobby.IsLocalLobbyOwner;
                bool allReady = m_lobby.IsCrewMenuReady();
                StartButton.gameObject.SetActive(true);
                StartButton.GetComponent<DepotMenuButton>().Label.text = owner ? "Start Game" : m_lobby.IsLocalMenuReady ? "Unready" : "Ready Up";
                StartButton.interactable = !m_lobby.IsGameLoading && (!owner || m_lobby.IsHosting && allReady);
                LobbyMessage.text = m_lobby.IsGameLoading ? "Loading the neighbourhood..." : owner ? allReady ? "Your crew is ready. Let's move couches." : "Waiting for your crew to ready up." : m_lobby.IsLocalMenuReady ? "You're ready. Waiting for the host." : "Choose your robot, then ready up.";
                InviteButton.interactable = !m_lobby.IsGameLoading && members.Count < capacity;
                LeaveButton.interactable = !m_lobby.IsGameLoading;
                if (CrewView != null) CrewView.PresentActions(owner, m_lobby.IsLocalMenuReady,
                    m_lobby.IsHosting, allReady, m_lobby.IsGameLoading, members.Count < capacity,
                    m_lobby.HasStatusError ? m_lobby.Status : null);
            }
            else if (m_page == LobbyPage && !m_transitioning) Navigate(HomePage, m_returnSelection);
        }
        private void UpdateBrowserPresentation(bool ready, bool busy, bool searching, string error)
        {
            bool empty = m_rows.Count == 0;
            BrowserMessage.gameObject.SetActive(empty);
            BrowserMessage.text = !string.IsNullOrEmpty(error) ? error : !ready ? "Open Steam and restart the game to browse public lobbies." : searching ? "Searching for public crews..." : "Refresh the list, or host a game for your crew.";
            if (BrowserEmptyPanel != null) BrowserEmptyPanel.SetActive(empty);
            if (BrowserColumnHeadings != null) BrowserColumnHeadings.SetActive(!empty);
            if (BrowserEmptyTitle != null) BrowserEmptyTitle.text = !string.IsNullOrEmpty(error) ? "Couldn't browse games." : !ready ? "Steam is unavailable." : searching ? "Finding public games..." : "No public games found.";
            if (BrowserCount != null) BrowserCount.text = !ready ? "Offline" : searching ? "Searching..." : busy ? "Joining..." : $"{m_rows.Count} {(m_rows.Count == 1 ? "game" : "games")} found";
            foreach (var row in m_rows) row.SetAvailable(ready && !busy && !searching);
        }
        private void RebuildBrowser()
        {
            ulong selected = 0;
            var current = EventSystem.current?.currentSelectedGameObject;
            var selectedRow = current != null ? current.GetComponentInParent<DepotLobbyRow>() : null;
            if (selectedRow != null) selected = selectedRow.LobbyId;
            float scroll = BrowserScroll.verticalNormalizedPosition;
            foreach (var row in m_rows) { row.gameObject.SetActive(false); Destroy(row.gameObject); }
            m_rows.Clear();
            if (m_lobby == null) return;
            GameObject restored = null;
            foreach (CSteamID id in m_lobby.DiscoveredLobbies)
            {
                var row = Instantiate(RowPrefab, BrowserRows, false);
                row.gameObject.SetActive(true);
                row.Bind(id.m_SteamID, m_lobby.GetLobbyHostName(id), m_lobby.GetLobbyMemberCount(id), m_lobby.GetLobbyMemberLimit(id), false,
                    () => { if (!m_transitioning && !m_lobby.IsLobbyOperationPending) { m_lobby.JoinLobby(id); UpdateServiceState(); } });
                m_rows.Add(row);
                if (id.m_SteamID == selected && row.JoinButton.interactable) restored = row.JoinButton.gameObject;
            }
            Canvas.ForceUpdateCanvases(); BrowserScroll.verticalNormalizedPosition = scroll;
            UpdateServiceState();
            if (m_page == JoinPage && !m_transitioning && selected != 0) EventSystem.current?.SetSelectedGameObject(restored != null ? restored : RefreshButton.gameObject);
        }
        public void EnsureRowVisible(DepotMenuButton button)
        {
            if (m_page != JoinPage || button.GetComponentInParent<DepotLobbyRow>() == null) return;
            Canvas.ForceUpdateCanvases();
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(BrowserScroll.viewport, button.GetComponentInParent<DepotLobbyRow>().transform);
            Rect viewport = BrowserScroll.viewport.rect;
            float offset = bounds.max.y > viewport.yMax ? viewport.yMax - bounds.max.y : bounds.min.y < viewport.yMin ? viewport.yMin - bounds.min.y : 0;
            if (Mathf.Abs(offset) > .01f)
            {
                BrowserScroll.StopMovement();
                BrowserScroll.content.anchoredPosition += new Vector2(0, offset);
            }
        }
        public void SelectCharacter(int direction)
        {
            if (Characters == null || Characters.Count < 2) return;
            SelectCharacterIndex(Characters.SelectedIndex + direction);
        }
        public void SelectCharacterIndex(int index)
        {
            if (Characters == null || Characters.Count == 0) return;
            Characters.Select(index); ShowCharacter();
            PublishAppearance();
        }

        private void PublishAppearance() =>
            m_lobby?.PublishMenuCharacter(Characters[Characters.SelectedIndex].Id, (byte)Characters.SelectedColour);

        private void RefreshColour()
        {
            var model = CrewStage != null && CrewStage.SoloRobots.Length == Characters.Count
                ? CrewStage.SoloRobots[Characters.SelectedIndex]
                : Characters.SelectedIndex == 0 ? OriginalCharacter : m_preview;
            RobotPalette.Apply(model, Characters.SelectedColour);
        }
        private void ShowCharacter()
        {
            if (Characters == null || Characters.Count == 0) return;
            if (m_preview != null) { m_preview.SetActive(false); Destroy(m_preview); }
            var character = Characters[Characters.SelectedIndex];
            if (CrewStage != null && CrewStage.SoloRobots.Length == Characters.Count)
            {
                for (int i = 0; i < CrewStage.SoloRobots.Length; i++) CrewStage.SoloRobots[i].SetActive(i == Characters.SelectedIndex);
            }
            else
            {
                if (OriginalCharacter != null) OriginalCharacter.SetActive(Characters.SelectedIndex == 0);
                if (Characters.SelectedIndex != 0 && character.MenuVisualPrefab != null && CharacterAnchor != null)
                    m_preview = Instantiate(character.MenuVisualPrefab, CharacterAnchor, false);
            }
            RefreshColour();
            string name = string.IsNullOrWhiteSpace(character.DisplayName) ? character.Id : character.DisplayName;
            CharacterName.text = HomeCharacterName.text = name;
            if (HostCharacterName != null) HostCharacterName.text = name;
            if (JoinCharacterName != null) JoinCharacterName.text = name;
            if (SelectionView != null) SelectionView.Present(Characters);
            CharacterDescription.text = character.Description;
            CharacterIndex.text = $"{Characters.SelectedIndex + 1} of {Characters.Count}";
            PreviousCharacter.interactable = NextCharacter.interactable = Characters.Count > 1;
        }
        private void SetVolume(float value) { var data = GameSettings.Saved; data[SettingKey.MasterVolume] = value; GameSettings.Commit(data); }
        private void SetReducedMotion(bool value) { var data = GameSettings.Saved; data[SettingKey.ReducedMotion] = value ? 1 : 0; GameSettings.Commit(data); }
        private void OnDestroy()
        {
            m_inputSubscription?.Dispose(); PlayerPrefs.Save();
            if (m_lobby != null) { m_lobby.StateChanged -= LobbyChanged; m_lobby.LobbiesChanged -= RebuildBrowser; }
        }
    }
}
