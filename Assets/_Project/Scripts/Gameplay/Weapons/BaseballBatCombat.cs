using System;
using System.Collections.Generic;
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
            Action<Component, Vector3, Vector3> hit, Component onlyTarget = null)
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
                Component target = RocketProjectile.FindDamageTarget(collider);
                if (target == null || target.transform.IsChildOf(attacker) || victims.Contains(target) ||
                    (onlyTarget != null && target != onlyTarget)) continue;
                Vector3 point = collider.ClosestPoint(origin + direction * settings.Range);
                if (!HasLineOfSight(origin, point, target, attacker, mask)) continue;
                victims.Add(target);
                Vector3 away = Vector3.ProjectOnPlane(target.transform.position - attacker.position, Vector3.up);
                if (away.sqrMagnitude < .001f) away = forward;
                hit(target, away.normalized, point);
            }
        }

        public static bool HasLineOfSight(Vector3 origin, Vector3 point, Component target, Transform attacker, LayerMask mask)
        {
            Vector3 offset = point - origin;
            foreach (var hit in Physics.RaycastAll(origin, offset.normalized, offset.magnitude, mask, QueryTriggerInteraction.Collide))
            {
                if (hit.collider.transform.IsChildOf(attacker) || !PedestrianController.IsBulletHit(hit.collider)) continue;
                if (RocketProjectile.FindDamageTarget(hit.collider) != target) return false;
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
