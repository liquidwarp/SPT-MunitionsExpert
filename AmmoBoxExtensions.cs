using Comfort.Common;
using EFT;
using EFT.InventoryLogic;

namespace Liquidwarp.MunitionsExpert;

internal static partial class AmmoBoxExtensions
{
    public static AmmoTemplate? GetCartridgeTemplate(this AmmoBox box)
    {
        var cartridges = box.Cartridges;
        if (cartridges?.Filters is not { Length: 1 } filters ||
            filters[0]?.Filter is not { Length: 1 } ids)
            return null;

        // Read StackSlot.Last directly from its native list to avoid allocating on each icon refresh.
        var stacks = cartridges._items;
        int last = stacks.Count - 1;
        if (last >= 0)
            return (stacks._items[last] as Ammo)?.AmmoTemplate;

        // Only previews without a round need to box the filter's MongoID.
        return Singleton<ItemFactory>.Instance?.ItemTemplates is { } templates &&
            templates.TryGetValue(ids[0], out var template) ? template as AmmoTemplate : null;
    }

    public static void AddAmmoAttributes(this AmmoBox box)
    {
        if (box.GetCartridgeTemplate() is not { } ammo)
            return;

        var rows = ammo._cachedQualities ?? ammo.GetCachedReadonlyQualities();
        var attributes = box.Attributes;
        int count = rows.Count;
        if (count == 0)
            return;

        int existing = attributes.Count;
        if (existing == 0)
        {
            attributes.AddRange(rows);
            return;
        }

        // Scan the native arrays once on refresh, allowing unrelated rows between ammo stats.
        var current = attributes._items;
        var cached = rows._items;
        int next = 0;
        for (int i = 0; i < existing; i++)
        {
            if (current[i].Pointer != cached[next].Pointer)
                continue;
            if (++next == count)
                return;
        }

        // Only a partial or reordered list needs individual duplicate checks.
        for (; next < count; next++)
        {
            var row = cached[next];
            if (!attributes.Contains(row))
                attributes.Add(row);
        }
    }
}
