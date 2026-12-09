using CouchGuys.Gameplay.Weapons;
using UnityEngine;

namespace CouchGuys.Gameplay.Enemies
{
    [CreateAssetMenu(menuName = "Couch Guys/Enemies/Baseball Bat Robot")]
    public sealed class BaseballBatRobotSettings : ScriptableObject
    {
        public const string ResourcesPath = "BaseballBatRobotSettings";
        [SerializeField] private BaseballBatRobot m_prefab;
        [SerializeField] private BaseballBatAssets m_bat;
        [Header("Suburbs random encounter")]
        [SerializeField, Min(.1f)] private float m_rollInterval = 30f;
        [SerializeField, Range(0,100), Tooltip("Percent chance per interval, once for the region (not once per player).")]
        private float m_spawnChancePercent = 2f;
        [SerializeField, Tooltip("Metres from the chosen player/vehicle.")] private Vector2 m_spawnDistance = new(20,35);
        [SerializeField, Min(1)] private int m_spawnAttempts = 24;
        [SerializeField, Min(0), Tooltip("Zero means unlimited.")] private int m_maximumActive;
        [Header("Pursuit")]
        [SerializeField, Min(.1f)] private float m_runSpeed = 7f;
        [SerializeField, Min(.05f)] private float m_repathInterval = .25f;
        [SerializeField, Min(1f)] private float m_maximumLifetime = 300f;
        [SerializeField, Min(.1f)] private float m_lostTargetLifetime = 3f;
        public BaseballBatRobot Prefab => m_prefab;
        public BaseballBatAssets Bat => m_bat;
        public float RollInterval => Mathf.Max(.1f,m_rollInterval);
        public float SpawnChancePercent => Mathf.Clamp(m_spawnChancePercent,0,100);
        public Vector2 SpawnDistance => new(Mathf.Max(2,m_spawnDistance.x),Mathf.Max(2,Mathf.Max(m_spawnDistance.x,m_spawnDistance.y)));
        public int SpawnAttempts => Mathf.Max(1,m_spawnAttempts);
        public int MaximumActive => Mathf.Max(0,m_maximumActive);
        public float RunSpeed => Mathf.Max(.1f,m_runSpeed);
        public float RepathInterval => Mathf.Max(.05f,m_repathInterval);
        public float MaximumLifetime => Mathf.Max(1,m_maximumLifetime);
        public float LostTargetLifetime => Mathf.Max(.1f,m_lostTargetLifetime);
        public bool ShouldSpawn(float roll) => roll >= 0 && roll <= 1 && SpawnChancePercent > 0 &&
            (SpawnChancePercent >= 100 || roll < SpawnChancePercent / 100f);
    }
}
