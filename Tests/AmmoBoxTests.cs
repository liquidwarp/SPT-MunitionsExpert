using NUnit.Framework;

namespace Liquidwarp.MunitionsExpert;

// Compile the production extensions against the subset of EFT used during inspection.
internal class Item
{
    public Rows Attributes { get; init; } = new();
}

internal sealed class AmmoBox : Item
{
    public Slot Cartridges { get; } = new();
}

internal sealed class Slot
{
    public FilterEntry[]? Filters = [new("round")];
    public object? Last { get; set; }
}

internal sealed record FilterEntry(params string[] Filter);
internal sealed class Ammo : Item
{
    public AmmoTemplate AmmoTemplate { get; }

    public Ammo(AmmoTemplate template)
    {
        AmmoTemplate = template;
        Attributes = template.StockRows;
    }
}

internal sealed class ThrowWeap : Item
{
    public void AddExtraAttributes() => Attributes.Add(new Row(4, new Display(42)));
}

internal sealed record Display(int Pointer);
internal sealed record NativeReference(int Pointer, int? Value = null);
internal sealed record Row(int Pointer, Display? DisplayType = null, NativeReference? Id = null,
    NativeReference? Base = null, NativeReference? StringValue = null, string? Name = null)
{
    public Func<string>? Tooltip { get; set; }
}

internal sealed class Rows : List<Row>
{
    public int Searches { get; private set; }
    public object Pointer { get; } = new();

    public new bool Contains(Row row)
    {
        Searches++;
        return base.Contains(row);
    }
}

internal sealed class AmmoTemplate
{
    public Rows? _cachedQualities;
    public Rows? FilteredRows { get; init; }
    public Rows StockRows => _cachedQualities ??= [new(1), new(2), new(3)];
    public int CacheCalls { get; private set; }
    public int Builds { get; private set; }
    public bool HasStat { get; init; }
    public bool HasGrenaderComponent { get; init; }
    public float MaxExplosionDistance { get; init; }

    public void AddExtraAttributes()
    {
        Builds++;
        if (HasStat) StockRows.Add(new Row(4, new Display(42), new(7)));
    }

    public Rows GetCachedReadonlyQualities()
    {
        CacheCalls++;
        return FilteredRows ?? StockRows;
    }
}

internal static class Singleton<T> where T : class
{
    public static T? Instance;
}

internal sealed class ItemFactory
{
    public Dictionary<string, object> ItemTemplates { get; } = new();
}

[TestFixture]
internal static partial class AmmoAttributes
{
    private enum EItemAttributeId
    {
        MaxAmmoDamage = 100, AmmoPenetrationPower, Caliber, AmmoProjectileCount, BulletSpeed,
        CenterOfImpact, Recoil, HeavyBleedingDelta, LightBleedingDelta
    }

    private static string GetName(this EItemAttributeId id) => id.ToString();

    private static class CompactAttribute
    {
        internal static bool TryGetId(Row row, out EItemAttributeId id)
        {
            id = (EItemAttributeId)(row.Id?.Value ?? 0);
            return row.Id != null;
        }
    }

    private static class AttributeDisplay
    {
        internal static bool Owns(int pointer) => pointer is 42 or 43;
    }

    [TearDown]
    public static void ResetFactory() => Singleton<ItemFactory>.Instance = null;

    [TestCase(false)]
    [TestCase(true)]
    public static void InspectionBuildsOnlyTheRequestedTemplateAndSharesItsRows(bool boxFirst)
    {
        var templates = Enumerable.Range(0, 223).Select(_ => new AmmoTemplate { HasStat = true }).ToArray();
        var rounds = templates.Select(t => new Ammo(t)).ToArray();
        var template = templates[0];
        var box = new AmmoBox();
        box.Cartridges.Last = rounds[0];
        Assert.That(templates.Sum(t => t.Builds), Is.Zero);

        EnsureAdded(boxFirst ? box : rounds[0]);
        EnsureAdded(boxFirst ? rounds[0] : box);
        EnsureAdded(new Ammo(template));
        EnsureAdded(box);
        Assert.That(templates.Sum(t => t.Builds), Is.EqualTo(1));
        Assert.That(rounds[0].Attributes, Has.Count.EqualTo(4));
        Assert.That(box.Attributes, Is.EqualTo(rounds[0].Attributes));
        Assert.That(box.Attributes[3], Is.SameAs(rounds[0].Attributes[3]));
        Assert.That(rounds[1].Attributes, Has.Count.EqualTo(3));
    }

