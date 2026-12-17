using CouchGuys.Player;
using UnityEditor;
using UnityEngine;

namespace CouchGuys.Tests.Editor
{
    // Edit-mode fixtures explicitly instantiate the same saved visual used at runtime.
    internal static class SharedPlayerTestVisuals
    {
        public static void Attach(GameObject player)
        {
            var appearance = player.GetComponent<PlayerCharacterAppearance>();
            if (appearance == null || player.GetComponentInChildren<PlayerCharacterVisual>(true) != null) return;
            var data = new SerializedObject(appearance);
            string id = data.FindProperty("m_initialCharacterId").stringValue;
            var catalog = AssetDatabase.LoadAssetAtPath<PlayerCharacterCatalog>("Assets/_Project/Resources/PlayerCharacters.asset");
            var visual = Object.Instantiate(catalog.Resolve(id).VisualPrefab, player.transform.Find("Visual"), false);
            visual.Bind(player);
        }
    }
}
