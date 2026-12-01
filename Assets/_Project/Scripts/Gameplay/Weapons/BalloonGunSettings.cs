using System;
using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    public enum BalloonTargetKind : byte { Couch, Sled, Hoverboard, Truck, Thief, RogueCar, GetawayTruck, Player, Pedestrian, TrafficCar }

    [Serializable]
    public sealed class BalloonLiftTuning
    {
        [SerializeField, Min(.1f)] private float m_seconds = 8f;
        [SerializeField, Min(.1f)] private float m_riseSpeed = 3f;
        [SerializeField, Min(.1f)] private float m_height = 8f;
        [SerializeField, Min(.1f)] private float m_acceleration = 12f;
        [SerializeField, Min(.05f)] private float m_balloonScale = 1f;
        public float Seconds => Mathf.Max(.1f, m_seconds);
        public float RiseSpeed => Mathf.Max(.1f, m_riseSpeed);
        public float Height => Mathf.Max(.1f, m_height);
        public float Acceleration => Mathf.Max(.1f, m_acceleration);
        public float BalloonScale => Mathf.Max(.05f, m_balloonScale);
    }

    [CreateAssetMenu(menuName = "Couch Guys/Weapons/Balloon Gun")]
    public sealed class BalloonGunSettings : ScriptableObject
    {
        public const string ResourcesPath = "Weapons/BalloonGun";
        [Header("Saved prefabs")]
        [SerializeField] private GameObject m_equippedPrefab;
        [SerializeField] private GameObject m_pickupPrefab;
        [SerializeField] private BalloonLiftEffect m_liftPrefab;
        [SerializeField] private Sprite m_slotIcon;
        [Tooltip("Reuse an existing weapon audio profile for the toy shot.")]
        [SerializeField] private PlayerWeaponType m_shotAudioProfile = PlayerWeaponType.GrappleGun;
        [Header("Firing and ammunition")]
        [SerializeField] private WeaponDefinition m_weapon = WeaponDefinition.CreateBalloonGun();
        [Header("Lift tuning per target")]
        [SerializeField] private BalloonLiftTuning m_couch = new();
        [SerializeField] private BalloonLiftTuning m_sled = new();
        [SerializeField] private BalloonLiftTuning m_hoverboard = new();
        [SerializeField] private BalloonLiftTuning m_truck = new();
        [SerializeField] private BalloonLiftTuning m_thief = new();
        [SerializeField] private BalloonLiftTuning m_rogueCar = new();
        [SerializeField] private BalloonLiftTuning m_getawayTruck = new();
        [SerializeField] private BalloonLiftTuning m_player = new();
        [SerializeField] private BalloonLiftTuning m_pedestrian = new();
        [SerializeField] private BalloonLiftTuning m_trafficCar = new();
        [SerializeField, Min(0f)] private float m_anchorClearance = .08f;
        [Tooltip("World-space clearance above a character's head bone when it has no separate head renderer.")]
        [SerializeField, Min(0f)] private float m_headAttachmentOffset = .25f;
        public GameObject EquippedPrefab => m_equippedPrefab;
        public GameObject PickupPrefab => m_pickupPrefab;
        public BalloonLiftEffect LiftPrefab => m_liftPrefab;
        public Sprite SlotIcon => m_slotIcon;
        public PlayerWeaponType ShotAudioProfile => m_shotAudioProfile;
        public WeaponDefinition Weapon => m_weapon;
        public float AnchorClearance => Mathf.Max(0f, m_anchorClearance);
        public float HeadAttachmentOffset => Mathf.Max(0f, m_headAttachmentOffset);
        public BalloonLiftTuning For(BalloonTargetKind kind) => kind switch
        {
            BalloonTargetKind.Sled => m_sled, BalloonTargetKind.Hoverboard => m_hoverboard,
            BalloonTargetKind.Truck => m_truck, BalloonTargetKind.Thief => m_thief,
            BalloonTargetKind.RogueCar => m_rogueCar, BalloonTargetKind.GetawayTruck => m_getawayTruck,
            BalloonTargetKind.Player => m_player, BalloonTargetKind.Pedestrian => m_pedestrian,
            BalloonTargetKind.TrafficCar => m_trafficCar, _ => m_couch
        };
    }
}
