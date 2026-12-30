using System;
using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Player
{
    [CreateAssetMenu(menuName = "Couch Guys/Player Characters")]
    public sealed class PlayerCharacterCatalog : ScriptableObject
    {
        private const string PreferenceKey = "Player.Character";

        [Serializable]
        public sealed class Character
        {
            public string Id;
            public string DisplayName;
            [TextArea] public string Description;
            [HideInInspector] public NetworkObject PlayerPrefab; // Legacy authoring source; runtime uses VisualPrefab.
            public PlayerCharacterVisual VisualPrefab;
            public GameObject MenuVisualPrefab;
        }

        [SerializeField] private Character[] m_characters = Array.Empty<Character>();
        public int Count => m_characters.Length;
        public Character this[int index] => m_characters[index];
        public int SelectedIndex => FindIndex(PlayerPrefs.GetString(PreferenceKey, string.Empty));

        public Character Resolve(string id)
        {
            if (Count == 0) return null;
            Character selected = m_characters[FindIndex(id)];
            return selected != null && selected.VisualPrefab != null ? selected : m_characters[0];
        }

        public int FindIndex(string id)
        {
            for (int i = 0; i < Count; i++)
                if (m_characters[i] != null && string.Equals(m_characters[i].Id, id, StringComparison.Ordinal)) return i;
            return 0;
        }

        public RobotColour ColourFor(string id)
        {
            string key = "Player.Colour." + id;
            if (!PlayerPrefs.HasKey(key)) return RobotColour.Default;
            int saved = PlayerPrefs.GetInt(key);
            // The original palette stored an explicit Cyan choice as zero.
            return saved == 0 ? RobotColour.Cyan : RobotPalette.Validate(saved);
        }

        public RobotColour SelectedColour => ColourFor(this[SelectedIndex].Id);

        public void SelectColour(RobotColour colour)
        {
            if (Count == 0) return;
            string key = "Player.Colour." + this[SelectedIndex].Id;
            colour = RobotPalette.Validate((int)colour);
            if (colour == RobotColour.Default) PlayerPrefs.DeleteKey(key);
            else PlayerPrefs.SetInt(key, (int)colour);
            PlayerPrefs.Save();
        }

        public void Select(int index)
        {
            if (Count == 0) return;
            index = ((index % Count) + Count) % Count;
            PlayerPrefs.SetString(PreferenceKey, m_characters[index].Id);
            PlayerPrefs.Save();
        }
    }
}
