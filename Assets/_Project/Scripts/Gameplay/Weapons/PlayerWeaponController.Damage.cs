using CouchGuys.Gameplay.Balloon;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Gnomes;
using CouchGuys.Gameplay.Pedestrians;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Player;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    public sealed partial class PlayerWeaponController
    {
        public event System.Action<int, Vector3, float, bool, PlayerWeaponType> LocalDamageDealt;

        // Snapshot each target before resolving damage. Only the server knows the
        // actual loss after armour, immunity, vehicle multipliers and overkill.
        internal readonly struct DamageSample
        {
            private readonly Component target;
            private readonly Vector3 point;
            private readonly float before;
            private readonly int id;

            internal DamageSample(Component target, Vector3 point)
            {
                this.target = target;
                this.point = point;
                before = Health(target);
                id = target.GetInstanceID();
            }

            private static float Health(Component target) => target switch
            {
                PlayerHealth player => player.CurrentHealth,
                ThiefHealth thief => thief.CurrentHealth,
                AngryGnome gnome => gnome.CurrentHealth,
                JetpackFlyerController flyer => flyer.CurrentHealth,
                BalloonBuddy buddy => buddy.CurrentHealth,
                PedestrianController pedestrian => pedestrian.CurrentHealth,
                TruckController truck => truck.Health,
                MagneticHoverboardController board => board.Health,
                TrafficVehicleController car => car.CurrentHealth,
                _ => 0f
            };

            internal void Report(PlayerWeaponController shooter, PlayerWeaponType weapon = PlayerWeaponType.Pistol)
            {
                if (before <= 0 || shooter == null || !shooter.Owner.IsValid || target == shooter.m_health) return;
                float after = target == null ? 0f : Mathf.Max(0f, Health(target));
                if (after < before)
                    shooter.DamageDealtTargetRpc(shooter.Owner, id, point, before - after, after <= 0, weapon);
            }
        }

        [TargetRpc]
        private void DamageDealtTargetRpc(NetworkConnection connection, int targetId, Vector3 point, float amount, bool lethal, PlayerWeaponType weapon)
        {
            if (IsOwner) LocalDamageDealt?.Invoke(targetId, point, amount, lethal, weapon);
        }
    }
}
