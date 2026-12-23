using CouchGuys.Gameplay.Enemies;
using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Gameplay.Traffic
{
    [CreateAssetMenu(menuName = "Couch Guys/Traffic/Police Settings")]
    public sealed class PoliceSettings : ScriptableObject
    {
        public NetworkObject Car;
        public RogueCarSettings Driving;
        [Min(1)] public int PedestrianHeat = 2;
        [Min(1)] public int CarHeat = 1;
        [Min(0)] public float CoolingDelay = 8f;
        [Min(.1f)] public float CoolingInterval = 4f;
        [Tooltip("Heat required for wanted levels one, two and three.")]
        public Vector3Int Thresholds = new(2, 6, 12);
        [Tooltip("Total units dispatched at each level, including wrecks. A lost squad gets one replacement at a time until the scene is searched.")]
        public Vector3Int SquadSizes = new(1, 3, 5);
        [Min(0)] public float DispatchDelay = 5f;
        [Min(.1f)] public float DispatchInterval = 3f;
        [Min(1)] public float SightRange = 65f;
        [Min(0)] public float SightGrace = 1.5f;
        [Min(1)] public float SceneArrivalRadius = 10f;
        [Tooltip("Seconds spent searching the scene at each level after losing sight.")]
        public Vector3 SearchSeconds = new(10, 20, 30);
        [Min(.1f)] public float AttackSpacing = 1.5f;
        [Min(0)] public float InterceptLead = .85f;
        [Min(0)] public float FlankDistance = 9f;
    }
}
