using System;
using CouchGuys.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CouchGuys.UI
{
    /// <summary>Applies selection to the saved portrait controls; never builds UI at runtime.</summary>
    public sealed class CharacterSelectionView : MonoBehaviour
    {
        [Serializable]
        public sealed class Choice
        {
            public string CharacterId;
            public Button Button;
            public Image Portrait;
            public TMP_Text Name;
            public Graphic SelectedBorder;
        }
        public Choice[] Choices = Array.Empty<Choice>();
        public Button[] ColourButtons = Array.Empty<Button>();
        public TMP_Text ColourLabel;
        public Button BackButton;
        public TMP_Text Title;
        public RectTransform PreviewAnchor;
        public RectTransform PreviewRegion;
        public Vector2 LogoPosition = Vector2.zero;
        public Vector2 LogoSize = new Vector2(220,116);
        public Vector2 PromptPosition = new Vector2(24,8);
        [Min(.1f)] public float PreviewScale = 2f;
        [Min(1f)] public float PreviewDepth = 16f;
        public Vector3 PreviewEuler = new Vector3(0,8,0);
        public float[] CharacterScales = Array.Empty<float>();
        [Range(.1f,1f)] public float RingScale = .65f;
        public Material RingMaterial;

        public float ScaleFor(int index) => PreviewScale * (index >= 0 && index < CharacterScales.Length ? Mathf.Max(.1f,CharacterScales[index]) : 1f);
        public void Present(PlayerCharacterCatalog catalog)
        {
            if(catalog == null || catalog.Count == 0) return;
            var colour = catalog.SelectedColour;
            if (ColourLabel != null) ColourLabel.text = "Colour  ·  " + colour;
            for (int i = 0; i < ColourButtons.Length; i++)
                ColourButtons[i].GetComponent<DepotMenuButton>().SetChosen(RobotPalette.Swatch(i) == colour);
            string selected = catalog[catalog.SelectedIndex].Id;
            foreach(var choice in Choices)
            {
                int index = catalog.FindIndex(choice.CharacterId);
                choice.Portrait.color = catalog.ColourFor(choice.CharacterId).Tint();
                choice.Name.text = catalog[index].DisplayName;
                bool chosen = selected == choice.CharacterId;
                choice.SelectedBorder.enabled = chosen;
                choice.Button.GetComponent<DepotMenuButton>().SetChosen(chosen);
            }
        }
    }
}
