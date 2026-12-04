using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using EFT.HandBook;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace Liquidwarp.MunitionsExpert;

[HarmonyPatch]
internal static class ItemViewPatch
{
    // Each of these native implementations sets its own base color when the view binds an item.
    internal static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (var type in new[] { typeof(ItemView), typeof(GridItemView), typeof(SelectableSlotItemView), typeof(TextOnlySelectableSlotItemView) })
            yield return type.GetMethod(nameof(ItemView.UpdateStaticInfo), BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
    }

    [HarmonyPostfix]
    private static void PatchPostfix(ItemView __instance)
    {
        if (!AmmoBackgroundColor.TryGet(__instance.Item, out Color color)) return;

        __instance.BackgroundColor = color;
        __instance.OriginalBackgroundColor = color;
        __instance.Animator.Init(color);
        __instance.UpdateColor();
    }
}

internal class EntityIconPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        typeof(EntityIcon).GetMethod(nameof(EntityIcon.Show), BindingFlags.Public | BindingFlags.Instance);

    [PatchPostfix]
    private static void PatchPostfix(EntityIcon __instance, Item item)
    {
        if (AmmoBackgroundColor.TryGet(item, out Color color))
            __instance._colorPanel.color = color;
    }
}
