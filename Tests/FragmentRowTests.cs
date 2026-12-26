using NUnit.Framework;
using RegisteredIds = Liquidwarp.MunitionsExpert.AmmoAttributeIds;

namespace Liquidwarp.MunitionsExpert;

// Compile the real row factory with managed stand-ins for the native template and row.
[TestFixture]
internal static partial class Explosives
{
    private sealed class AmmoTemplate
    {
        public int Damage, PenetrationPower, ArmorDamage;
    }

    private sealed record ItemAttribute(int Id, string Name, Func<float> Base, Func<string> Text);

    // Inline the production constants so this fixture can run without loading EFT.
    private static class AmmoAttributeIds
    {
        internal const int FragmentDamage = (int)RegisteredIds.FragmentDamage;
        internal const int FragmentPenetration = (int)RegisteredIds.FragmentPenetration;
        internal const int FragmentArmorDamage = (int)RegisteredIds.FragmentArmorDamage;
    }

    private sealed class Settings
    {
        internal static readonly Settings Current = new();
        internal bool FragmentDamage => true;
        internal bool FragmentPenetration => true;
        internal bool FragmentArmorDamage => true;
    }

    private static class CompactAttribute
    {
        internal static ItemAttribute Create(bool setting, int id, string name,
            Func<float> value, Func<string> text, string displayName, Func<string>? tooltip = null) =>
            new(id, name, value, text);
    }

    [Test]
    public static void ZeroFragmentValuesAreSkippedIndependently()
    {
        var template = new AmmoTemplate();
        Assert.That(CreateFragmentRows(template), Is.Empty);
        template.ArmorDamage = 50;
        Assert.That(CreateFragmentRows(template).Single().Id, Is.EqualTo(AmmoAttributeIds.FragmentArmorDamage));
        template.ArmorDamage = 0;
        template.Damage = 1;
        Assert.That(CreateFragmentRows(template).Single().Id, Is.EqualTo(AmmoAttributeIds.FragmentDamage));
        template.Damage = 0;
        template.PenetrationPower = 1;
        Assert.That(CreateFragmentRows(template).Single().Id, Is.EqualTo(AmmoAttributeIds.FragmentPenetration));
    }

    [Test]
    public static void SharedFragmentTemplateReusesLiveCallbacksButNeverSharesRows()
    {
        var template = new AmmoTemplate { Damage = 40, PenetrationPower = 13, ArmorDamage = 18 };
        var first = CreateFragmentRows(template).ToArray();
        var second = CreateFragmentRows(template).ToArray();
        var other = CreateFragmentRows(new AmmoTemplate { Damage = 40, PenetrationPower = 13, ArmorDamage = 18 }).ToArray();

        Assert.That(first.Select(row => row.Id), Is.EqualTo(new[] { -7704, -7705, -7706 }));
        Assert.That(first.Select(row => row.Name), Is.EqualTo(new[] { "FragmentDamage", "FragmentPenetrationPower", "FragmentArmorDamage" }));
        Assert.That(second.Length, Is.EqualTo(first.Length));
        for (int i = 0; i < first.Length; i++)
        {
            Assert.That(first[i], Is.Not.SameAs(second[i]));
            Assert.That(first[i].Base, Is.SameAs(second[i].Base));
            Assert.That(first[i].Text, Is.SameAs(second[i].Text));
        }

        template.Damage = 75;
        template.PenetrationPower = 21;
        template.ArmorDamage = 33;
        Assert.That(first.Select(row => row.Base()), Is.EqualTo(new[] { 75f, 21f, 33f }));
        Assert.That(second.Select(row => row.Text()), Is.EqualTo(new[] { "75", "21", "33%" }));
        Assert.That(other.Select(row => row.Text()), Is.EqualTo(new[] { "40", "13", "18%" }));
    }
}
