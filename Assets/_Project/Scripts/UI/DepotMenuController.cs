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
        [Header("Host")]
        public Button PublicButton;
        public Button FriendsButton;
        public Button[] PlayerLimitButtons;
        public TMP_Text VisibilityDescription;
        public Button CreateButton;
        public TMP_Text CreateLabel;
        public Button HostBack;
        [Header("Browser")]
        public Transform BrowserRows;
        public ScrollRect BrowserScroll;
        public DepotLobbyRow RowPrefab;
        public TMP_Text BrowserMessage;
        public Button RefreshButton;
        public Button BrowserHostButton;
        public Button JoinBack;
        [Header("Crew lobby")]
        public TMP_Text[] CrewNames;
        public TMP_Text CrewCount;
        public TMP_Text LobbyMessage;
        public Button InviteButton;
        public Button StartButton;
        public Button LeaveButton;
        [Header("Customise")]
        public TMP_Text CharacterName;
        public TMP_Text CharacterDescription;
        public TMP_Text CharacterIndex;
        public TMP_Text HomeCharacterName;
        public Button PreviousCharacter;
        public Button NextCharacter;
        public Button CustomiseDone;
        [Header("Settings")]
        public Slider VolumeSlider;
        public Toggle ReducedMotionToggle;
        public Button SettingsBack;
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

        public bool ReducedMotion => ReducedMotionToggle != null && ReducedMotionToggle.isOn;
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
        private float m_nextStatus;
        private readonly List<DepotLobbyRow> m_rows = new();

        private void Awake()
        {
            GameLaunchContext.EnterMainMenu();
            SteamLobbyDebugInterface.IsVisible = false;
            foreach (var page in Pages()) page.gameObject.SetActive(false);
            if (MenuCamera != null) { m_cameraRotation = MenuCamera.transform.rotation; m_cameraFov = MenuCamera.fieldOfView; }
            if (CharacterAnchor != null) m_characterScale = CharacterAnchor.localScale;
            m_enterLogoPosition = Logo.anchoredPosition; m_enterLogoSize = Logo.sizeDelta;
            VolumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat("MainMenu.MasterVolume", 1f));
            AudioListener.volume = VolumeSlider.value;
            ReducedMotionToggle.SetIsOnWithoutNotify(PlayerPrefs.GetInt("MainMenu.ReducedMotion", 0) != 0);
            Bind(HostButton, OpenHost); Bind(JoinButton, OpenJoin); Bind(CustomiseButton, OpenCustomise);
            Bind(SettingsButton, OpenSettings); Bind(HostBack, Back); Bind(JoinBack, Back);
            Bind(PublicButton, () => SetVisibility(true)); Bind(FriendsButton, () => SetVisibility(false));
            for (int i = 0; i < PlayerLimitButtons.Length; i++) { int limit = i + 2; Bind(PlayerLimitButtons[i], () => SetLimit(limit)); }
            Bind(CreateButton, CreateLobby); Bind(RefreshButton, Refresh); Bind(BrowserHostButton, OpenHost);
            Bind(InviteButton, () => m_lobby?.InviteFriends()); Bind(StartButton, () => m_lobby?.StartGame());
            Bind(LeaveButton, LeaveLobby); Bind(PreviousCharacter, () => SelectCharacter(-1));
            Bind(NextCharacter, () => SelectCharacter(1)); Bind(CustomiseDone, Back); Bind(SettingsBack, CloseSettings);
            VolumeSlider.onValueChanged.AddListener(SetVolume);
            ReducedMotionToggle.onValueChanged.AddListener(SetReducedMotion);
            SetVisibility(m_public); SetLimit(m_limit); ShowCharacter();
            if (CharacterAnchor != null) CharacterAnchor.gameObject.SetActive(true);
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
        private void PlayConfirm() { if (UiAudio != null && ConfirmClip != null) UiAudio.PlayOneShot(ConfirmClip, ConfirmVolume); }
        public void ShowHint(string text) { if (!string.IsNullOrWhiteSpace(text)) HintLabel.text = text; }

        public void Begin()
        {
            if (!m_waiting || m_transitioning) return;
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
            float duration = ReducedMotion ? .12f : EntranceDuration;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                float p = Mathf.SmoothStep(0, 1, t / duration);
                SetLogo(p); EnterPage.Group.alpha = 1 - p; HomePage.Group.alpha = p;
                if (CharacterAnchor != null && CharacterStart != null && CharacterEnd != null)
                {
                    CharacterAnchor.position = Vector3.Lerp(ReducedMotion ? CharacterEnd.position : CharacterStart.position, CharacterEnd.position, p);
                    CharacterAnchor.rotation = Quaternion.Slerp(CharacterStart.rotation, CharacterEnd.rotation, ReducedMotion ? 1 : p);
                }
                yield return null;
            }
            if (CharacterAnchor != null && CharacterEnd != null) CharacterAnchor.SetPositionAndRotation(CharacterEnd.position, CharacterEnd.rotation);
            if (animator != null && animator.HasState(0, Animator.StringToHash("Idle"))) animator.CrossFadeInFixedTime("Idle", .15f);
            SetLogo(1); EnterPage.gameObject.SetActive(false);
            yield return null; // The enter press cannot also activate Host.
            m_transitioning = false; ShowImmediate(HomePage);
        }

        private void SetLogo(float p) { Logo.anchoredPosition = Vector2.Lerp(m_enterLogoPosition, HomeLogoPosition, p); Logo.sizeDelta = Vector2.Lerp(m_enterLogoSize, HomeLogoSize, p); }
        private void Update()
        {
            if (m_page == null) return;
            if (!m_transitioning && !m_waiting && !LoadingScreenController.BlocksGameplayInput &&
                ((Keyboard.current?.escapeKey.wasPressedThisFrame ?? false) || (Gamepad.current?.buttonEast.wasPressedThisFrame ?? false))) Back();
            if (Time.unscaledTime < m_nextStatus) return;
            m_nextStatus = Time.unscaledTime + .25f;
            UpdateServiceState();
            if (!m_transitioning && !m_waiting && m_lobby != null && m_lobby.IsInLobby && m_page != LobbyPage && m_page != SettingsPage)
                Navigate(LobbyPage);
        }

        private void RememberSelection()
        {
            if (m_page == HomePage) m_returnSelection = EventSystem.current?.currentSelectedGameObject;
        }
        public void OpenHost() { RememberSelection(); Navigate(HostPage); }
        public void OpenJoin() { RememberSelection(); Navigate(JoinPage); Refresh(); }
        public void OpenCustomise() { RememberSelection(); Navigate(CustomisePage); }
        public void OpenSettings()
        {
            if (m_page != HomePage) return;
            m_settingsReturn = m_page; m_returnSelection = SettingsButton.gameObject; Navigate(SettingsPage);
        }
        public void CloseSettings() { PlayerPrefs.Save(); Navigate(m_settingsReturn != null ? m_settingsReturn : HomePage, m_returnSelection); }
        public void Back()
        {
            if (m_transitioning || m_waiting || LoadingScreenController.BlocksGameplayInput) return;
            if (m_page == SettingsPage) { CloseSettings(); return; }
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
            SetChrome(next);
            bool cameraMove = previous == CustomisePage || next == CustomisePage;
            Quaternion startRotation = MenuCamera != null ? MenuCamera.transform.rotation : Quaternion.identity;
            float startFov = MenuCamera != null ? MenuCamera.fieldOfView : 58;
            Vector3 characterStart = CharacterAnchor != null ? CharacterAnchor.position : Vector3.zero;
            Vector3 scaleStart = CharacterAnchor != null ? CharacterAnchor.localScale : Vector3.one;
            Quaternion endRotation = next == CustomisePage && MenuCamera != null && CharacterAnchor != null
                ? Quaternion.LookRotation(CharacterAnchor.position + CharacterFocusOffset - MenuCamera.transform.position, Vector3.up) : m_cameraRotation;
            float duration = ReducedMotion ? .12f : cameraMove ? CameraDuration : PageDuration;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                float p = Mathf.SmoothStep(0, 1, t / duration);
                previous.Group.alpha = 1 - p; next.Group.alpha = p;
                ((RectTransform)next.transform).anchoredPosition = ReducedMotion ? Vector2.zero : PageOffset * (1 - p);
                if (CharacterAnchor != null && CharacterEnd != null)
                {
                    CharacterAnchor.position = Vector3.Lerp(characterStart, CharacterPosition(next), ReducedMotion ? 1 : p);
                    CharacterAnchor.localScale = Vector3.Lerp(scaleStart, CharacterScale(next), ReducedMotion ? 1 : p);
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
            if (CharacterAnchor != null && CharacterEnd != null) { CharacterAnchor.position = CharacterPosition(page); CharacterAnchor.localScale = CharacterScale(page); }
            UpdateServiceState();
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
            ScreenTitle.text = page == HomePage || page == EnterPage ? "" : page == HostPage ? "HOST GAME" : page == JoinPage ? "JOIN GAME" :
                page == LobbyPage ? "YOUR CREW" : page == CustomisePage ? "CUSTOMISE" : "SETTINGS";
            SettingsButton.gameObject.SetActive(page == HomePage);
            InputPrompts.gameObject.SetActive(page != EnterPage);
            HintLabel.gameObject.SetActive(page != EnterPage);
            HintLabel.text = page == EnterPage ? "Clock in. Team up. Move couches." : page == HomePage ? "Get your crew together. There are couches to move." : page == HostPage ? "Set up your next delivery shift." :
                page == JoinPage ? "Find a public game, or join a friend through Steam." : page == LobbyPage ? "Your next delivery starts here." :
                page == CustomisePage ? "Choose your character. Changes save automatically." : "Make yourself comfortable.";
            UpdatePrompts();
        }
        private Vector3 CharacterPosition(DepotMenuPage page) => CharacterEnd.position +
            ((page == JoinPage || page == LobbyPage) ? m_cameraRotation * Vector3.right * BrowserCharacterOffset : Vector3.zero);
        private Vector3 CharacterScale(DepotMenuPage page) => m_characterScale * ((page == JoinPage || page == LobbyPage) ? BrowserCharacterScale : 1f);
        private void UpdatePrompts()
        {
            EnterPrompt.text = m_gamepad ? "Press any button" : "Press any key or click to start";
            string confirm = Gamepad.current?.buttonSouth.displayName ?? "A";
            string back = Gamepad.current?.buttonEast.displayName ?? "B";
            InputPrompts.text = m_gamepad ? $"D-pad  Navigate     {confirm}  Confirm     {back}  Back" : "Arrow keys  Navigate     Enter  Confirm     Esc  Back";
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
            BrowserMessage.gameObject.SetActive(m_rows.Count == 0);
            BrowserMessage.text = !ready ? "Steam is unavailable. Open Steam and restart the game to browse public lobbies." : searching ? "Finding public games..." :
                "No public games found. Refresh the list or host your own game.";
            foreach (var row in m_rows) row.JoinButton.interactable = ready && !busy && !searching && row.ActionLabel.text != "Full";
            if (m_lobby != null && m_lobby.IsInLobby)
            {
                var names = m_lobby.GetLobbyMemberNames();
                int capacity = m_lobby.GetLobbyMemberLimit(m_lobby.CurrentLobby);
                CrewCount.text = $"{names.Count} / {capacity} crew members";
                for (int i = 0; i < CrewNames.Length; i++) CrewNames[i].text = i < names.Count ? names[i] : i < capacity ? "Waiting for a crew member..." : "Slot unavailable";
                bool owner = m_lobby.IsLocalLobbyOwner;
                StartButton.gameObject.SetActive(owner);
                StartButton.interactable = owner && m_lobby.IsHosting && !m_lobby.IsGameLoading;
                LobbyMessage.text = m_lobby.IsGameLoading ? "Loading the neighbourhood..." : owner ? "Invite your friends, then start when your crew is ready." : "Waiting for the host to start.";
                LeaveButton.interactable = !m_lobby.IsGameLoading;
            }
            else if (m_page == LobbyPage && !m_transitioning) Navigate(HomePage, m_returnSelection);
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
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(BrowserScroll.viewport, button.transform);
            Rect viewport = BrowserScroll.viewport.rect;
            float offset = bounds.max.y > viewport.yMax ? viewport.yMax - bounds.max.y : bounds.min.y < viewport.yMin ? viewport.yMin - bounds.min.y : 0;
            BrowserScroll.content.anchoredPosition += new Vector2(0, offset);
        }
        public void SelectCharacter(int direction)
        {
            if (Characters == null || Characters.Count < 2) return;
            Characters.Select(Characters.SelectedIndex + direction); ShowCharacter();
        }
        private void ShowCharacter()
        {
            if (Characters == null || Characters.Count == 0) return;
            if (m_preview != null) { m_preview.SetActive(false); Destroy(m_preview); }
            var character = Characters[Characters.SelectedIndex];
            if (OriginalCharacter != null) OriginalCharacter.SetActive(Characters.SelectedIndex == 0);
            if (Characters.SelectedIndex != 0 && character.MenuVisualPrefab != null && CharacterAnchor != null)
                m_preview = Instantiate(character.MenuVisualPrefab, CharacterAnchor, false);
            string name = string.IsNullOrWhiteSpace(character.DisplayName) ? character.Id : character.DisplayName;
            CharacterName.text = HomeCharacterName.text = name;
            CharacterDescription.text = character.Description;
            CharacterIndex.text = $"{Characters.SelectedIndex + 1} of {Characters.Count}";
            PreviousCharacter.interactable = NextCharacter.interactable = Characters.Count > 1;
        }
        private void SetVolume(float value) { AudioListener.volume = value; PlayerPrefs.SetFloat("MainMenu.MasterVolume", value); }
        private void SetReducedMotion(bool value) { PlayerPrefs.SetInt("MainMenu.ReducedMotion", value ? 1 : 0); PlayerPrefs.Save(); }
        private void OnDestroy()
        {
            m_inputSubscription?.Dispose(); PlayerPrefs.Save();
            if (m_lobby != null) { m_lobby.StateChanged -= LobbyChanged; m_lobby.LobbiesChanged -= RebuildBrowser; }
        }
    }
}