    [Test]
    public static void NativeDisplayIdentitySurvivesWrapperReplacementAndTrailingForeignRows()
    {
        var template = new AmmoTemplate { HasStat = true };
        EnsureAdded(new Ammo(template));
        var replacement = new AmmoTemplate
        {
            HasStat = true,
            _cachedQualities = [new(4, new Display(42)), new(5, new Display(99)), new(6)]
        };
        EnsureAdded(new Ammo(replacement));
        Assert.That(replacement.Builds, Is.Zero);
        template._cachedQualities = [new(5, new Display(99))];
        EnsureAdded(new Ammo(template));
        Assert.That(template.Builds, Is.EqualTo(2));
    }

    [Test]
    public static void FilteredPreviewKeepsTheReturnedRowsAndAddsTheTemplatesExtrasOnce()
    {
        var template = new AmmoTemplate { HasStat = true, FilteredRows = [new(2)] };
        var box = new AmmoBox();
        box.Cartridges.Last = new Ammo(template);
        EnsureAdded(box);
        EnsureAdded(box);
        Assert.That(template.Builds, Is.EqualTo(1));
        Assert.That(box.Attributes.Select(row => row.Pointer), Is.EqualTo(new[] { 2, 4 }));
        Assert.That(template.FilteredRows, Has.Count.EqualTo(1));
    }

    [Test]
    public static void BoxKeepsItsStatsWhenFilteredStockRowsChange()
    {
        var template = new AmmoTemplate { HasStat = true, FilteredRows = [new(2)] };
        var box = new AmmoBox();
        box.Cartridges.Last = new Ammo(template);
        EnsureAdded(box);
        var original = box.Attributes[1];
        template.FilteredRows.Add(original with { Pointer = 40, DisplayType = new Display(42) });
        template.FilteredRows.Add(new Row(41, new Display(99)));
        EnsureAdded(box);
        EnsureAdded(box);
        Assert.That(box.Attributes.Select(row => row.Pointer), Is.EqualTo(new[] { 2, 4, 41 }));
        Assert.That(box.Attributes[1], Is.SameAs(original));
    }

    private static Row Stock(int pointer, EItemAttributeId id) =>
        new(pointer, new Display(80), new(pointer, (int)id), new(pointer), new(pointer), id.GetName());

    [TestCase(false)]
    [TestCase(true)]
    public static void RebuiltTemplateDoesNotAppendASecondSetOfRowsToAnInspectedBox(bool hasExtras)
    {
        var template = new AmmoTemplate
        {
            HasStat = hasExtras,
            _cachedQualities = [Stock(1, EItemAttributeId.MaxAmmoDamage), Stock(2, EItemAttributeId.Caliber)]
        };
        var box = new AmmoBox();
        box.Cartridges.Last = new Ammo(template);
        box.Attributes.Add(new Row(9, new Display(99), new(14)));
        EnsureAdded(box);
        template._cachedQualities = [Stock(11, EItemAttributeId.MaxAmmoDamage), Stock(12, EItemAttributeId.Caliber),
            Stock(13, EItemAttributeId.BulletSpeed)];
        EnsureAdded(box);
        EnsureAdded(box);
        int[] expected = hasExtras ? [9, 1, 2, 4, 13] : [9, 1, 2, 13];
        Assert.That(box.Attributes.Select(row => row.Pointer), Is.EqualTo(expected));
        Assert.That(template.StockRows.Count, Is.EqualTo(hasExtras ? 4 : 3));
    }

    [Test]
    public static void BoxPicksUpLateStockAndUnrelatedRowsInTheSameCache()
    {
        var template = new AmmoTemplate { HasStat = true };
        var box = new AmmoBox();
        box.Cartridges.Last = new Ammo(template);
        EnsureAdded(box);
        var stock = Stock(10, EItemAttributeId.Recoil);
        template.StockRows.Add(stock);
        template.StockRows.Add(stock with { Pointer = 11, Name = "Other", Base = new(11) });
        EnsureAdded(box);
        EnsureAdded(box);
        Assert.That(box.Attributes.Select(row => row.Pointer), Is.EqualTo(new[] { 1, 2, 3, 4, 10, 11 }));
    }

