using UnityEngine;

namespace CouchGuys.Player
{
    // Values are persisted and sent over the wire. Keep their ordering stable.
    public enum RobotColour : byte { Default = 0, Red = 1, Green = 2, Gold = 3, Cyan = 4 }

    public static class RobotPalette
    {
        public static RobotColour Validate(int value) =>
            value >= 0 && value <= (int)RobotColour.Cyan ? (RobotColour)value : RobotColour.Default;

        // The UI orders Cyan first among the paints without renumbering saved colours.
        public static RobotColour Swatch(int index) => index switch
        {
            1 => RobotColour.Cyan,
            2 => RobotColour.Red,
            3 => RobotColour.Green,
            4 => RobotColour.Gold,
            _ => RobotColour.Default
        };

        public static Color Tint(this RobotColour colour) => colour switch
        {
            RobotColour.Red => new Color32(255, 54, 54, 255),
            RobotColour.Green => new Color32(44, 243, 102, 255),
            RobotColour.Gold => new Color32(255, 181, 22, 255),
            RobotColour.Cyan => new Color32(10, 217, 255, 255),
            _ => Color.white
        };

        // Tint only the painted shell on each model. Leave the CRT and emissive slots alone.
        public static void Apply(GameObject model, RobotColour colour)
        {
            if (model == null) return;
            var tint = colour.Tint();
            var block = new MaterialPropertyBlock();
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var mat = materials[i];
                    if (mat == null || (mat.name != "WhiteBody" && mat.name != "WarmWhitePanels" &&
                        mat.name != "Wheelie_Armour" && mat.name != "Porcelain" &&
                        mat.name != "Ceramic Trim")) continue;
                    // Only these reserved shell slots receive a paint override.
                    if (colour == RobotColour.Default)
                    {
                        renderer.SetPropertyBlock(null, i);
                        continue;
                    }
                    renderer.GetPropertyBlock(block, i);
                    if (mat.HasProperty("_BaseColor")) block.SetColor("_BaseColor", tint);
                    if (mat.HasProperty("_Color")) block.SetColor("_Color", tint);
                    if (mat.name == "Wheelie_Armour")
                    {
                        block.SetColor("_SpecColor", Color.Lerp(tint, Color.white, .45f));
                        block.SetColor("_EmissionColor", tint * .43f);
                    }
                    renderer.SetPropertyBlock(block, i);
                }
            }
        }
    }
}
