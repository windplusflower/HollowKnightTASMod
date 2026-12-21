using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using USceneManager = UnityEngine.SceneManagement.SceneManager;
using UObject = UnityEngine.Object;

namespace HollowKnightTAS.Runtime.Observation
{
    /// <summary>
    /// Lightweight single-shot combat state snapshot at a completed frame boundary.
    /// Reads only existing singleton fields and FSM backing fields without mutating game state.
    /// </summary>
    internal static class RuntimeCombatObserver
    {
        private const int MaxHazards = 64;
        private static readonly ObservationValues Values = new ObservationValues(_ => throw new NotSupportedException());

        internal static Dictionary<string, string> CaptureResponse(long nativeFrame, long movieFrame)
        {
            var data = CaptureData(nativeFrame, movieFrame);
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["view"] = "combat",
                ["nativeFrame"] = nativeFrame.ToString(CultureInfo.InvariantCulture),
                ["movieFrame"] = movieFrame.ToString(CultureInfo.InvariantCulture),
                ["snapshotJson"] = ObservationData.Json(data)
            };
        }

        internal static Dictionary<string, object?> CaptureData(
            long nativeFrame,
            long movieFrame,
            bool includeEnemies = true,
            bool includeHazards = true)
        {
            var scene = USceneManager.GetActiveScene().name;
            var manager = Values.ReadStatic(typeof(GameManager), "_instance") as GameManager;
            var hero = Values.ReadStatic(typeof(HeroController), "_instance") as HeroController;
            var player = Values.ReadStatic(typeof(PlayerData), "_instance") as PlayerData;
            var inTransition = manager != null
                && ((Values.Read(manager, "<IsInSceneTransition>k__BackingField") as bool?) ?? false);

            var data = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["nativeFrame"] = nativeFrame,
                ["movieFrame"] = movieFrame,
                ["scene"] = scene,
                ["inTransition"] = inTransition,
                ["hero"] = CaptureHero(hero, player)
            };
            if (includeEnemies)
                data["enemies"] = CaptureEnemies();
            if (includeHazards)
                data["hazards"] = CaptureHazards();
            return data;
        }

        private static Dictionary<string, object?>? CaptureHero(HeroController? hero, PlayerData? player)
        {
            if (hero == null || hero.gameObject == null)
                return null;

            var pos = hero.transform.position;
            var body = hero.GetComponent<Rigidbody2D>();
            var cState = hero.cState;

            var result = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["x"] = pos.x,
                ["y"] = pos.y,
                ["vx"] = body != null ? (object)body.velocity.x : null,
                ["vy"] = body != null ? (object)body.velocity.y : null,
                ["bounds"] = ReadPrimaryBounds(hero.gameObject),
                ["facingRight"] = cState != null && cState.facingRight,
                ["onGround"] = cState != null && cState.onGround,
                ["attacking"] = cState != null && cState.attacking,
                ["dashing"] = cState != null && cState.dashing,
                ["shadowDashing"] = cState != null && cState.shadowDashing,
                ["superDashing"] = cState != null && cState.superDashing,
                ["jumping"] = cState != null && cState.jumping,
                ["doubleJumping"] = cState != null && cState.doubleJumping,
                ["wallSliding"] = cState != null && cState.wallSliding,
                ["recoiling"] = cState != null && cState.recoiling,
                ["invulnerable"] = cState != null && cState.invulnerable,
                ["casting"] = cState != null && cState.casting,
                ["acceptingInput"] = hero.acceptingInput,
                ["attackCooldown"] = ReadTimer(hero, "attack_cooldown"),
                ["dashCooldown"] = ReadTimer(hero, "dashCooldownTimer"),
                ["shadowDashTimer"] = ReadTimer(hero, "shadowDashTimer")
            };

            if (player != null)
            {
                result["health"] = player.health;
                result["maxHealth"] = player.maxHealth;
                result["healthBlue"] = player.healthBlue;
                result["mpCharge"] = player.MPCharge;
                result["mpReserve"] = player.MPReserve;
                result["geo"] = player.geo;
            }

            return result;
        }

        private static List<Dictionary<string, object?>> CaptureEnemies()
        {
            var raw = UObject.FindObjectsOfType<HealthManager>();
            var items = new List<(HealthManager Component, string Path, int InstanceId)>(raw.Length);
            foreach (var hm in raw)
            {
                if (hm == null || hm.gameObject == null || !hm.gameObject.activeInHierarchy)
                    continue;
                items.Add((hm, ObservationData.Path(hm.transform), hm.GetInstanceID()));
            }

            items.Sort((a, b) =>
            {
                int cmp = string.CompareOrdinal(a.Path, b.Path);
                return cmp != 0 ? cmp : a.InstanceId.CompareTo(b.InstanceId);
            });

            var result = new List<Dictionary<string, object?>>(items.Count);
            foreach (var item in items)
            {
                var hm = item.Component;
                var go = hm.gameObject;
                var pos = hm.transform.position;
                var body = go.GetComponent<Rigidbody2D>();

                result.Add(new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["name"] = go.name,
                    ["path"] = item.Path,
                    ["hp"] = hm.hp,
                    ["isDead"] = hm.isDead,
                    ["isInvincible"] = hm.IsInvincible,
                    ["x"] = pos.x,
                    ["y"] = pos.y,
                    ["vx"] = body != null ? (object)body.velocity.x : null,
                    ["vy"] = body != null ? (object)body.velocity.y : null,
                    ["bounds"] = ReadPrimaryBounds(go),
                    ["fsms"] = ReadFsmStates(go)
                });
            }

            return result;
        }

        private static List<Dictionary<string, object?>> CaptureHazards()
        {
            var raw = UObject.FindObjectsOfType<DamageHero>();
            var items = new List<(DamageHero Component, string Path, int InstanceId)>();
            foreach (var hz in raw)
            {
                if (hz == null || hz.gameObject == null || !hz.gameObject.activeInHierarchy)
                    continue;
                if (!hz.enabled || hz.damageDealt <= 0)
                    continue;
                if (hz.GetComponent<HealthManager>() != null)
                    continue;
                items.Add((hz, ObservationData.Path(hz.transform), hz.GetInstanceID()));
            }

            items.Sort((a, b) =>
            {
                int cmp = string.CompareOrdinal(a.Path, b.Path);
                return cmp != 0 ? cmp : a.InstanceId.CompareTo(b.InstanceId);
            });

            int count = Math.Min(items.Count, MaxHazards);
            var result = new List<Dictionary<string, object?>>(count);
            for (int i = 0; i < count; i++)
            {
                var hz = items[i].Component;
                var go = hz.gameObject;
                var pos = hz.transform.position;
                var body = go.GetComponent<Rigidbody2D>();

                result.Add(new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["name"] = go.name,
                    ["path"] = items[i].Path,
                    ["damageDealt"] = hz.damageDealt,
                    ["hazardType"] = hz.hazardType,
                    ["shadowDashHazard"] = hz.shadowDashHazard,
                    ["x"] = pos.x,
                    ["y"] = pos.y,
                    ["vx"] = body != null ? (object)body.velocity.x : null,
                    ["vy"] = body != null ? (object)body.velocity.y : null,
                    ["bounds"] = ReadPrimaryBounds(go)
                });
            }

            return result;
        }

        private static Dictionary<string, object?>? ReadPrimaryBounds(GameObject go)
        {
            var colliders = go.GetComponents<Collider2D>();
            foreach (var collider in colliders)
            {
                if (collider == null || !collider.enabled)
                    continue;
                var bounds = collider.bounds;
                return new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["minX"] = bounds.min.x,
                    ["minY"] = bounds.min.y,
                    ["maxX"] = bounds.max.x,
                    ["maxY"] = bounds.max.y
                };
            }

            return null;
        }

        private static List<Dictionary<string, object?>> ReadFsmStates(GameObject go)
        {
            var components = go.GetComponents<PlayMakerFSM>();
            var list = new List<Dictionary<string, object?>>(components.Length);
            foreach (var fsmComponent in components)
            {
                if (fsmComponent == null)
                    continue;
                // Read backing fields only; calling PlayMakerFSM.ActiveStateName or Fsm mutates fields.
                var fsm = Values.Read(fsmComponent, "fsm");
                if (fsm == null)
                    continue;
                list.Add(new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["name"] = Values.Read(fsm, "name"),
                    ["state"] = Values.Read(fsm, "activeStateName")
                });
            }

            return list;
        }

        internal static int? ReadTotalHealth()
        {
            var player = Values.ReadStatic(typeof(PlayerData), "_instance") as PlayerData;
            if (player == null)
                return null;
            return player.health + player.healthBlue;
        }

        internal static bool HasAliveEnemy()
        {
            var raw = UObject.FindObjectsOfType<HealthManager>();
            foreach (var hm in raw)
            {
                if (hm != null && hm.gameObject != null && hm.gameObject.activeInHierarchy && hm.hp > 0 && !hm.isDead)
                    return true;
            }
            return false;
        }

        private static float? ReadTimer(HeroController hero, string fieldName)
        {
            if (!(Values.Read(hero, fieldName) is float value) || float.IsNaN(value) || float.IsInfinity(value))
                return null;
            return Math.Max(0f, value);
        }
    }
}
