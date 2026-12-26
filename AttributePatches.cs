using System.Reflection;
using EFT.InventoryLogic;
using EFT.UI;
using SPTushonka.Reflection.Patching;

namespace Liquidwarp.MunitionsExpert;

internal sealed class MunitionsIconPatch : ModulePatch
{
    protected override MethodBase? GetTargetMethod() =>
        typeof(CompactCharacteristicPanel).GetMethod(nameof(CompactCharacteristicPanel.Show), BindingFlags.Public | BindingFlags.Instance,
            [typeof(ItemAttribute), typeof(SimpleTooltip), typeof(bool), typeof(int)]);

    [PatchPrefix]
    private static void PatchPrefix(ItemAttribute? itemAttribute)
    {
        if (!CompactAttribute.TryGetId(itemAttribute, out var id))
            return;

        var iconId = AmmoAttributeIds.GetIconId(id);
        if (iconId == EItemAttributeId.Undefined)
            return;

        // Hook the caller because the IL2CPP detour reboxes GetAttributeIcon's Enum argument.
        var sprites = EFTHardSettings.Instance.StaticIcons.ItemAttributeSprites;
        if (sprites.ContainsKey(id))
            return;

        // Fragment armor damage can be shown before the direct-hit icon is registered.
        if (sprites.TryGetValue(iconId, out var sprite) || IconCache.TryGet(iconId, out sprite))
            sprites.Add(id, sprite);
    }
}

internal sealed class MunitionsInspectPatch : ModulePatch
{
    protected override MethodBase? GetTargetMethod() =>
        typeof(ItemSpecificationPanel).GetMethod(nameof(ItemSpecificationPanel.RecreateAttributeBars), []);

    [PatchPrefix]
    private static void PatchPrefix(ItemSpecificationPanel __instance) =>
        AmmoAttributes.EnsureAdded(__instance._item);
}

internal sealed class MunitionsComparePatch : ModulePatch
{
    protected override MethodBase? GetTargetMethod() =>
        typeof(ItemSpecificationPanel).GetMethod(nameof(ItemSpecificationPanel.SyncCompareAttributes), [typeof(Item)]);

    [PatchPrefix]
    private static void PatchPrefix(Item? compareItem) =>
        AmmoAttributes.EnsureAdded(compareItem);
}

internal sealed class MunitionsCharacteristicsPatch : ModulePatch
{
    protected override MethodBase? GetTargetMethod() =>
        typeof(CharacteristicsPanel).GetMethod(nameof(CharacteristicsPanel.Show), [typeof(Item), typeof(Item)]);

    [PatchPrefix]
    private static void PatchPrefix(Item? item, Item? compareItem)
    {
        AmmoAttributes.EnsureAdded(item);
        AmmoAttributes.EnsureAdded(compareItem);
    }
}
