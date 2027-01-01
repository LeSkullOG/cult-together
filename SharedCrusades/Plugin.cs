using System;
using BepInEx;
using BepInEx.Logging;
using Flock.Game;
using HarmonyLib;

namespace Flock.SharedCrusades;

[BepInPlugin(Id, "Flock Shared Crusades (experimental)", "0.1.2")]
[BepInDependency("com.circuitwrenchy.flock", "0.1.33")]
[BepInProcess("Cult Of The Lamb.exe")]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Id = "local.flock.sharedcrusades";
    internal static ManualLogSource Log;
    private Harmony harmony;

    private void Awake()
    {
        Log = Logger;
        if (BepInEx.Bootstrap.Chainloader.PluginInfos["com.circuitwrenchy.flock"].Metadata.Version != new Version(0, 1, 33))
        {
            Logger.LogError("Shared Crusades requires exactly Flock 0.1.33; companion disabled.");
            enabled = false;
            return;
        }
        try
        {
            Patches.Validate();
            harmony = new Harmony(Id);
            harmony.PatchAll(typeof(Plugin).Assembly);
            Patches.InstallSimulationGuards(harmony);
            Logger.LogWarning("Experimental Shared Crusades loaded. Both players must use this build. Two-PC gameplay has not been validated.");
        }
        catch (Exception exception)
        {
            harmony?.UnpatchSelf();
            Logger.LogError("Shared Crusades disabled because its hooks could not be installed: " + exception);
            enabled = false;
        }
    }

    private void Update()
    {
        try { SharedRun.Tick(); }
        catch (Exception exception) { SharedRun.Fail("Shared-crusade update failed.", exception); }
    }

    private void LateUpdate()
    {
        if (SharedRun.Guest && SharedRun.Ready)
        {
            try { Replicas.Render(); }
            catch (Exception exception) { SharedRun.Fail("Could not render the shared room.", exception); }
        }
    }

    private void OnDestroy()
    {
        SharedRun.Reset();
        harmony?.UnpatchSelf();
    }
}
