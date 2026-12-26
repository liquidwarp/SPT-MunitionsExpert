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

        if (cartridges.Last is { } last)
            return (last as Ammo)?.AmmoTemplate;

        // Only previews without a round need to box the filter's MongoID.
        return Singleton<ItemFactory>.Instance?.ItemTemplates is { } templates &&
            templates.TryGetValue(ids[0], out var template) ? template as AmmoTemplate : null;
    }

    public static void AddAmmoAttributes(this AmmoBox box)
    {
        if (box.GetCartridgeTemplate() is not { } ammo)
            return;

        var rows = ammo.GetCachedReadonlyQualities();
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

        // Allow unrelated rows between ammo stats without rereading the expected row.
        int next = 0;
        var expected = rows[0].Pointer;
        for (int i = 0; i < existing; i++)
        {
            if (attributes[i].Pointer != expected)
                continue;
            if (++next == count)
                return;
            expected = rows[next].Pointer;
        }

        // Only a partial or reordered list needs individual duplicate checks.
        for (; next < count; next++)
        {
            var row = rows[next];
            if (!attributes.Contains(row))
                attributes.Add(row);
        }
    }
}
