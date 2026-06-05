using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using LockerLabel.Patches;
using System;

namespace LockerLabel;

[BepInPlugin(PluginInfo.Guid, PluginInfo.Name, PluginInfo.Version)]
[BepInDependency("com.snmodding.nautilus", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    private Harmony harmony;

    internal static ManualLogSource Log { get; private set; }

    private void Awake()
    {
        Log = Logger;
        harmony = new Harmony(PluginInfo.Guid);
        PatchClass(typeof(StorageContainerPatch));
        PatchClass(typeof(SaveLoadManagerSavePatch));
        PatchClass(typeof(SaveLoadManagerDeepSavePatch));
        PatchClass(typeof(IngameMenuSavePatch));
        PatchClass(typeof(SaveLoadManagerLoadPatch));

        Log.LogInfo($"{PluginInfo.Name} {PluginInfo.Version} loaded.");
    }

    private void PatchClass(Type patchType)
    {
        try
        {
            harmony.CreateClassProcessor(patchType).Patch();
        }
        catch (Exception ex)
        {
            Log?.LogWarning($"Failed to patch {patchType.Name}: {ex.Message}");
        }
    }

    private void OnDestroy()
    {
        harmony?.UnpatchSelf();
    }
}
