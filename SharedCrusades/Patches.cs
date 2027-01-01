using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Flock.Game;
using Flock.Patches;
using Flock.Net;
using Flock.UI;
using HarmonyLib;
using MMBiomeGeneration;
using MMTools;
using UnityEngine;

namespace Flock.SharedCrusades;

internal static class Patches
{
    internal static void Validate()
    {
        foreach (string method in new[] { "ApplyWorld", "ResetWorldManagers" })
            if (AccessTools.Method(typeof(Session), method) == null) throw new MissingMethodException("Flock.Session." + method);
        if (AccessTools.Field(typeof(Session), "_applyFailed") == null) throw new MissingFieldException("Flock.Session._applyFailed");
    }

    // Derived enemies override Unity lifecycle methods, so patch every declared implementation.
    internal static void InstallSimulationGuards(Harmony harmony)
    {
        var guard = new HarmonyMethod(typeof(Patches), nameof(SimulationPrefix));
        int count = 0;
        foreach (Type type in typeof(UnitObject).Assembly.GetTypes())
        {
            if (!typeof(UnitObject).IsAssignableFrom(type) && !typeof(Projectile).IsAssignableFrom(type) && !typeof(PickUp).IsAssignableFrom(type)) continue;
            foreach (string name in new[] { "Update", "FixedUpdate", "LateUpdate" })
            {
                MethodInfo method = type.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                if (method == null || method.IsAbstract || method.ContainsGenericParameters) continue;
                harmony.Patch(method, prefix: guard);
                ++count;
            }
        }
        Plugin.Log.LogInfo("Shared-crusade simulation guards installed on " + count + " methods.");
    }

    private static bool SimulationPrefix(MonoBehaviour __instance)
    {
        if (!SharedRun.Active || __instance.GetComponentInParent<PlayerFarming>()) return true;
        if (SharedRun.Waiting) return false;
        return !SharedRun.Guest;
    }
}

[HarmonyPatch(typeof(MMTransition), nameof(MMTransition.Play))]
internal static class ScenePatch
{
    private static bool Prefix(MMTransition.TransitionType __0, MMTransition.Effect __1, string __2, float __3, ref Action __5)
    {
        try { return SharedRun.BeforeTransition(__0, __1, __2, __3, ref __5); }
        catch (Exception exception) { SharedRun.Fail("Could not start a shared dungeon transition.", exception); return false; }
    }
}

[HarmonyPatch(typeof(BiomeGenerator), "Start")]
internal static class SeedPatch
{
    private static void Prefix(BiomeGenerator __instance, out bool __state)
    {
        __state = DataManager.UseDataManagerSeed;
        if (!SharedRun.Active) return;
        DataManager.UseDataManagerSeed = false;
        DataManager.RandomSeed = new System.Random(SharedRun.Seed);
        __instance.Seed = SharedRun.Seed;
        DataManager.Instance.AddNewDungeonSeed(SharedRun.Seed);
    }
    private static Exception Finalizer(Exception __exception, bool __state)
    {
        DataManager.UseDataManagerSeed = __state;
        return __exception;
    }
}

[HarmonyPatch(typeof(Crusades), nameof(Crusades.Busy))]
internal static class CrusadeGatePatch
{
    private static bool Prefix(ref string __result)
    {
        if (!SharedRun.Active) return true;
        __result = null;
        return false;
    }
}

[HarmonyPatch(typeof(GameManager), nameof(GameManager.NewRun))]
internal static class HostRoutePatch
{
    private static bool Prefix()
    {
        if (!SharedRun.Compatible || Session.IsHost || SharedRun.Replaying) return true;
        NoteLine.Show("The host starts the shared crusade.");
        return false;
    }
}

[HarmonyPatch(typeof(Door), "OnTriggerEnter2D")]
internal static class DoorPatch
{
    private static bool Prefix(Collider2D __0)
    {
        if (!SharedRun.Active) return true;
        var player = __0 ? __0.GetComponentInParent<PlayerFarming>() : null;
        return !SharedRun.Guest && !SharedRun.Waiting && (!player || !PeerPlayers.IsRemote(player));
    }
}

[HarmonyPatch]
internal static class RoomPatch
{
    private static IEnumerable<MethodBase> TargetMethods() => typeof(BiomeGenerator).GetMethods(BindingFlags.Static | BindingFlags.Public).Where(method => method.Name == "ChangeRoom");
    private static bool Prefix() => !SharedRun.Guest || SharedRun.Replaying;
}

[HarmonyPatch(typeof(WorldSync), nameof(WorldSync.OnPlay))]
internal static class WorldRefreshPatch
{
    private static bool Prefix() => !SharedRun.Active;
}

[HarmonyPatch(typeof(BiomeGenerator), nameof(BiomeGenerator.Regenerate))]
internal static class RegenerationPatch
{
    private static bool Prefix()
    {
        try { return SharedRun.BeforeRegenerate(); }
        catch (Exception exception) { SharedRun.Fail("Could not synchronize the next crusade node.", exception); return false; }
    }
}

[HarmonyPatch(typeof(BiomeGenerator), "GenerateRoutine")]
internal static class RegenerationSeedPatch
{
    private static void Prefix(BiomeGenerator __instance)
    {
        if (SharedRun.Active) __instance.Seed = SharedRun.Seed;
    }
}

[HarmonyPatch(typeof(PeerPlayers), nameof(PeerPlayers.CurrentZone))]
internal static class SharedZonePatch
{
    private static void Postfix(ref Zone __result)
    {
        // ShowMap randomizes the generator's seed before the player chooses a node.
        // The network zone continues to identify the currently shared stage until regeneration.
        if (SharedRun.Active && WorldSync.IsDungeonScene(__result.Scene)) __result.Seed = SharedRun.Seed;
    }
}

[HarmonyPatch(typeof(Interaction_CoopRevive), nameof(Interaction_CoopRevive.OnInteract))]
internal static class RevivePatch
{
    private static bool Prefix(Interaction_CoopRevive __instance)
    {
        if (!SharedRun.Guest) return true;
        SharedRun.RequestRevive(__instance.GetComponent<PlayerFarming>());
        return false;
    }
}

[HarmonyPatch]
internal static class DamagePatch
{
    internal static bool Applying;
    private static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (Type type in typeof(Health).Assembly.GetTypes().Where(type => typeof(Health).IsAssignableFrom(type)))
        {
            var method = AccessTools.DeclaredMethod(type, nameof(Health.DealDamage));
            if (method != null && !method.IsAbstract) yield return method;
        }
    }
    private static bool Prefix(ref bool __result)
    {
        if (Applying || !SharedRun.Active || (!SharedRun.Guest && !SharedRun.Waiting)) return true;
        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(Health), "Update")]
internal static class HealthTickPatch
{
    private static bool Prefix() => !SharedRun.Guest && !SharedRun.Waiting;
}

[HarmonyPatch(typeof(GuestNotes), nameof(GuestNotes.SceneChanged))]
internal static class GuestCrusadeNoticePatch
{
    private static bool Prefix() => !SharedRun.Active;
}

[HarmonyPatch(typeof(PlayerRelic), nameof(PlayerRelic.UseRelic))]
internal static class GuestRelicPatch
{
    private static bool Prefix()
    {
        if (!SharedRun.Guest) return true;
        NoteLine.Show("Guest relic activation is not supported in this experimental build.");
        return false;
    }
}