    [TestCase(false)]
    [TestCase(true)]
    public static void ExplosiveTooltipFollowsTheDisplayedDamageRow(bool inBox)
    {
        var damage = Stock(1, EItemAttributeId.MaxAmmoDamage);
        var clone = damage with { Pointer = 2, Tooltip = null };
        var template = new AmmoTemplate
        {
            HasStat = true, HasGrenaderComponent = true, MaxExplosionDistance = 3,
            _cachedQualities = [damage], FilteredRows = [clone]
        };
        var other = damage with { Pointer = 3, Name = "Other", Tooltip = () => "Existing", Base = new(3) };
        var round = new Ammo(template) { Attributes = [other, clone] };
        var box = new AmmoBox();
        box.Attributes.Add(other);
        box.Cartridges.Last = round;
        Item item = inBox ? box : round;
        EnsureAdded(item);
        EnsureAdded(item);
        Assert.That(item.Attributes[0].Tooltip?.Invoke(), Is.EqualTo("Existing"));
        Assert.That(item.Attributes[1], Is.SameAs(clone));
        Assert.That(clone.Tooltip?.Invoke(), Is.EqualTo("Direct hit only, the explosion damage is separate."));
        Assert.That(item.Attributes[2].Tooltip, Is.Null);
    }

    [Test]
    public static void NonExplosiveAmmoKeepsItsDamageTooltip()
    {
        var damage = Stock(1, EItemAttributeId.MaxAmmoDamage) with { Tooltip = () => "Existing" };
        EnsureAdded(new Ammo(new AmmoTemplate { _cachedQualities = [damage] }));
        Assert.That(damage.Tooltip(), Is.EqualTo("Existing"));
    }

    [Test]
    public static void FirstBoxInspectionPreservesTheClonedExtraAndSkipsTheCachedOriginal()
    {
        var clone = new Row(40, new Display(42), new(7));
        var template = new AmmoTemplate { HasStat = true, FilteredRows = [new(2), clone] };
        var round = new Ammo(template);
        EnsureAdded(round);
        var box = new AmmoBox();
        box.Cartridges.Last = round;
        EnsureAdded(box);
        Assert.That(box.Attributes, Has.Count.EqualTo(2));
        Assert.That(box.Attributes[1], Is.SameAs(clone));
    }

    [Test]
    public static void DetachedRoundKeepsItsOwnStockRowsAcrossFilteredRefreshes()
    {
        var template = new AmmoTemplate { HasStat = true, FilteredRows = [new(20)] };
        var round = new Ammo(template) { Attributes = [new(10)] };
        EnsureAdded(round);
        template.FilteredRows[0] = new(30);
        EnsureAdded(round);
        Assert.That(round.Attributes.Select(row => row.Pointer), Is.EqualTo(new[] { 10, 4 }));
        Assert.That(template.Builds, Is.EqualTo(1));
    }

    [Test]
    public static void RebuiltCacheDoesNotDuplicateExtrasOnAnAlreadyInspectedRound()
    {
        var template = new AmmoTemplate { HasStat = true };
        var round = new Ammo(template);
        EnsureAdded(round);
        round.Attributes[3] = new(40, new Display(42));
        template._cachedQualities = [new(11), new(12), new(13)];
        EnsureAdded(round);
        EnsureAdded(round);
        Assert.That(round.Attributes.Select(row => row.Pointer), Is.EqualTo(new[] { 1, 2, 3, 40 }));
        Assert.That(template.StockRows.Select(row => row.Pointer), Is.EqualTo(new[] { 11, 12, 13, 4 }));
        Assert.That(template.Builds, Is.EqualTo(2));
    }

    [Test]
    public static void BoxRecognizesStockClonesWithoutCollapsingDifferentValues()
    {
        var stock = new Row(10, new Display(99), new(1), new(2), new(3));
        var template = new AmmoTemplate { FilteredRows = [stock] };
        var box = new AmmoBox();
        box.Cartridges.Last = new Ammo(template);
        EnsureAdded(box);
        template.FilteredRows[0] = stock with { Pointer = 20, Id = new(1), Base = new(2), StringValue = new(3) };
        template.FilteredRows.Add(stock with { Pointer = 30, Base = new(7) });
        template.FilteredRows.Add(stock with { Pointer = 40, StringValue = new(8) });
        template.FilteredRows.Add(stock with { Pointer = 50, Id = new(9) });
        EnsureAdded(box);
        EnsureAdded(box);
        Assert.That(box.Attributes.Select(row => row.Pointer), Is.EqualTo(new[] { 10, 30, 40, 50 }));
    }

    [Test]
    public static void GrenadeRowsAreDeferredAndBelongToOneItem()
    {
        var first = new ThrowWeap();
        var second = new ThrowWeap();
        EnsureAdded(null);
        EnsureAdded(new Item());
        EnsureAdded(first);
        EnsureAdded(first);
        Assert.That(first.Attributes, Has.Count.EqualTo(1));
        Assert.That(second.Attributes, Is.Empty);
        EnsureAdded(second);
        Assert.That(second.Attributes[0], Is.Not.SameAs(first.Attributes[0]));
    }

