using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TreasureRun.Core;
using UnityEngine;

namespace TreasureRun.Pois
{
    /// <summary>
    /// Which tower lands a killing blow, for the Blood Ritual's last step (docs/poi-plan.md §10): vanilla only passes the
    /// tower's type. While a tower fires (Tower.Fire and every override, the Radar's plane) it is the attacker; a
    /// projectile fired by a tower in a ritual's centre carries its tower (<see cref="ShotBy"/>) and makes it the
    /// attacker while it deals damage. Damage outside those (damage over time, an ascension's own code) has no known
    /// attacker: a ritual then credits a kill by its tower's type and range (<see cref="BloodRitual"/>).
    /// </summary>
    internal static class RitualCredit
    {
        /// <summary>The tower whose attack is dealing damage now (null with <see cref="Known"/>: some other tower's).</summary>
        internal static Tower Attacker;
        /// <summary>Is the damage being dealt now from a tower's fire or a tagged projectile (vanilla paths)?</summary>
        internal static bool Known;

        internal struct State
        {
            public Tower Attacker;
            public bool Known;
        }

        internal static State Save() => new State { Attacker = Attacker, Known = Known };

        internal static void Restore(State s)
        {
            Attacker = s.Attacker;
            Known = s.Known;
        }

        /// <summary>A projectile's tower, while that tower stands in a ritual's centre.</summary>
        internal sealed class ShotBy : MonoBehaviour
        {
            public Tower Tower;
        }

        private static readonly AccessTools.FieldRef<RadarTower, BiPlane> planeOf = AccessTools.FieldRefAccess<RadarTower, BiPlane>("myPlane");

        /// <summary>The Radar in a ritual's centre whose plane this is (null if none).</summary>
        private static Tower RadarOf(BiPlane plane)
        {
            foreach (BloodRitual r in BloodRitual.All)
            {
                Tower t = r != null ? r.CentreTower : null;
                if (t is RadarTower radar && planeOf(radar) == plane) return t;
            }
            return null;
        }

        // ------------------------------------------------------------------ hooks

        /// <summary>Tower.Fire and every override in the game: the firing tower is the attacker.</summary>
        [HarmonyPatch]
        private static class FirePatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(Tower), "Fire");
                foreach (Type t in typeof(Tower).Assembly.GetTypes())
                {
                    if (!t.IsSubclassOf(typeof(Tower))) continue;
                    MethodInfo m = t.GetMethod("Fire", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
                                               null, Type.EmptyTypes, null);
                    if (m != null) yield return m;
                }
            }

            [HarmonyPriority(Priority.First)]
            private static void Prefix(Tower __instance, out State __state)
            {
                __state = Save();
                Attacker = __instance;
                Known = true;
            }

            private static void Finalizer(State __state) => Restore(__state);
        }

        [HarmonyPatch(typeof(BiPlane), "Fire")]
        private static class PlaneFirePatch
        {
            private static void Prefix(BiPlane __instance, out State __state)
            {
                __state = Save();
                if (BloodRitual.All.Count == 0) return;
                Attacker = RadarOf(__instance);
                Known = true;
            }

            private static void Finalizer(State __state) => Restore(__state);
        }

        /// <summary>A projectile fired by a ritual's centre tower carries it (clones such as split cannonballs keep it).</summary>
        [HarmonyPatch(typeof(Projectile), nameof(Projectile.SetStats))]
        private static class TagPatch
        {
            private static void Postfix(Projectile __instance, TowerType whoShotMe)
            {
                if (!BloodRitual.Watching || __instance == null || __instance.GetComponent<ShotBy>() != null) return;
                Tower t = Known ? Attacker : null;
                // Fired outside Tower.Fire (an ascension's burst): the ritual's tower of that type it leaves from.
                if (!Known) t = BloodRitual.CentreTowerNear(__instance.transform.position, whoShotMe);
                if (t == null || !BloodRitual.IsCentreTower(t)) return;
                __instance.gameObject.AddComponent<ShotBy>().Tower = t;
            }
        }

        /// <summary>Every projectile's damage (Mortar shells, saws, mines, cannonballs, the plane's bullets).</summary>
        [HarmonyPatch(typeof(Projectile), "DealDamage", new[] { typeof(IDamageable) })]
        private static class ProjectileDamagePatch
        {
            private static void Prefix(Projectile __instance, out State __state) => __state = FromProjectile(__instance);
            private static void Finalizer(State __state) => Restore(__state);
        }

        /// <summary>The Monument's spirit sword deals its own damage.</summary>
        [HarmonyPatch(typeof(SpiritSword), "DealDamage", new[] { typeof(GameObject) })]
        private static class SwordDamagePatch
        {
            private static void Prefix(SpiritSword __instance, out State __state) => __state = FromProjectile(__instance);
            private static void Finalizer(State __state) => Restore(__state);
        }

        private static State FromProjectile(Projectile p)
        {
            State before = Save();
            ShotBy s = p != null ? p.GetComponent<ShotBy>() : null;
            Attacker = s != null ? s.Tower : null;
            Known = true;
            return before;
        }
    }
}
