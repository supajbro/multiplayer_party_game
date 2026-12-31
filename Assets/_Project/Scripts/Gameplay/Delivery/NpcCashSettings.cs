using UnityEngine;

namespace CouchGuys.Gameplay.Delivery
{
    internal enum CashTier { Civilian, Thief, Armed, Officer, BaseballRobot, Hoverboard, Jetpack, Boss }

    public sealed class NpcCashSettings : ScriptableObject
    {
        [System.Serializable]
        public struct Reward
        {
            [Range(0, 100)] public float Chance;
            [Min(1)] public int Minimum, Maximum;
        }

        public GameObject Bundle;
        public AudioSource Voice;
        public AudioClip PickupSound;
        [Min(.1f)] public float PickupRadius = 2f;
        [Min(1f)] public float Lifetime = 30f;
        [Range(0, 100)] public int JackpotPercent = 1;
        [Min(1)] public float JackpotMultiplier = 2.5f;
        public Reward Civilian, Thief, Armed, Officer, BaseballRobot, Hoverboard, Jetpack, Boss;

        internal int Roll(CashTier tier, out bool jackpot)
        {
            Reward reward = tier switch
            {
                CashTier.Civilian => Civilian,
                CashTier.Thief => Thief,
                CashTier.Armed => Armed,
                CashTier.Officer => Officer,
                CashTier.BaseballRobot => BaseballRobot,
                CashTier.Hoverboard => Hoverboard,
                CashTier.Jetpack => Jetpack,
                CashTier.Boss => Boss,
                _ => default
            };
            jackpot = false;
            if (Random.Range(0, 10000) >= Mathf.RoundToInt(reward.Chance * 100f)) return 0;
            int min = Mathf.Clamp(reward.Minimum, 1, int.MaxValue - 1);
            int amount = Random.Range(min, Mathf.Clamp(reward.Maximum, min, int.MaxValue - 1) + 1);
            jackpot = Random.Range(0, 100) < JackpotPercent;
            if (!jackpot) return amount;
            double payout = System.Math.Round((double)amount * JackpotMultiplier, System.MidpointRounding.AwayFromZero);
            return (int)System.Math.Min(int.MaxValue, payout);
        }
    }
}
