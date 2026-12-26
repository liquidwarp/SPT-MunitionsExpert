using Comfort.Common;
using EFT;
using EFT.InventoryLogic;

namespace Liquidwarp.MunitionsExpert;

internal static class AmmoBoxExtensions
{
    public static AmmoTemplate? GetCartridgeTemplate(this AmmoBox box)
    {
        var cartridges = box.Cartridges;
        if (cartridges?.Filters is not { Length: 1 } filters ||
            filters[0]?.Filter is not { Length: 1 } ids)
            return null;

        if (cartridges.Last is { } last)
            return (last as Ammo)?.AmmoTemplate;

        // Only previews without a round need to box the filter's MongoID.
        return Singleton<ItemFactory>.Instance?.ItemTemplates is { } templates &&
            templates.TryGetValue(ids[0], out var template) ? template as AmmoTemplate : null;
    }
}
