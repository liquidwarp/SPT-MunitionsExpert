using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using EFT.InventoryLogic;

namespace Liquidwarp.MunitionsExpert;

internal static partial class Explosives
{
    // Share readouts across grenades and explosive rounds. The mutable rows belong to each item.
    private static readonly ConditionalWeakTable<AmmoTemplate, FragmentValues> Fragments = new();

    private sealed class FragmentValues(AmmoTemplate template)
    {
        internal readonly Func<float> Damage = () => template.Damage;
        internal readonly Func<string> DamageText = () => template.Damage.ToString();
        internal readonly Func<float> Penetration = () => template.PenetrationPower;
        internal readonly Func<string> PenetrationText = () => template.PenetrationPower.ToString();
        internal readonly Func<float> ArmorDamage = () => template.ArmorDamage;
        internal readonly Func<string> ArmorDamageText = () => AmmoStats.ArmorDamage(template.ArmorDamage);
    }

    private static IEnumerable<ItemAttribute> CreateFragmentRows(AmmoTemplate fragment)
    {
        var values = Fragments.GetValue(fragment, static t => new(t));
        yield return CompactAttribute.Create(Settings.Current.FragmentDamage, AmmoAttributeIds.FragmentDamage, "FragmentDamage",
            values.Damage, values.DamageText,
            displayName: "Fragment damage");

        yield return CompactAttribute.Create(Settings.Current.FragmentPenetration, AmmoAttributeIds.FragmentPenetration, "FragmentPenetrationPower",
            values.Penetration, values.PenetrationText,
            displayName: "Fragment penetration");

        yield return CompactAttribute.Create(Settings.Current.FragmentArmorDamage, AmmoAttributeIds.FragmentArmorDamage, "FragmentArmorDamage",
            values.ArmorDamage, values.ArmorDamageText,
            displayName: "Fragment armor damage",
            tooltip: () => Tooltips.ArmorDamage);
    }
}
