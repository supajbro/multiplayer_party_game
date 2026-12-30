using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace CouchGuys.Player
{
    /// <summary>One network player, with a server-selected saved visual prefab on every observer.</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(-10000)]
    public sealed class PlayerCharacterAppearance : NetworkBehaviour
    {
        [SerializeField] private PlayerCharacterCatalog m_catalog;
        [SerializeField] private Transform m_visualRoot;
        [SerializeField] private PlayerCharacterVisual m_defaultVisual;
        [Tooltip("Initial appearance for scene instances and legacy prefab variants. Network spawns use the server's selected ID.")]
        [SerializeField] private string m_initialCharacterId = "couch-guy";
        private readonly SyncVar<string> m_characterId = new(string.Empty);
        private readonly SyncVar<byte> m_colour = new();
        public RobotColour Colour => RobotPalette.Validate(m_colour.Value);
        private PlayerCharacterVisual m_visual;
        private PlayerCharacterVisual m_source;
        public string CharacterId => m_catalog != null ? m_catalog.Resolve(CharacterKey)?.Id ?? "couch-guy" : "couch-guy";
        private string CharacterKey => string.IsNullOrEmpty(m_characterId.Value) ? m_initialCharacterId : m_characterId.Value;
        public PlayerCharacterVisual Visual => m_visual;
        public PlayerCharacterCatalog Catalog => m_catalog;

        internal bool TrySetDebugModelServer(int index)
        {
            if (!IsServerInitialized || m_catalog == null || index < 0 || index >= m_catalog.Count) return false;
            var choice = m_catalog[index];
            if (choice == null || choice.VisualPrefab == null || string.IsNullOrEmpty(choice.Id) ||
                choice.Id == CharacterId) return false;

            // Only the live player's appearance changes. Leave lobby and spawn preferences alone.
            m_characterId.Value = choice.Id;
            return true;
        }

        private void Awake()
        {
            m_characterId.OnChange += OnCharacterChanged;
            m_colour.OnChange += OnColourChanged;
            ApplyVisual();
        }

        private void OnDestroy()
        {
            m_characterId.OnChange -= OnCharacterChanged;
            m_colour.OnChange -= OnColourChanged;
        }

        private void OnColourChanged(byte previous, byte next, bool asServer) => ApplyColour();

        internal void ApplyColour()
        {
            if (m_visual == null) return;
            RobotPalette.Apply(m_visual.gameObject, Colour);
        }

        // The spawner validates this ID before spawning. No prefab references are accepted from clients.
        public void PrepareForSpawn(string characterId, byte colour = 0)
        {
            if (IsSpawned) return;
            m_colour.Value = (byte)RobotPalette.Validate(colour);
            var choice = m_catalog != null ? m_catalog.Resolve(characterId) : null;
            m_characterId.Value = choice != null ? choice.Id : string.Empty;
            ApplyVisual();
            ApplyColour();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            ApplyVisual();
            ApplyColour(); // Includes initial SyncVar state for late observers and pooled instances.
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            ApplyVisual(); // Dedicated servers also need the selected model's weapon sockets.
        }

        private void OnCharacterChanged(string previous, string next, bool asServer) => ApplyVisual();

        private void ApplyVisual()
        {
            var choice = m_catalog != null ? m_catalog.Resolve(CharacterKey) : null;
            var source = choice != null && choice.VisualPrefab != null ? choice.VisualPrefab : m_defaultVisual;
            if (source == null || m_visualRoot == null || m_source == source && m_visual != null) return;
            // Saved prefab hierarchies are instantiated whole; no runtime model or component construction.
            var old = m_visual;
            if (old != null)
            {
                GetComponent<PlayerEmotePlayback>().RestorePose();
                GetComponent<RobotFaceExpressionController>().RestoreOriginalDisplay();
                GetComponent<RobotHoverVFX>().enabled = false;
                GetComponent<CouchGuys.Gameplay.Vehicles.HoverAudioEmitter>().enabled = false;
                old.gameObject.SetActive(false);
                old.transform.SetParent(null, true);
            }
            m_visual = Instantiate(source, m_visualRoot, false);
            m_source = source;
            m_visual.Bind(gameObject);
            ApplyColour();
            if (old != null) Destroy(old.gameObject);
        }
    }
}
