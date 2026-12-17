using System;
using System.Reflection;
using EFT.HandBook;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace Liquidwarp.MunitionsExpert;

// Each native implementation sets its own base color when the view binds an item.
internal sealed class ItemViewPatch : ModulePatch
{
    protected override MethodBase? GetTargetMethod() =>
        typeof(ItemView).GetMethod(nameof(ItemView.UpdateStaticInfo),
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly, Type.EmptyTypes);

    [PatchPostfix]
    private static void PatchPostfix(ItemView __instance) => AmmoBackgroundColor.Apply(__instance);
}

internal sealed class GridItemViewPatch : ModulePatch
{
    protected override MethodBase? GetTargetMethod() =>
        typeof(GridItemView).GetMethod(nameof(GridItemView.UpdateStaticInfo),
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly, Type.EmptyTypes);

    [PatchPostfix]
    private static void PatchPostfix(ItemView __instance) => AmmoBackgroundColor.Apply(__instance);
}

internal sealed class SelectableSlotItemViewPatch : ModulePatch
{
    protected override MethodBase? GetTargetMethod() =>
        typeof(SelectableSlotItemView).GetMethod(nameof(SelectableSlotItemView.UpdateStaticInfo),
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly, Type.EmptyTypes);

    [PatchPostfix]
    private static void PatchPostfix(ItemView __instance) => AmmoBackgroundColor.Apply(__instance);
}

internal sealed class TextOnlySelectableSlotItemViewPatch : ModulePatch
{
    protected override MethodBase? GetTargetMethod() =>
        typeof(TextOnlySelectableSlotItemView).GetMethod(nameof(TextOnlySelectableSlotItemView.UpdateStaticInfo),
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly, Type.EmptyTypes);

    [PatchPostfix]
    private static void PatchPostfix(ItemView __instance) => AmmoBackgroundColor.Apply(__instance);
}

internal class EntityIconPatch : ModulePatch
{
    protected override MethodBase? GetTargetMethod() =>
        typeof(EntityIcon).GetMethod(nameof(EntityIcon.Show), BindingFlags.Public | BindingFlags.Instance, [typeof(Item)]);

    [PatchPostfix]
    private static void PatchPostfix(EntityIcon __instance, Item? item)
    {
        if (AmmoBackgroundColor.TryGet(item, out Color color))
            __instance._colorPanel.color = color;
    }
}
