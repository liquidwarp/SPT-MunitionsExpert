using NUnit.Framework;

namespace Liquidwarp.MunitionsExpert.Tests;

[SetCulture("en-US")]
public sealed class AmmoStatTests
{
    [Test]
    public void ColorFollowsConfiguredResistanceAtEachBoundary()
    {
        int[] resistances = [0, 8, 21, 29, 45, 51, 62, 81];
        for (int tier = 1; tier < resistances.Length; tier++)
        {
            int threshold = resistances[tier];
            Assert.That(AmmoStats.PenetratedClass(threshold - 1, resistances, static r => r), Is.EqualTo(tier - 1));
            Assert.That(AmmoStats.PenetratedClass(threshold, resistances, static r => r), Is.EqualTo(tier));
        }
        Assert.That(AmmoStats.PenetratedClass(1, new[] { 7, 11 }, static r => r), Is.Zero);
        Assert.That(AmmoStats.PenetratedClass(20, new[] { 0, 20, 20 }, static r => r), Is.EqualTo(2));
    }

    [TestCase(0, 0)]
    [TestCase(3, 3)]
    [TestCase(6, 6)]
    [TestCase(7, 6)]
    public void ClassesSixAndAboveShareTheFinalColor(int armorClass, int expected) =>
        Assert.That(AmmoStats.ColorIndex(armorClass, 7), Is.EqualTo(expected));

    [TestCase(true, 3, 4, 5, 6)]
    [TestCase(false, 1, 3, 5, 6)]
    public void MalfunctionLabelsChangeAtExactCutoffs(bool misfire, params int[] sevenths)
    {
        const float max = 0.37f;
        int Tier(float chance) => misfire ? AmmoStats.MisfireTier(chance, max) : AmmoStats.FeedFailureTier(chance, max);
        Assert.That(Tier(-0.01f), Is.Zero);
        Assert.That(Tier(0f), Is.Zero);
        Assert.That(Tier(float.Epsilon), Is.EqualTo(1));
        for (int i = 0; i < sevenths.Length; i++)
        {
            float cutoff = sevenths[i] * max / 7f;
            Assert.That(Tier(MathF.BitDecrement(cutoff)), Is.EqualTo(i + 1));
            Assert.That(Tier(cutoff), Is.EqualTo(i + 2));
            Assert.That(Tier(MathF.BitIncrement(cutoff)), Is.EqualTo(i + 2));
        }
        Assert.That(Tier(max), Is.EqualTo(5));
    }

    [TestCase(-0.2f, "0.0%")]
    [TestCase(0.125f, "12.5%")]
    [TestCase(1.2f, "100.0%")]
    public void FragmentationAndRicochetChancesClampToPercent(float chance, string expected) =>
        Assert.That(AmmoStats.Chance(chance), Is.EqualTo(expected));

    [TestCase(0.8f, "-20.0%")]
    [TestCase(1f, "0.0%")]
    [TestCase(1.25f, "25.0%")]
    public void HeatAndWearShowChangeFromNeutral(float factor, string expected) =>
        Assert.That(AmmoStats.Modifier(factor), Is.EqualTo(expected));

    [Test]
    public void HeatAndWearSkipInactiveAndNeutralFactorsButKeepSmallChanges()
    {
        Assert.That(AmmoStats.HasModifier(-1f), Is.False);
        Assert.That(AmmoStats.HasModifier(0f), Is.False);
        Assert.That(AmmoStats.HasModifier(1f), Is.False);
        Assert.That(AmmoStats.HasModifier(MathF.BitDecrement(1f)), Is.True);
        Assert.That(AmmoStats.HasModifier(MathF.BitIncrement(1f)), Is.True);
    }

    [Test]
    public void ArmorDamageIsAlreadyAPercentage() =>
        Assert.That(AmmoStats.ArmorDamage(37), Is.EqualTo("37%"));

    [TestCase(false, 2f, false)]
    [TestCase(true, 0f, false)]
    [TestCase(true, -1f, false)]
    [TestCase(true, 2f, true)]
    public void BlastStatsRequireGrenadeComponentAndPositiveRadius(bool component, float radius, bool expected) =>
        Assert.That(AmmoStats.HasBlast(component, radius), Is.EqualTo(expected));

    [Test]
    public void FuseArmingRequiresPositiveTimeAndReportsRoundedTravelDistance()
    {
        Assert.That(AmmoStats.HasFuseArming(-1f), Is.False);
        Assert.That(AmmoStats.HasFuseArming(0f), Is.False);
        Assert.That(AmmoStats.HasFuseArming(0.125f), Is.True);
        Assert.That(AmmoStats.FuseArming(0.125f, 190f), Is.EqualTo("0.125s (~24m)"));
    }

    [TestCase(0, 30, "0")]
    [TestCase(29, 30, "29")]
    [TestCase(30, 30, "30")]
    [TestCase(31, 30, "30 (31)")]
    [TestCase(120, 30, "30 (120)")]
    [TestCase(120, 45, "45 (120)")]
    public void FragmentCountShowsTemplateValueBeyondFiredCap(int count, int cap, string expected) =>
        Assert.That(AmmoStats.FragmentCount(count, cap), Is.EqualTo(expected));
}
