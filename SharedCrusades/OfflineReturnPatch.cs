using Flock.Game;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Flock.SharedCrusades;

[HarmonyPatch(typeof(Interaction_TeleportHome), nameof(Interaction_TeleportHome.OnInteract))]
internal static class OfflineReturnPatch
{
    private static void Prefix(Interaction_TeleportHome __instance, StateMachine __0)
    {
        if (!OfflineReturnPolicy.ShouldUseNativeExit(Session.Active, CoopManager.CoopActive, PlayerFarming.playersCount) || !__instance || !__0) return;
        var player = __0.GetComponent<PlayerFarming>();
        if (!player || player.GoToAndStopping) return;

        bool arrivalMode = __instance.Debug_WarpIn;
        bool singleExit = __instance.TeleportOutOnlyInteractingPlayer;
        // OnInteract defers its choice into BreakDLCLock's callback. Keep these values
        // on this portal until that callback runs instead of restoring them in a postfix.
        __instance.Debug_WarpIn = false;
        __instance.TeleportOutOnlyInteractingPlayer = true;
        // This flag selects one exit-animation/completion driver. The native result
        // screen and ToShip still process the whole couch co-op session and its save.
        // Keep the other player in the native player list; never toggle CoopActive.
        Plugin.Log.LogInfo("OFFLINE_RETURN using one native exit driver; players=" + PlayerFarming.playersCount +
            " couchCoop=" + CoopManager.CoopActive + " arrivalMode=" + arrivalMode +
            " previousSingleExit=" + singleExit + " scene=" + SceneManager.GetActiveScene().name +
            " location=" + PlayerFarming.Location + ". Native completion, rewards and saving remain in charge.");
    }
}
