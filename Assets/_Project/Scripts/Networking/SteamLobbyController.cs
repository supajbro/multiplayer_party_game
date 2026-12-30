using System;
using System.Collections;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using FishNet.Managing.Scened;
using FishySteamworks;
using Steamworks;
using UnityEngine;
using CouchGuys.UI;

namespace CouchGuys.Networking
{
    /// <summary>
    /// Coordinates a Steam lobby with FishNet's host/client lifecycle.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SteamLobbyController : MonoBehaviour
    {
        private const int DefaultMaximumPlayers = 4;
        private const string GameKey = "game";
        private const string GameValue = "couch_guys";
        private const string BuildKey = "build";
        private const string StateKey = "state";
        private const string ReadyKey = "ready";
        // Menu readiness must never satisfy the gameplay loading barrier.
        private const string MenuReadyKey = "menu_ready";
        private const string ColourKey = "menu_colour";
        private const string CharacterKey = "menu_character";
        private const string VisibilityKey = "visibility";
        private const string WorldSeedKey = "world_seed";
        private const string WaitingState = "waiting";
        private const string LoadingState = "loading";
        private const string PlayingState = "playing";
        private const string HostAddressKey = "host_address";
        private const string LobbyNameKey = "name";

        [SerializeField] private NetworkManager m_networkManager;
        [SerializeField] private FishySteamworks.FishySteamworks m_transport;
        [SerializeField] private SteamClientBootstrap m_steamBootstrap;

        private readonly List<CSteamID> m_discoveredLobbies = new List<CSteamID>();
        private Callback<LobbyCreated_t> m_lobbyCreated;
        private Callback<LobbyEnter_t> m_lobbyEntered;
        private Callback<LobbyMatchList_t> m_lobbyMatchList;
        private Callback<LobbyChatUpdate_t> m_lobbyChatUpdate;
        private Callback<GameLobbyJoinRequested_t> m_gameLobbyJoinRequested;
        private Callback<LobbyDataUpdate_t> m_lobbyDataUpdated;
        private CSteamID m_currentLobby;
        private bool m_callbacksRegistered;
        private bool m_isCreatingLobby;
        private bool m_isJoiningLobby;
        private bool m_isSearchingLobbies;
        private bool m_hasStatusError;
        private float m_operationStarted;
        private float m_searchStarted;
        [SerializeField, Min(5f)] private float m_menuOperationTimeout = 30f;
        private bool m_loadingRequested;
        private ELobbyType m_pendingLobbyType = ELobbyType.k_ELobbyTypeFriendsOnly;
        private int m_pendingMaximumPlayers = DefaultMaximumPlayers;
        private string m_status = "Starting Steam...";

        public IReadOnlyList<CSteamID> DiscoveredLobbies => m_discoveredLobbies;
        public CSteamID CurrentLobby => m_currentLobby;
        public string Status => m_status;
        public bool IsLobbyOperationPending => m_isCreatingLobby || m_isJoiningLobby;
        public bool IsSearchingLobbies => m_isSearchingLobbies;
        public bool HasStatusError => m_hasStatusError;
        public int MaximumPlayersSupported => DefaultMaximumPlayers;
        public bool IsInLobby => m_currentLobby.IsValid();
        public bool IsHosting => m_networkManager != null && m_networkManager.ServerManager.Started;
        public bool IsSteamReady => SteamClientBootstrap.IsInitialised;
        public bool IsLocalLobbyOwner => IsInLobby && SteamMatchmaking.GetLobbyOwner(m_currentLobby) == SteamUser.GetSteamID();
        public bool IsGameLoading => IsInLobby && SteamMatchmaking.GetLobbyData(m_currentLobby, StateKey) == LoadingState;
        public bool IsGamePlaying => IsInLobby && SteamMatchmaking.GetLobbyData(m_currentLobby, StateKey) == PlayingState;
        public bool IsLocalMenuReady => IsInLobby && (IsLocalLobbyOwner || SteamMatchmaking.GetLobbyMemberData(m_currentLobby, SteamUser.GetSteamID(), MenuReadyKey) == "1");
        public string LobbyVisibility => IsInLobby && SteamMatchmaking.GetLobbyData(m_currentLobby, VisibilityKey) == "public" ? "Public" : "Friends Only";

        public List<LobbyCrewMember> GetCrewMembers()
        {
            var members = new List<LobbyCrewMember>();
            if (!IsSteamReady || !IsInLobby) return members;
            var owner = SteamMatchmaking.GetLobbyOwner(m_currentLobby);
            var local = SteamUser.GetSteamID();
            for (int i = 0; i < SteamMatchmaking.GetNumLobbyMembers(m_currentLobby); i++)
            {
                var id = SteamMatchmaking.GetLobbyMemberByIndex(m_currentLobby, i);
                members.Add(new LobbyCrewMember(id.m_SteamID, SteamFriends.GetFriendPersonaName(id),
                    SteamMatchmaking.GetLobbyMemberData(m_currentLobby, id, CharacterKey), id == owner, id == local,
                    id == owner || SteamMatchmaking.GetLobbyMemberData(m_currentLobby, id, MenuReadyKey) == "1",
                    byte.TryParse(SteamMatchmaking.GetLobbyMemberData(m_currentLobby, id, ColourKey), out var colour) ? colour : (byte)0));
            }
            // Stable, identical placement on every machine: host first, then Steam ID.
            members.Sort((a, b) => a.IsHost != b.IsHost ? (a.IsHost ? -1 : 1) : a.SteamId.CompareTo(b.SteamId));
            return members;
        }

        public bool IsCrewMenuReady()
        {
            return IsCrewMenuReady(GetCrewMembers());
        }

        public static bool IsCrewMenuReady(IReadOnlyList<LobbyCrewMember> members)
        {
            if (members == null || members.Count == 0) return false;
            foreach (var member in members) if (!member.IsHost && !member.IsReady) return false;
            return true;
        }

        public void PublishMenuCharacter(string characterId, byte colour = 0)
        {
            if (!IsSteamReady || !IsInLobby || IsGameLoading || IsGamePlaying) return;
            var local = SteamUser.GetSteamID();
            if (SteamMatchmaking.GetLobbyMemberData(m_currentLobby, local, CharacterKey) == characterId &&
                SteamMatchmaking.GetLobbyMemberData(m_currentLobby, local, ColourKey) == colour.ToString()) return;
            SteamMatchmaking.SetLobbyMemberData(m_currentLobby, ColourKey, colour.ToString());
            SteamMatchmaking.SetLobbyMemberData(m_currentLobby, CharacterKey, characterId);
            SteamMatchmaking.SetLobbyMemberData(m_currentLobby, MenuReadyKey, IsLocalLobbyOwner ? "1" : "0");
            StateChanged?.Invoke();
        }

        public void ToggleMenuReady()
        {
            if (!IsSteamReady || !IsInLobby || IsLocalLobbyOwner || IsGameLoading || IsGamePlaying) return;
            SteamMatchmaking.SetLobbyMemberData(m_currentLobby, MenuReadyKey, IsLocalMenuReady ? "0" : "1");
            StateChanged?.Invoke();
        }

        private void InitialiseMenuMember()
        {
            SteamMatchmaking.SetLobbyMemberData(m_currentLobby, MenuReadyKey, IsLocalLobbyOwner ? "1" : "0");
            var catalog = Resources.Load<CouchGuys.Player.PlayerCharacterCatalog>("PlayerCharacters");
            if (catalog != null && catalog.Count > 0)
            {
                SteamMatchmaking.SetLobbyMemberData(m_currentLobby, ColourKey, ((byte)catalog.SelectedColour).ToString());
                SteamMatchmaking.SetLobbyMemberData(m_currentLobby, CharacterKey, catalog[catalog.SelectedIndex].Id);
            }
        }

        public event Action StateChanged;
        public event Action LobbiesChanged;

        private void Awake()
        {
            m_networkManager ??= GetComponent<NetworkManager>();
            m_transport ??= GetComponent<FishySteamworks.FishySteamworks>();
            m_steamBootstrap ??= GetComponent<SteamClientBootstrap>();
            m_transport?.SetMaximumClients(DefaultMaximumPlayers);
        }

        private void Start()
        {
            if (m_steamBootstrap == null)
            {
                SetStatus("Steam bootstrap is missing.", true);
                return;
            }

            m_steamBootstrap.Initialised += OnSteamInitialised;
            m_steamBootstrap.InitialisationFailed += OnSteamInitialisationFailed;

            if (SteamClientBootstrap.IsInitialised)
            {
                OnSteamInitialised();
            }
            else if (!string.IsNullOrWhiteSpace(SteamClientBootstrap.InitialisationError))
            {
                OnSteamInitialisationFailed(SteamClientBootstrap.InitialisationError);
            }
        }

        private void OnDestroy()
        {
            if (m_steamBootstrap != null)
            {
                m_steamBootstrap.Initialised -= OnSteamInitialised;
                m_steamBootstrap.InitialisationFailed -= OnSteamInitialisationFailed;
            }

            UnsubscribeNetworkEvents();
            DisposeCallbacks();
        }

        public void HostLobby()
        {
            HostLobby(false, DefaultMaximumPlayers);
        }

        public void HostLobby(bool isPublic, int maximumPlayers)
        {
            if (!CanBeginLobbyOperation() || IsLobbyOperationPending || IsInLobby)
            {
                return;
            }

            m_isCreatingLobby = true;
            m_operationStarted = Time.unscaledTime;
            m_pendingLobbyType = isPublic ? ELobbyType.k_ELobbyTypePublic : ELobbyType.k_ELobbyTypeFriendsOnly;
            m_pendingMaximumPlayers = Mathf.Clamp(maximumPlayers, 2, DefaultMaximumPlayers);
            SetStatus("Creating Steam lobby...");
            SteamMatchmaking.CreateLobby(m_pendingLobbyType, m_pendingMaximumPlayers);
        }

        public void RefreshLobbies()
        {
            if (!CanBeginLobbyOperation() || m_isSearchingLobbies || IsLobbyOperationPending)
            {
                return;
            }

            m_isSearchingLobbies = true;
            m_searchStarted = Time.unscaledTime;
            SteamMatchmaking.AddRequestLobbyListStringFilter(GameKey, GameValue, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter(BuildKey, Application.version, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter(StateKey, WaitingState, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.RequestLobbyList();
            SetStatus("Searching for Couch Guys Steam lobbies...");
        }

        public void JoinLobby(CSteamID lobbyId)
        {
            if (IsLobbyOperationPending) return;
            if (!CanBeginLobbyOperation() || !lobbyId.IsValid())
            {
                SetStatus("Enter or select a valid Steam lobby ID.", true);
                return;
            }

            if (IsInLobby)
            {
                LeaveLobby();
            }

            m_isJoiningLobby = true;
            m_operationStarted = Time.unscaledTime;
            SetStatus($"Joining {GetLobbyHostName(lobbyId)}'s game...");
            SteamMatchmaking.JoinLobby(lobbyId);
        }

        public bool JoinLobby(string lobbyIdText)
        {
            if (!ulong.TryParse(lobbyIdText, out ulong lobbyId))
            {
                SetStatus("Lobby ID must be an unsigned number.", true);
                return false;
            }

            JoinLobby(new CSteamID(lobbyId));
            return true;
        }

        public void InviteFriends()
        {
            if (!IsInLobby)
            {
                SetStatus("Host or join a lobby before inviting friends.", true);
                return;
            }

            SteamFriends.ActivateGameOverlayInviteDialog(m_currentLobby);
            SetStatus("Opened the Steam friend invitation overlay.");
        }

        public void StartGame()
        {
            if (m_loadingRequested) return;
            if (!IsLocalLobbyOwner || m_networkManager == null || !m_networkManager.ServerManager.Started)
            {
                SetStatus("Only the lobby host can start the game.", true);
                return;
            }

            if (!IsCrewMenuReady())
            {
                SetStatus("Waiting for every crew member to ready up.");
                return;
            }
            m_loadingRequested = true;
            SteamMatchmaking.SetLobbyJoinable(m_currentLobby, false);
            int worldSeed = UnityEngine.Random.Range(1, int.MaxValue);
            SteamMatchmaking.SetLobbyData(m_currentLobby, WorldSeedKey, worldSeed.ToString());
            SteamMatchmaking.SetLobbyData(m_currentLobby, StateKey, LoadingState);
            SteamMatchmaking.SetLobbyMemberData(m_currentLobby, ReadyKey, "0");
            SetStatus("Loading the neighbourhood...");
            GameLaunchContext.BeginMultiplayer(worldSeed);
            StartCoroutine(LaunchGameplay(worldSeed));
        }

        private IEnumerator LaunchGameplay(int worldSeed)
        {
            yield return LoadingScreenController.WaitForEntrance();
            if (!m_loadingRequested || !IsLocalLobbyOwner || !m_networkManager.ServerManager.Started)
                yield break;

            // Keep each client's local menu and loading scene until its fade and reveal finish.
            m_networkManager.SceneManager.LoadGlobalScenes(new SceneLoadData("SampleScene")
            {
                ReplaceScenes = ReplaceOption.OnlineOnly,
                Params = new LoadParams { ClientParams = BitConverter.GetBytes(worldSeed) },
            });
        }

        public void BeginRetryLoading()
        {
            if (!IsInLobby) return;
            m_loadingRequested = true;
            SteamMatchmaking.SetLobbyMemberData(m_currentLobby, ReadyKey, "0");
        }

        public void PrepareRetry()
        {
            if (!IsLocalLobbyOwner) return;
            SteamMatchmaking.SetLobbyData(m_currentLobby, StateKey, LoadingState);
        }

        public void SetLocalPlayerReady()
        {
            if (IsInLobby)
            {
                SteamMatchmaking.SetLobbyMemberData(m_currentLobby, ReadyKey, "1");
                StateChanged?.Invoke();
            }
        }

        public bool AreAllLobbyMembersReady()
        {
            if (!IsInLobby) return false;
            int count = SteamMatchmaking.GetNumLobbyMembers(m_currentLobby);
            if (count <= 0) return false;
            for (int index = 0; index < count; index++)
            {
                CSteamID member = SteamMatchmaking.GetLobbyMemberByIndex(m_currentLobby, index);
                if (SteamMatchmaking.GetLobbyMemberData(m_currentLobby, member, ReadyKey) != "1") return false;
            }
            return true;
        }

        public void ReleasePlayers()
        {
            if (IsLocalLobbyOwner)
            {
                SteamMatchmaking.SetLobbyData(m_currentLobby, StateKey, PlayingState);
                StateChanged?.Invoke();
            }
        }

        public IReadOnlyList<string> GetLobbyMemberNames()
        {
            List<string> names = new List<string>();
            if (!IsInLobby) return names;
            CSteamID owner = SteamMatchmaking.GetLobbyOwner(m_currentLobby);
            int count = SteamMatchmaking.GetNumLobbyMembers(m_currentLobby);
            for (int index = 0; index < count; index++)
            {
                CSteamID member = SteamMatchmaking.GetLobbyMemberByIndex(m_currentLobby, index);
                string suffix = member == owner ? " (Host)" : string.Empty;
                names.Add(SteamFriends.GetFriendPersonaName(member) + suffix);
            }
            return names;
        }

        public int GetLobbyMemberCount(CSteamID lobbyId) => SteamMatchmaking.GetNumLobbyMembers(lobbyId);
        public int GetLobbyMemberLimit(CSteamID lobbyId) => SteamMatchmaking.GetLobbyMemberLimit(lobbyId);
        public string GetLobbyHostName(CSteamID lobbyId)
        {
            CSteamID owner = SteamMatchmaking.GetLobbyOwner(lobbyId);
            return owner.IsValid() ? SteamFriends.GetFriendPersonaName(owner) : "Unknown host";
        }

        public void LeaveLobby()
        {
            if (m_networkManager != null)
            {
                if (m_networkManager.ClientManager.Started)
                {
                    m_networkManager.ClientManager.StopConnection();
                }

                if (m_networkManager.ServerManager.Started)
                {
                    m_networkManager.ServerManager.StopConnection(true);
                }
            }

            if (SteamClientBootstrap.IsInitialised && IsInLobby)
            {
                SteamMatchmaking.LeaveLobby(m_currentLobby);
            }

            m_currentLobby = CSteamID.Nil;
            m_isCreatingLobby = false;
            m_isJoiningLobby = false;
            m_loadingRequested = false;
            SetStatus("Left multiplayer session.");
        }

        public string GetLobbyDisplayName(CSteamID lobbyId)
        {
            if (!SteamClientBootstrap.IsInitialised || !lobbyId.IsValid())
            {
                return "Unknown lobby";
            }

            string lobbyName = SteamMatchmaking.GetLobbyData(lobbyId, LobbyNameKey);
            return string.IsNullOrWhiteSpace(lobbyName) ? $"Lobby {lobbyId.m_SteamID}" : lobbyName;
        }

        private void OnSteamInitialised()
        {
            RegisterCallbacks();
            SubscribeNetworkEvents();
            SetStatus($"Steam ready: {SteamFriends.GetPersonaName()} ({SteamUser.GetSteamID().m_SteamID})");
        }

        private void OnSteamInitialisationFailed(string message)
        {
            SetStatus(message, true);
        }

        private void RegisterCallbacks()
        {
            if (m_callbacksRegistered)
            {
                return;
            }

            m_lobbyCreated = Callback<LobbyCreated_t>.Create(OnLobbyCreated);
            m_lobbyEntered = Callback<LobbyEnter_t>.Create(OnLobbyEntered);
            m_lobbyMatchList = Callback<LobbyMatchList_t>.Create(OnLobbyMatchList);
            m_lobbyChatUpdate = Callback<LobbyChatUpdate_t>.Create(OnLobbyChatUpdate);
            m_gameLobbyJoinRequested = Callback<GameLobbyJoinRequested_t>.Create(OnGameLobbyJoinRequested);
            m_lobbyDataUpdated = Callback<LobbyDataUpdate_t>.Create(OnLobbyDataUpdated);
            m_callbacksRegistered = true;
        }

        private void DisposeCallbacks()
        {
            m_lobbyCreated?.Dispose();
            m_lobbyEntered?.Dispose();
            m_lobbyMatchList?.Dispose();
            m_lobbyChatUpdate?.Dispose();
            m_gameLobbyJoinRequested?.Dispose();
            m_lobbyDataUpdated?.Dispose();
            m_callbacksRegistered = false;
        }

        private void SubscribeNetworkEvents()
        {
            if (m_networkManager == null)
            {
                SetStatus("FishNet NetworkManager is missing.", true);
                return;
            }

            UnsubscribeNetworkEvents();
            m_networkManager.ClientManager.OnClientConnectionState += OnClientConnectionState;
            m_networkManager.SceneManager.OnLoadStart += OnNetworkSceneLoadStart;
            m_networkManager.ServerManager.OnServerConnectionState += OnServerConnectionState;
            m_networkManager.ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
        }

        private void UnsubscribeNetworkEvents()
        {
            if (m_networkManager == null || m_networkManager.ClientManager == null || m_networkManager.ServerManager == null)
            {
                return;
            }

            m_networkManager.ClientManager.OnClientConnectionState -= OnClientConnectionState;
            m_networkManager.SceneManager.OnLoadStart -= OnNetworkSceneLoadStart;
            m_networkManager.ServerManager.OnServerConnectionState -= OnServerConnectionState;
            m_networkManager.ServerManager.OnRemoteConnectionState -= OnRemoteConnectionState;
        }

        private void OnLobbyCreated(LobbyCreated_t result)
        {
            m_isCreatingLobby = false;
            if (result.m_eResult != EResult.k_EResultOK)
            {
                SetStatus($"Steam lobby creation failed: {result.m_eResult}.", true);
                return;
            }

            m_currentLobby = new CSteamID(result.m_ulSteamIDLobby);
            m_loadingRequested = false;
            string hostAddress = SteamUser.GetSteamID().m_SteamID.ToString();
            SteamMatchmaking.SetLobbyData(m_currentLobby, GameKey, GameValue);
            SteamMatchmaking.SetLobbyData(m_currentLobby, BuildKey, Application.version);
            SteamMatchmaking.SetLobbyData(m_currentLobby, StateKey, WaitingState);
            SteamMatchmaking.SetLobbyData(m_currentLobby, HostAddressKey, hostAddress);
            SteamMatchmaking.SetLobbyData(m_currentLobby, LobbyNameKey, $"{SteamFriends.GetPersonaName()}'s Couch Guys Lobby");
            SteamMatchmaking.SetLobbyData(m_currentLobby, VisibilityKey, m_pendingLobbyType == ELobbyType.k_ELobbyTypePublic ? "public" : "friends");
            InitialiseMenuMember();
            SteamMatchmaking.SetLobbyMemberLimit(m_currentLobby, m_pendingMaximumPlayers);
            SteamMatchmaking.SetLobbyJoinable(m_currentLobby, true);

            bool serverStarted = m_networkManager.ServerManager.StartConnection();
            bool clientStarted = serverStarted && m_networkManager.ClientManager.StartConnection();
            if (!serverStarted || !clientStarted)
            {
                LeaveLobby();
                SetStatus("Lobby was created, but the FishNet host failed to start.", true);
                return;
            }

            SetStatus($"Hosting Steam lobby {m_currentLobby.m_SteamID}. Invite a friend or share this lobby ID.");
            Debug.Log($"Steam lobby created successfully. Lobby ID: {m_currentLobby.m_SteamID}; host Steam ID: {hostAddress}.");
        }

        private void OnLobbyEntered(LobbyEnter_t result)
        {
            m_isJoiningLobby = false;
            EChatRoomEnterResponse response = (EChatRoomEnterResponse)result.m_EChatRoomEnterResponse;
            if (response != EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                SetStatus($"Could not enter Steam lobby: {response}.", true);
                return;
            }

            m_currentLobby = new CSteamID(result.m_ulSteamIDLobby);
            m_loadingRequested = false;
            SteamMatchmaking.SetLobbyMemberData(m_currentLobby, ReadyKey, "0");
            if (SteamMatchmaking.GetLobbyData(m_currentLobby, GameKey) != GameValue ||
                SteamMatchmaking.GetLobbyData(m_currentLobby, BuildKey) != Application.version ||
                SteamMatchmaking.GetLobbyData(m_currentLobby, StateKey) != WaitingState)
            {
                SetStatus("This lobby is incompatible or has already started.", true);
                SteamMatchmaking.LeaveLobby(m_currentLobby);
                m_currentLobby = CSteamID.Nil;
                return;
            }
            InitialiseMenuMember();
            CSteamID lobbyOwner = SteamMatchmaking.GetLobbyOwner(m_currentLobby);
            if (lobbyOwner == SteamUser.GetSteamID())
            {
                return;
            }

            string hostAddress = SteamMatchmaking.GetLobbyData(m_currentLobby, HostAddressKey);
            if (string.IsNullOrWhiteSpace(hostAddress))
            {
                LeaveLobby();
                SetStatus("Joined the lobby, but its host address is missing.", true);
                return;
            }

            bool connectionStarted = m_networkManager.ClientManager.StartConnection(hostAddress);
            if (!connectionStarted)
            {
                LeaveLobby();
                SetStatus("The network connection could not start. Try joining again.", true);
                return;
            }

            SetStatus($"Joined Steam lobby {m_currentLobby.m_SteamID}; connecting to host {hostAddress}...");
            Debug.Log($"Entered Steam lobby {m_currentLobby.m_SteamID}; connecting to host Steam ID {hostAddress}.");
        }

        private void OnLobbyMatchList(LobbyMatchList_t result)
        {
            m_isSearchingLobbies = false;
            m_discoveredLobbies.Clear();
            for (int index = 0; index < result.m_nLobbiesMatching; index++)
            {
                m_discoveredLobbies.Add(SteamMatchmaking.GetLobbyByIndex(index));
            }

            SetStatus($"Found {m_discoveredLobbies.Count} available Couch Guys lobby/lobbies.");
            LobbiesChanged?.Invoke();
        }

        private void OnLobbyChatUpdate(LobbyChatUpdate_t update)
        {
            EChatMemberStateChange change = (EChatMemberStateChange)update.m_rgfChatMemberStateChange;
            string memberName = SteamFriends.GetFriendPersonaName(new CSteamID(update.m_ulSteamIDUserChanged));
            if ((change & EChatMemberStateChange.k_EChatMemberStateChangeEntered) != 0)
            {
                Debug.Log($"Steam lobby player joined: {memberName} ({update.m_ulSteamIDUserChanged}).");
            }
            else
            {
                Debug.Log($"Steam lobby player left or disconnected: {memberName} ({update.m_ulSteamIDUserChanged}), state {change}.");
            }
            StateChanged?.Invoke();
        }

        private void OnLobbyDataUpdated(LobbyDataUpdate_t update)
        {
            if (!IsInLobby || update.m_ulSteamIDLobby != m_currentLobby.m_SteamID) return;
            string state = SteamMatchmaking.GetLobbyData(m_currentLobby, StateKey);
            if (state == LoadingState && !m_loadingRequested)
            {
                int.TryParse(SteamMatchmaking.GetLobbyData(m_currentLobby, WorldSeedKey), out int worldSeed);
                BeginClientLoading(worldSeed);
            }
            StateChanged?.Invoke();
        }

        private void OnNetworkSceneLoadStart(SceneLoadStartEventArgs args)
        {
            if (args.QueueData.AsServer || !IsInLobby) return;
            SceneLoadData load = args.QueueData.SceneLoadData;
            if (load.ReplaceScenes != ReplaceOption.OnlineOnly || load.Params.ClientParams.Length != sizeof(int))
                return;

            foreach (SceneLookupData scene in load.SceneLookupDatas)
            {
                if (scene.NameOnly != "SampleScene") continue;
                // The network load carries the seed even if Steam's lobby update arrives later.
                BeginClientLoading(BitConverter.ToInt32(load.Params.ClientParams, 0));
                break;
            }
        }

        private void BeginClientLoading(int worldSeed)
        {
            GameLaunchContext.BeginMultiplayer(worldSeed);
            if (m_loadingRequested) return;

            m_loadingRequested = true;
            LoadingScreenController.Show();
        }

        private void OnGameLobbyJoinRequested(GameLobbyJoinRequested_t request)
        {
            Debug.Log($"Steam friend join accepted for lobby {request.m_steamIDLobby.m_SteamID}.");
            JoinLobby(request.m_steamIDLobby);
        }

        private void OnClientConnectionState(ClientConnectionStateArgs args)
        {
            Debug.Log($"Local multiplayer client state: {args.ConnectionState}.");
            if (args.ConnectionState == LocalConnectionState.Stopped && IsInLobby && !m_networkManager.ServerManager.Started)
            {
                SetStatus("Disconnected from the host. The Steam lobby session has ended.", true);
                SteamMatchmaking.LeaveLobby(m_currentLobby);
                m_currentLobby = CSteamID.Nil;
            }
        }

        private void OnServerConnectionState(ServerConnectionStateArgs args)
        {
            Debug.Log($"Multiplayer host state: {args.ConnectionState}.");
            if (args.ConnectionState == LocalConnectionState.Stopped && IsInLobby && SteamMatchmaking.GetLobbyOwner(m_currentLobby) == SteamUser.GetSteamID())
            {
                SetStatus("The host stopped; the Steam lobby session has ended.");
                SteamMatchmaking.LeaveLobby(m_currentLobby);
                m_currentLobby = CSteamID.Nil;
            }
        }

        private void OnRemoteConnectionState(NetworkConnection connection, RemoteConnectionStateArgs args)
        {
            Debug.Log($"Network player {connection.ClientId} {args.ConnectionState.ToString().ToLowerInvariant()}.");
        }

        private bool CanBeginLobbyOperation()
        {
            if (!SteamClientBootstrap.IsInitialised)
            {
                SetStatus("Steam is not initialised. Ensure the Steam client is running.", true);
                return false;
            }

            if (m_networkManager == null || m_transport == null)
            {
                SetStatus("Multiplayer bootstrap is incomplete.", true);
                return false;
            }

            return true;
        }

        private void SetStatus(string status, bool isError = false)
        {
            m_status = status;
            m_hasStatusError = isError;
            StateChanged?.Invoke();
            if (isError)
            {
                Debug.LogError(status);
            }
            else
            {
                Debug.Log(status);
            }
        }

        private void Update()
        {
            if (IsLobbyOperationPending && Time.unscaledTime - m_operationStarted > m_menuOperationTimeout)
            {
                m_isCreatingLobby = m_isJoiningLobby = false;
                SetStatus("Steam did not respond in time. Try creating or joining the game again.", true);
            }
            if (m_isSearchingLobbies && Time.unscaledTime - m_searchStarted > m_menuOperationTimeout)
            {
                m_isSearchingLobbies = false;
                SetStatus("The lobby search timed out. Try Refresh again.", true);
            }
        }
    }
}
