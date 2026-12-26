using NUnit.Framework;

namespace Liquidwarp.MunitionsExpert;

// Compile the production extensions against the subset of EFT used during inspection.
[TestFixture]
internal static partial class AmmoBoxExtensions
{
    internal sealed class AmmoBox
    {
        public Slot Cartridges { get; } = new();
        public Rows Attributes { get; } = new();
    }

    internal sealed class Slot
    {
        public FilterEntry[]? Filters = [new("round")];
        public object? Last { get; set; }
    }

    internal sealed record FilterEntry(params string[] Filter);
    internal sealed record Ammo(AmmoTemplate AmmoTemplate);
    internal sealed record Row(int Pointer);

    internal sealed class Rows : List<Row>
    {
        public int Searches { get; private set; }

        public new bool Contains(Row row)
        {
            Searches++;
            return base.Contains(row);
        }
    }

    internal sealed class AmmoTemplate
    {
        public Rows? _cachedQualities;
        public int CacheCalls { get; private set; }

        public Rows GetCachedReadonlyQualities()
        {
            CacheCalls++;
            return _cachedQualities ??= [new(1), new(2), new(3)];
        }
    }

    private static class Singleton<T> where T : class
    {
        public static T? Instance;
    }

    private sealed class ItemFactory
    {
        public Dictionary<string, object> ItemTemplates { get; } = new();
    }

    [TearDown]
    public static void ResetFactory() => Singleton<ItemFactory>.Instance = null;

    [Test]
    public static void LoadedBoxFollowsLastCartridgeWithoutFactory()
    {
        var box = new AmmoBox();
        var round = new AmmoTemplate();
        box.Cartridges.Last = new Ammo(round);
        Assert.That(GetCartridgeTemplate(box), Is.SameAs(round));
        AddAmmoAttributes(box);
        Assert.That(box.Attributes, Is.EqualTo(round._cachedQualities));
        var replacement = new AmmoTemplate();
        box.Cartridges.Last = new Ammo(replacement);
        Assert.That(GetCartridgeTemplate(box), Is.SameAs(replacement));
    }

    [Test]
    public static void NonAmmoStackDoesNotFallBackToPreview()
    {
        Singleton<ItemFactory>.Instance = new() { ItemTemplates = { ["round"] = new AmmoTemplate() } };
        var box = new AmmoBox();
        box.Cartridges.Last = new object();
        Assert.That(GetCartridgeTemplate(box), Is.Null);
    }

    [Test]
    public static void PreviewAndLoadedBoxShareRowsButOwnSeparateLists()
    {
        var round = new AmmoTemplate();
        Singleton<ItemFactory>.Instance = new() { ItemTemplates = { ["round"] = round } };
        var preview = new AmmoBox();
        var loaded = new AmmoBox();
        loaded.Cartridges.Last = new Ammo(round);
        AddAmmoAttributes(preview);
        AddAmmoAttributes(loaded);
        AddAmmoAttributes(preview);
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
        AddAmmoAttributes(box);
        Singleton<ItemFactory>.Instance = new();
        AddAmmoAttributes(box);
        Singleton<ItemFactory>.Instance.ItemTemplates["round"] = new object();
        AddAmmoAttributes(box);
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
            Assert.That(GetCartridgeTemplate(box), Is.Null);
            AddAmmoAttributes(box);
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

        AddAmmoAttributes(box);
        AddAmmoAttributes(box);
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
        AddAmmoAttributes(box);
        Assert.That(box.Attributes, Is.EqualTo(new[] { new Row(9) }));
    }
}
