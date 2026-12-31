using UnityEngine;

namespace CouchGuys.Player
{
    /// <summary>Saved presentation and typed model bindings. Contains no player gameplay or network object.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerCharacterVisual : MonoBehaviour
    {
        public CouchGuys.Player.CouchGuyAnimationDriver.VisualSettings Animation = new();
        public CouchGuys.Player.RobotHoverVFX.VisualSettings Hover = new();
        public CouchGuys.Player.PlayerEmotePlayback.VisualSettings Emotes = new();
        public CouchGuys.Player.WheeliePlayerPresentation.VisualSettings Wheelie = new();
        public CouchGuys.Gameplay.Vehicles.HoverAudioEmitter.VisualSettings HoverAudio = new();
        public CouchGuys.Player.PlayerNametag.VisualSettings Nametag = new();
        public RobotFaceDisplay.VisualSettings Face = new();
        public CouchGuys.Gameplay.Weapons.PlayerWeaponController.VisualSettings Weapons = new();
        public Renderer IdentityRenderer;
        public Transform CameraBodyRoot;

        public void Bind(GameObject player)
        {
            player.GetComponent<CouchGuys.Player.CouchGuyAnimationDriver>().ApplyCharacterVisual(Animation);
            if (player.TryGetComponent(out MagneticCarryAura aura))
                aura.ApplyCharacterVisual(Animation);
            player.GetComponent<CouchGuys.Player.RobotHoverVFX>().ApplyCharacterVisual(Hover);
            player.GetComponent<CouchGuys.Player.PlayerEmotePlayback>().ApplyCharacterVisual(Emotes);
            player.GetComponent<CouchGuys.Player.WheeliePlayerPresentation>().ApplyCharacterVisual(Wheelie);
            player.GetComponent<CouchGuys.Gameplay.Vehicles.HoverAudioEmitter>().ApplyCharacterVisual(HoverAudio);
            player.GetComponent<CouchGuys.Player.PlayerNametag>().ApplyCharacterVisual(Nametag);
            player.GetComponent<RobotFaceExpressionController>().ApplyCharacterVisual(Face);
            player.GetComponent<CouchGuys.Gameplay.Weapons.PlayerWeaponController>().ApplyCharacterVisual(Weapons);
            player.GetComponent<CouchGuys.Networking.NetworkPlayerOwnership>().ApplyCharacterRenderer(IdentityRenderer, CameraBodyRoot);
        }
    }
}
