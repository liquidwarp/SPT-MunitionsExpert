using System;
using EFT.InventoryLogic;
using Row = EFT.InventoryLogic.ItemAttribute;
using Rows = Il2CppSystem.Collections.Generic.List<EFT.InventoryLogic.ItemAttribute>;

namespace Liquidwarp.MunitionsExpert;

internal static partial class AmmoAttributes
{
    internal static void EnsureAdded(Item? item)
    {
        switch (item)
        {
            case Ammo round:
                PrepareRound(round);
                break;
            case AmmoBox box when box.GetCartridgeTemplate() is { } template:
                PrepareBox(box, template);
                break;
            case ThrowWeap grenade when !HasExtraRows(grenade.Attributes):
                grenade.AddExtraAttributes();
                break;
        }
    }

    private static void PrepareRound(Ammo round)
    {
        var template = round.AmmoTemplate;
        if (template._cachedQualities == null)
            template.GetCachedReadonlyQualities();

        var cache = PrepareTemplate(template);
        var rows = round.Attributes;
        CopyExtras(cache, rows);
        SetDamageTooltip(template, rows);
    }

    private static void PrepareBox(AmmoBox box, AmmoTemplate template)
    {
        // The getter can return a filtered copy. SafelyAddQualityToList writes to the cache.
        var source = template.GetCachedReadonlyQualities();
        var cache = PrepareTemplate(template);
        var rows = box.Attributes;
        if (rows.Pointer != source.Pointer)
            MergeRows(rows, source);
        if (source.Pointer != cache?.Pointer)
            CopyExtras(cache, rows);
        SetDamageTooltip(template, rows);
    }

    private static Rows? PrepareTemplate(AmmoTemplate template)
    {
        var cache = template._cachedQualities;
        if (cache != null && !HasExtraRows(cache))
            template.AddExtraAttributes();
        return cache;
    }

    private static void SetDamageTooltip(AmmoTemplate template, Rows rows)
    {
        // ItemAttribute.Clone omits Tooltip. Update the actual row EFT will display.
        if (!AmmoStats.HasBlast(template.HasGrenaderComponent, template.MaxExplosionDistance))
            return;

        for (int i = 0, count = rows.Count; i < count; i++)
        {
            var row = rows[i];
            if (!CompactAttribute.TryGetId(row, out var id) || id != EItemAttributeId.MaxAmmoDamage ||
                row.Name != id.GetName())
                continue;
            row.Tooltip = (Func<string>)(static () => "Direct hit only, the explosion damage is separate.");
            return;
        }
    }

    private static bool IsExtra(Row? row) =>
        row?.DisplayType is { } display && AttributeDisplay.Owns(display.Pointer);

    private static bool HasExtraRows(Rows rows)
    {
        // EFT skips zero-valued qualities, so no single row is guaranteed to exist.
        for (int i = rows.Count - 1; i >= 0; i--)
            if (IsExtra(rows[i]))
                return true;
        return false;
    }

    private static void CopyExtras(Rows? cache, Rows rows)
    {
        if (cache == null || rows.Pointer == cache.Pointer || HasExtraRows(rows))
            return;

        for (int i = 0, count = cache.Count; i < count; i++)
        {
            var row = cache[i];
            if (IsExtra(row))
                rows.Add(row);
        }
    }

    private static void MergeRows(Rows destination, Rows source)
    {
        int count = source.Count;
        if (count == 0)
            return;
        int existing = destination.Count;
        if (existing == 0)
        {
            destination.AddRange(source);
            return;
        }

        // A normal refresh finds all the rows in order, possibly with unrelated rows between.
        int next = 0;
        var expected = source[0].Pointer;
        for (int i = 0; i < existing; i++)
        {
            if (destination[i].Pointer != expected)
                continue;
            if (++next == count)
                return;
            expected = source[next].Pointer;
        }

        bool haveExtras = HasExtraRows(destination);
        for (; next < count; next++)
        {
            var row = source[next];
            if (IsExtra(row) ? !haveExtras : !ContainsStockRow(destination, row))
                destination.Add(row);
        }
    }

    private static bool ContainsStockRow(Rows rows, Row row)
    {
        if (rows.Contains(row))
            return true;

        // Only EFT's own ammo stats have a stable, unique ID and name across cache rebuilds.
        var stockName = CompactAttribute.TryGetId(row, out var id) && IsStockAmmoId(id) ? id.GetName() : null;
        if (stockName != null && row.Name != stockName)
            stockName = null;
        var boxed = row.Id;
        var value = row.Base;
        for (int i = rows.Count - 1; i >= 0; i--)
        {
            var existing = rows[i];
            if (stockName != null && CompactAttribute.TryGetId(existing, out var other) && other == id && existing.Name == stockName)
                return true;

            // Clones of other rows retain the boxed ID and callbacks. A mod can reuse an ID.
            if (boxed != null && existing.Id?.Pointer == boxed.Pointer &&
                value != null && existing.Base?.Pointer == value.Pointer &&
                existing.DisplayType?.Pointer == row.DisplayType?.Pointer &&
                existing.StringValue?.Pointer == row.StringValue?.Pointer)
                return true;
        }
        return false;
    }

    private static bool IsStockAmmoId(EItemAttributeId id) => id is
        EItemAttributeId.MaxAmmoDamage or EItemAttributeId.AmmoPenetrationPower or
        EItemAttributeId.Caliber or EItemAttributeId.AmmoProjectileCount or EItemAttributeId.BulletSpeed or
        EItemAttributeId.CenterOfImpact or EItemAttributeId.Recoil or EItemAttributeId.HeavyBleedingDelta or
        EItemAttributeId.LightBleedingDelta;
}
