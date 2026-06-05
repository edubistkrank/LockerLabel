using System;
using HarmonyLib;
using LockerLabel.Components;
using UnityEngine;

namespace LockerLabel.Patches;

[HarmonyPatch(typeof(StorageContainer))]
internal static class StorageContainerPatch
{
    [HarmonyPatch(nameof(StorageContainer.Awake))]
    [HarmonyPostfix]
    private static void AwakePostfix(StorageContainer __instance)
    {
        if (!ShouldHandle(__instance))
        {
            return;
        }

        LockerLabelController controller = __instance.GetComponent<LockerLabelController>();
        if (controller == null)
        {
            controller = __instance.gameObject.AddComponent<LockerLabelController>();
        }

        controller.Initialize(__instance);
    }

    [HarmonyPatch(nameof(StorageContainer.OnProtoDeserializeObjectTree))]
    [HarmonyPostfix]
    private static void OnProtoDeserializeObjectTreePostfix(StorageContainer __instance)
    {
        if (!ShouldHandle(__instance))
        {
            return;
        }

        LockerLabelController controller = __instance.GetComponent<LockerLabelController>();
        if (controller == null)
        {
            controller = __instance.gameObject.AddComponent<LockerLabelController>();
            controller.Initialize(__instance);
            return;
        }

        controller.HandleContainerDeserialized();
    }

    [HarmonyPatch(nameof(StorageContainer.OnHandHover))]
    [HarmonyPostfix]
    private static void OnHandHoverPostfix(StorageContainer __instance)
    {
        if (!ShouldHandle(__instance))
        {
            return;
        }

        LockerLabelController controller = __instance.GetComponent<LockerLabelController>();
        if (controller == null)
        {
            return;
        }

        if (LockerLabelInput.IsRenameModifierPressed())
        {
            HandReticle.main.SetText(HandReticle.TextType.Hand, controller.GetRenameHoverText(), false, GameInput.Button.LeftHand);
            HandReticle.main.SetIcon(HandReticle.IconType.Rename, 1f);
        }

        string labelText = controller.GetDisplayLabel();
        HandReticle.main.SetText(HandReticle.TextType.HandSubscript, labelText, !string.IsNullOrWhiteSpace(labelText), GameInput.Button.None);
    }

    [HarmonyPatch(nameof(StorageContainer.OnHandClick))]
    [HarmonyPrefix]
    private static bool OnHandClickPrefix(StorageContainer __instance)
    {
        if (!ShouldHandle(__instance))
        {
            return true;
        }

        if (!LockerLabelInput.IsRenameModifierPressed())
        {
            return true;
        }

        GameInput.ClearInput();

        LockerLabelController controller = __instance.GetComponent<LockerLabelController>();
        if (controller != null)
        {
            CustomLockerLabelPopup.Show(controller, controller.GetDisplayLabel(), 20, controller.SetCustomLabel);
        }

        return false;
    }

    private static bool ShouldHandle(StorageContainer storageContainer)
    {
        if (storageContainer == null)
        {
            return false;
        }

        if (storageContainer.GetComponent<SmallStorage>() != null)
        {
            return false;
        }

        return CraftData.GetTechType(storageContainer.gameObject) == TechType.Locker;
    }
}

[HarmonyPatch(typeof(SaveLoadManager), nameof(SaveLoadManager.SaveToTemporaryStorageAsync), new Type[] { typeof(Texture2D) })]
internal static class SaveLoadManagerSavePatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        LockerLabelStateStore.CommitPendingToSlot();
    }
}

[HarmonyPatch(typeof(SaveLoadManager), nameof(SaveLoadManager.SaveToDeepStorageAsync), new Type[0])]
internal static class SaveLoadManagerDeepSavePatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        LockerLabelStateStore.CommitPendingToSlot();
    }
}

[HarmonyPatch(typeof(IngameMenu), nameof(IngameMenu.SaveGame))]
internal static class IngameMenuSavePatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        LockerLabelStateStore.CommitPendingToSlot();
    }
}

[HarmonyPatch(typeof(SaveLoadManager), nameof(SaveLoadManager.LoadAsync), new Type[0])]
internal static class SaveLoadManagerLoadPatch
{
    [HarmonyPrefix]
    private static void Prefix()
    {
        LockerLabelStateStore.ResetForReload();
    }

    [HarmonyPostfix]
    private static void Postfix()
    {
        LockerLabelStateStore.ResetForReload();
        LockerLabelStateStore.EnsureLoaded();
    }
}
