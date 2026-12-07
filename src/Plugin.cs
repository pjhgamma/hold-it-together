using System.Security.Permissions;
using BepInEx;
using MonoMod.Cil;
using UnityEngine;

#pragma warning disable CS0618
[assembly: SecurityPermission(SecurityAction.RequestMinimum, SkipVerification = true)]
#pragma warning restore CS0618

namespace HoldItTogether;

[BepInPlugin(GUID, Name, Version)]
public class Plugin : BaseUnityPlugin
{
    public const string GUID = "pjhgamma.holdittogether";

    public const string Name = "Hold It Together";

    public const string Version = "0.1.0";

    static Plugin() => RotMeows.RegisterSound();

    public static void LogNotPatched(ILCursor c) => Debug.LogError($"[{Name}] {c.Method.FullName} was not patched");

    public static void LogWarning(string message) => Debug.LogWarning($"[{Name}] {message}");

    private void OnEnable()
    {
        On.RainWorld.OnModsInit += On_RainWorld_OnModsInit;

        RotHooks.Apply();
        FoodHooks.Apply();
        ViewHooks.Apply();
        StageHooks.Apply();
        EndingHooks.Apply();
        DreamHooks.Apply();
        VoidSeaHooks.Apply();
        DialogueHooks.Apply();
        RotMeowHooks.Apply();
    }

    private void OnDisable()
    {
        On.RainWorld.OnModsInit -= On_RainWorld_OnModsInit;

        RotHooks.Undo();
        FoodHooks.Undo();
        ViewHooks.Undo();
        StageHooks.Undo();
        EndingHooks.Undo();
        DreamHooks.Undo();
        VoidSeaHooks.Undo();
        DialogueHooks.Undo();
        RotMeowHooks.Undo();
    }

    private void On_RainWorld_OnModsInit(On.RainWorld.orig_OnModsInit orig, RainWorld self)
    {
        orig(self);

        MachineConnector.SetRegisteredOI(GUID, RemixMenu.Instance);
    }
}