    [Test]
    public static void LoadedBoxFollowsLastCartridgeWithoutFactory()
    {
        var box = new AmmoBox();
        var round = new AmmoTemplate();
        box.Cartridges.Last = new Ammo(round);
        Assert.That(box.GetCartridgeTemplate(), Is.SameAs(round));
        EnsureAdded(box);
        Assert.That(box.Attributes, Is.EqualTo(round._cachedQualities));
        var replacement = new AmmoTemplate();
        box.Cartridges.Last = new Ammo(replacement);
        Assert.That(box.GetCartridgeTemplate(), Is.SameAs(replacement));
    }

    [Test]
    public static void NonAmmoStackDoesNotFallBackToPreview()
    {
        Singleton<ItemFactory>.Instance = new() { ItemTemplates = { ["round"] = new AmmoTemplate() } };
        var box = new AmmoBox();
        box.Cartridges.Last = new object();
        Assert.That(box.GetCartridgeTemplate(), Is.Null);
    }

    [Test]
    public static void PreviewAndLoadedBoxShareRowsButOwnSeparateLists()
    {
        var round = new AmmoTemplate();
        Singleton<ItemFactory>.Instance = new() { ItemTemplates = { ["round"] = round } };
        var preview = new AmmoBox();
        var loaded = new AmmoBox();
        loaded.Cartridges.Last = new Ammo(round);
        EnsureAdded(preview);
        EnsureAdded(loaded);
        EnsureAdded(preview);
        Assert.That(round.CacheCalls, Is.EqualTo(3), "Each inspection must run the game's method, even with a warm cache.");
        Assert.That(preview.Attributes, Has.Count.EqualTo(3));
        for (int i = 0; i < 3; i++)
            Assert.That(preview.Attributes[i], Is.SameAs(loaded.Attributes[i]));
        preview.Attributes.Clear();
        Assert.That(loaded.Attributes, Has.Count.EqualTo(3));
        Assert.That(round._cachedQualities, Has.Count.EqualTo(3));
    }

    [Test]
    public static void PreviewSkipsMissingFactoryUnknownIdAndNonAmmoTemplate()
    {
        var box = new AmmoBox();
        EnsureAdded(box);
        Singleton<ItemFactory>.Instance = new();
        EnsureAdded(box);
        Singleton<ItemFactory>.Instance.ItemTemplates["round"] = new object();
        EnsureAdded(box);
        Assert.That(box.Attributes, Is.Empty);
    }

    [TestCase(false)]
    [TestCase(true)]
    public static void MissingOrAmbiguousFiltersLeaveBoxUntouched(bool loaded)
    {
        var round = new AmmoTemplate();
        Singleton<ItemFactory>.Instance = new() { ItemTemplates = { ["round"] = round } };
        var box = new AmmoBox();
        if (loaded) box.Cartridges.Last = new Ammo(round);
        FilterEntry[]?[] invalid = [null, [], [new()], [new("round", "other")], [new("round"), new("other")]];
        foreach (var filters in invalid)
        {
            box.Cartridges.Filters = filters;
            Assert.That(box.GetCartridgeTemplate(), Is.Null);
            EnsureAdded(box);
        }
        Assert.That(box.Attributes, Is.Empty);
    }

    [TestCase("", "123")]
    [TestCase("9", "9123")]
    [TestCase("23", "231")]
    [TestCase("193", "1932")]
    [TestCase("12", "123")]
    [TestCase("321", "321")]
    [TestCase("91293", "91293")]
    public static void RefreshAddsOnlyMissingRowsAndPreservesOrder(string before, string after)
    {
        // 1–3 are ammo rows. 9 is unrelated. Separate wrappers can have the same native pointer.
        var box = new AmmoBox();
        var round = new AmmoTemplate();
        box.Cartridges.Last = new Ammo(round);
        foreach (char id in before)
            box.Attributes.Add(new Row(id - '0'));

        EnsureAdded(box);
        EnsureAdded(box);
        Assert.That(box.Attributes.Select(row => row.Pointer), Is.EqualTo(after.Select(id => id - '0')));
        Assert.That(round._cachedQualities!.Select(row => row.Pointer), Is.EqualTo(new[] { 1, 2, 3 }));
        if (before is "" or "91293")
            Assert.That(box.Attributes.Searches, Is.Zero, "A complete ordered list needs no per-row searches.");
    }

    [Test]
    public static void EmptyCacheLeavesExistingRowsUntouched()
    {
        var box = new AmmoBox();
        var round = new AmmoTemplate { _cachedQualities = [] };
        box.Cartridges.Last = new Ammo(round);
        box.Attributes.Add(new Row(9));
        EnsureAdded(box);
        Assert.That(box.Attributes, Is.EqualTo(new[] { new Row(9) }));
    }
}
