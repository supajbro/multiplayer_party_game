using UnityEngine;
namespace CouchGuys.Gameplay.ShoppingTrolley
{
    [CreateAssetMenu(menuName="Couch Guys/Shopping Trolley/Mechanics Settings")]
    public sealed class ShoppingTrolleySettings : ScriptableObject
    {
        [Header("Blue magnetic aura")]
        [ColorUsage(true,true)] public Color AuraColour=new(.045f,.74f,1f,.85f);
        [Min(0)] public float AuraIntensity=1.4f;
        [Min(.01f)] public float AuraAttachTime=.22f,AuraReleaseTime=.24f;
        [Header("Movement")]
        [Min(0)] public float Speed=3.2f;
        [Min(.1f)] public float Acceleration=8f, Braking=12f, TurnSpeed=150f;
        [Range(0,1)] public float ReverseMultiplier=.6f;
        [Header("Pedestrian impacts")]
        [Min(.01f)] public float MinimumPedestrianImpactSpeed=.1f;
        [Header("Terrain and collision")]
        public LayerMask GroundLayers=~0, ObstacleLayers=~0;
        [Min(.01f)] public float GroundProbeHeight=.95f, GroundProbeDistance=2.3f, MaximumStep=.28f, GroundClearance=.01f;
        [Range(0,50)] public float MaximumSlope=35f;
        public Vector3 CollisionCentre=new(0,.8f,0), CollisionHalfSize=new(.65f,.7f,.9f);
        [Min(.001f)] public float CollisionSkin=.025f;
        [Header("Handle interaction")]
        [Min(.1f)] public float InteractionRange=1.3f, BreakDistance=3f;
        [Min(0)] public float RearTolerance=.05f, InteractionCooldown=.3f;
        [Header("Basket riding (trolley-local feet position)")]
        public Vector2 BasketHalfSize=new(.48f,.64f);
        public float BasketFloor=.62f;
        [Min(0)] public float RiderHoverDrop=0f;
        [Min(.01f)] public float EnterHeight=.25f, ExitHeight=1f, ExitMargin=.24f;
        [Min(1)] public float MaximumRiderSpeed=14f;
        [Header("Networking and smoothing")]
        [Range(.02f,.2f)] public float InputInterval=.05f;
        [Range(.1f,1)] public float InputTimeout=.35f;
        [Min(1)] public float LocalPoseSmoothing=20f;
        [Min(.01f)] public float PromptInterval=.1f;
    }
}
