using System;
using System.Reflection;
using EFT.InventoryLogic;
using EFT.UI;
using SPTushonka.Reflection.Patching;

namespace Liquidwarp.MunitionsExpert;

internal class CompactCharacteristicPanelPatch : ModulePatch
{
    protected override MethodBase? GetTargetMethod() =>
        typeof(CompactCharacteristicPanel).GetMethod(nameof(CompactCharacteristicPanel.Show), BindingFlags.Public | BindingFlags.Instance,
            [typeof(ItemAttribute), typeof(SimpleTooltip), typeof(bool), typeof(int)]);

    [PatchPrefix]
    private static void PatchPrefix(ItemAttribute? itemAttribute)
    {
        if (!CompactAttribute.TryGetId(itemAttribute, out var id) || !IconCache.TryGet(id, out var sprite))
            return;

        // Hook the caller because the IL2CPP detour reboxes GetAttributeIcon's Enum argument.
        var sprites = EFTHardSettings.Instance.StaticIcons.ItemAttributeSprites;
        if (!sprites.ContainsKey(id))
            sprites.Add(id, sprite);
    }
}

internal class AmmoTemplatePatch : ModulePatch
{
    protected override MethodBase? GetTargetMethod() =>
        typeof(AmmoTemplate).GetMethod(nameof(AmmoTemplate.GetCachedReadonlyQualities), BindingFlags.Public | BindingFlags.Instance,
            Type.EmptyTypes);

    [PatchPrefix]
    private static void PatchPrefix(AmmoTemplate __instance, out bool __state) =>
        __state = __instance._cachedQualities == null;

    [PatchPostfix]
    private static void PatchPostfix(AmmoTemplate __instance, bool __state)
    {
        if (__state)
            __instance.AddExtraAttributes();
    }
}

internal sealed class AmmoBoxInspectPatch : ModulePatch
{
    protected override MethodBase? GetTargetMethod() =>
        typeof(ItemSpecificationPanel).GetMethod(nameof(ItemSpecificationPanel.RecreateAttributeBars), Type.EmptyTypes);

    [PatchPrefix]
    private static void PatchPrefix(ItemSpecificationPanel __instance)
    {
        if (__instance._item is AmmoBox box)
            box.AddAmmoAttributes();
    }
}

internal class ThrowWeapPatch : ModulePatch
{
    protected override MethodBase? GetTargetMethod() =>
        typeof(ThrowWeap).GetConstructor([typeof(string), typeof(ThrowWeapTemplate)]);

    [PatchPostfix]
    private static void PatchPostfix(ThrowWeap __instance) =>
        __instance.AddExtraAttributes();
}
