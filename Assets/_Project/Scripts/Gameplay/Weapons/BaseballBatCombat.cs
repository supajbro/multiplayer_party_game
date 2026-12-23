using System;
using System.Collections.Generic;
using CouchGuys.Gameplay.Couch;
using CouchGuys.Gameplay.Enemies;
using CouchGuys.Gameplay.Gnomes;
using CouchGuys.Gameplay.Pedestrians;
using CouchGuys.Gameplay.Traffic;
using CouchGuys.Gameplay.Vehicles;
using CouchGuys.Player;
using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    /// <summary>The player's existing authored sweep and impact rules, shared with bat enemies.</summary>
    public static class BaseballBatCombat
    {
        public static void Sweep(Vector3 origin, Transform attacker, Vector3 forward, float time,
            BaseballBatAssets settings, LayerMask mask, HashSet<Component> victims,
            Action<Component, Vector3, Vector3> hit)
        {
            // Defence in depth: no caller may apply a hit during anticipation or recovery.
            if(time<BaseballBatAssets.ActiveStart || time>BaseballBatAssets.ActiveEnd)return;
            float progress = Mathf.SmoothStep(0, 1, time <= BaseballBatAssets.ImpactTime ?
                Mathf.InverseLerp(BaseballBatAssets.WindupEnd, BaseballBatAssets.ImpactTime, time) :
                Mathf.InverseLerp(BaseballBatAssets.ImpactTime, BaseballBatAssets.ActiveEnd, time));
            Vector3 localDirection = time <= BaseballBatAssets.ImpactTime ?
                Vector3.Slerp(new Vector3(.42f,.84f,-.35f), new Vector3(0,.06f,1), progress) :
                Vector3.Slerp(new Vector3(0,.06f,1), new Vector3(-.96f,.1f,.25f), progress);
            Quaternion orientation=Quaternion.LookRotation(forward,Vector3.up);
            Vector3 direction = orientation * localDirection.normalized;
            float reach=Mathf.Max(.25f,settings.Range-settings.SweepRadius);
            if(settings.SweepProfile!=null && settings.SweepProfile.TrySample(time,out var grip,out var authoredDirection))
            {
                origin+=orientation*(grip-Vector3.up*1.05f);
                direction=orientation*authoredDirection;
                // Range remains measured from the actor, preserving the existing reach tuning.
                reach=Mathf.Max(.25f,reach-Mathf.Max(0,Vector3.Dot(Vector3.ProjectOnPlane(grip,Vector3.up),authoredDirection)));
            }
            Vector3 start = origin + direction * .25f;
            Vector3 end = origin + direction * reach;
            foreach (var collider in Physics.OverlapCapsule(start, end, settings.SweepRadius, mask, QueryTriggerInteraction.Collide))
            {
                TryHit(collider, FindBatTarget(collider));
            }

            // The authored grip is 1.27 m high, while low couch backs are only 0.83 m tall.
            Vector3 drop = Vector3.down * .4f;
            foreach (var collider in Physics.OverlapCapsule(start + drop, end + drop, settings.SweepRadius, mask, QueryTriggerInteraction.Ignore))
            {
                if (collider.attachedRigidbody != null && collider.attachedRigidbody.TryGetComponent(out CouchCarryController couch))
                    TryHit(collider, couch);
            }

            void TryHit(Collider collider, Component target)
            {
                if (target == null || target.transform.IsChildOf(attacker) || victims.Contains(target)) return;
                if (target is CouchCarryController couch && !couch.CanBatLaunch) return;
                Vector3 point = collider.ClosestPoint(origin + direction * settings.Range);
                if (!HasLineOfSight(origin, point, target, attacker, mask)) return;
                victims.Add(target);
                Vector3 away = Vector3.ProjectOnPlane(target.transform.position - attacker.position, Vector3.up);
                if (away.sqrMagnitude < .001f) away = forward;
                hit(target, away.normalized, point);
            }
        }

        private static Component FindBatTarget(Collider collider)
        {
            if (!collider.isTrigger && collider.attachedRigidbody != null &&
                collider.attachedRigidbody.TryGetComponent(out CouchCarryController couch) && !couch.IsSled)
                return couch;
            return RocketProjectile.FindDamageTarget(collider);
        }

        private static bool IsCharacter(Component target) =>
            target is ThiefHealth or AngryGnome or PlayerHealth or PedestrianController;

        public static bool HasLineOfSight(Vector3 origin, Vector3 point, Component target, Transform attacker, LayerMask mask)
        {
            Vector3 offset = point - origin;
            foreach (var hit in Physics.RaycastAll(origin, offset.normalized, offset.magnitude, mask, QueryTriggerInteraction.Collide))
            {
                if (hit.collider.transform.IsChildOf(attacker) || !PedestrianController.IsBulletHit(hit.collider)) continue;
                if (hit.collider.transform == target.transform) continue;
                var blocker = FindBatTarget(hit.collider);
                if (blocker == target) continue;
                // Characters cannot shield each other, but keep checking for walls behind them.
                if (IsCharacter(target) && IsCharacter(blocker)) continue;
                return false;
            }
            return true;
        }

        public static bool ApplyPlayerOrVehicleHitServer(Component target, Vector3 away, BaseballBatAssets settings, PlayerHealth attacker = null)
        {
            Vector3 impulse = away * settings.VehicleKnockback + Vector3.up * settings.VehicleLift;
            Vector3 spin = Vector3.Cross(Vector3.up, away) * settings.VehicleSpin;
            switch (target)
            {
                case PlayerHealth player:
                    player.ApplyBatImpactServer(settings.Damage, away, settings.PlayerKnockback, settings.PlayerLift);
                    return true;
                case CouchCarryController couch:
                    return couch.TryBatLaunchServer(impulse, spin);
                case MagneticHoverboardController board:
                    board.ApplyBulletDamageServer(settings.Damage, attacker); board.ApplyBatLaunchServer(impulse, spin);
                    return true;
                case TruckController truck:
                    truck.ApplyBulletDamageServer(settings.Damage); truck.ApplyBatLaunchServer(impulse, spin);
                    return true;
                case TrafficVehicleController car:
                    car.ApplyBulletDamageServer(settings.Damage, attacker); car.ApplyBatLaunchServer(impulse, spin);
                    return true;
                default: return false;
            }
        }
    }
}
