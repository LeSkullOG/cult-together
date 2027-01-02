using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace CultTogether.MenuFix;

[BepInPlugin("local.culttogether.cotlmp.menufix", "Cult Together Menu Fix", "0.1.1")]
[BepInDependency("InfernoDragon0.cotl.COTL_MP_Steam")]
public sealed class Plugin : BaseUnityPlugin
{
    private const string ExpectedModSHA256 = "DD3BEC04E6CE9E025E6E11AD3BD2EB6EFE27E85EDDA8F056B02F1055ED00E390";
    private static FieldInfo menu, restore;
    private static ManualLogSource log;
    private static PropertyInfo showing;
    private static MethodInfo hide;
    private readonly Harmony patches = new Harmony("local.culttogether.cotlmp.menufix");

    private void Awake()
    {
        log = Logger;
        try
        {
            Type hub = AccessTools.TypeByName("COTL_MP_Steam.UI.MultiplayerHub");
            if (hub == null) throw new InvalidOperationException("Multiplayer hub was not found.");
            using (var file = File.OpenRead(hub.Assembly.Location))
            using (var sha = SHA256.Create())
                if (BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "") != ExpectedModSHA256) throw new InvalidOperationException("This fix only supports the inspected COTL MP Steam 0.1.0 binary.");
            menu = AccessTools.Field(hub, "_menu");
            restore = AccessTools.Field(hub, "_restore");
            var close = AccessTools.DeclaredMethod(hub, "Close", Type.EmptyTypes);
            showing = AccessTools.Property(hub, "Showing");
            hide = AccessTools.DeclaredMethod(hub, "Hide", Type.EmptyTypes);
            if (menu?.FieldType != typeof(CanvasGroup) || restore?.FieldType != typeof(CanvasGroup) || !menu.IsStatic || !restore.IsStatic || close == null || !close.IsStatic || close.ReturnType != typeof(void) || showing?.PropertyType != typeof(bool) || hide == null || !hide.IsStatic || hide.ReturnType != typeof(void)) throw new InvalidOperationException("Unsupported multiplayer menu layout.");
            patches.Patch(close, new HarmonyMethod(typeof(Plugin), nameof(BeforeClose)), new HarmonyMethod(typeof(Plugin), nameof(AfterClose)));
            Logger.LogInfo("Menu close compatibility hook installed. Original multiplayer DLL is unchanged.");
        }
        catch (Exception error) { hide = null; Logger.LogError("Menu fix was not applied: " + error.Message); }
    }

    private static void BeforeClose(out CanvasGroup __state)
    {
        __state = menu.GetValue(null) as CanvasGroup;
        if (__state == null) __state = restore.GetValue(null) as CanvasGroup;
    }

    private static void AfterClose(CanvasGroup __state)
    {
        // Restore only the parent captured from this panel. The original Close method
        // still owns destruction of the panel and release of its InputLock owner.
        if (__state == null) return;
        bool changed = !__state.interactable;
        __state.interactable = true;
        if (ReferenceEquals(restore.GetValue(null), __state)) restore.SetValue(null, null);
        if (changed) log.LogInfo("MENU_CLOSE restored parent menu interaction after the multiplayer panel closed.");
    }

    private void OnDestroy() { patches.UnpatchSelf(); }

    private void Update()
    {
        // The hub's own Escape polling can be skipped by its runner. Use its normal
        // Hide method only while the hub is visible; the native pause menu remains
        // protected by the original hub's closed-frame guard.
        if (hide != null && Input.GetKeyDown(KeyCode.Escape) && (bool)showing.GetValue(null, null))
        {
            hide.Invoke(null, null);
            Logger.LogInfo("MENU_CLOSE handled Escape through the multiplayer panel's normal close routine.");
        }
    }
}
