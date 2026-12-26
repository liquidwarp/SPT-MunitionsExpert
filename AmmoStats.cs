using System;
using System.Collections.Generic;

namespace Liquidwarp.MunitionsExpert;

internal static class AmmoStats
{
    public static int PenetratedClass<T>(int power, IReadOnlyList<T> classes, Func<T, int> resistance)
    {
        for (int i = classes.Count - 1; i >= 0; i--)
            if (resistance(classes[i]) <= power)
                return i;
        return 0;
    }

    public static int ColorIndex(int armorClass, int colorCount) => Math.Clamp(armorClass, 0, colorCount - 1);

    public static string Chance(float chance) => $"{Math.Clamp(chance, 0f, 1f) * 100f:F1}%";
    public static string ArmorDamage(int percent) => $"{percent}%";
    public static bool HasModifier(float factor) => factor > 0f && factor != 1f;
    public static string Modifier(float factor) => $"{(factor - 1f) * 100f:F1}%";

    public static int MisfireTier(float chance, float max) => MalfunctionTier(chance, max, 3f, 4f);
    public static int FeedFailureTier(float chance, float max) => MalfunctionTier(chance, max, 1f, 3f);

    private static int MalfunctionTier(float chance, float max, float first, float second) =>
        chance <= 0f ? 0
        : chance < first * max / 7f ? 1
        : chance < second * max / 7f ? 2
        : chance < 5f * max / 7f ? 3
        : chance < 6f * max / 7f ? 4
        : 5;

    public static bool HasBlast(bool grenadeComponent, float maxRadius) => grenadeComponent && maxRadius > 0f;
    public static bool HasFuseArming(float seconds) => seconds > 0f;
    public static string FuseArming(float seconds, float speed) => $"{seconds}s (~{seconds * speed:F0}m)";

    // EFT caps the number fired even when the template lists more.
    public static string FragmentCount(int count, int cap) => count > cap ? $"{cap} ({count})" : count.ToString();
}
