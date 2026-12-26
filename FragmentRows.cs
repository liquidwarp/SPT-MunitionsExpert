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
        internal Func<float> Damage => field ??= () => template.Damage;
        internal Func<string> DamageText => field ??= () => template.Damage.ToString();
        internal Func<float> Penetration => field ??= () => template.PenetrationPower;
        internal Func<string> PenetrationText => field ??= () => template.PenetrationPower.ToString();
        internal Func<float> ArmorDamage => field ??= () => template.ArmorDamage;
        internal Func<string> ArmorDamageText => field ??= () => AmmoStats.ArmorDamage(template.ArmorDamage);
    }

    private static IEnumerable<ItemAttribute> CreateFragmentRows(AmmoTemplate fragment)
    {
        var values = Fragments.GetValue(fragment, static t => new(t));
        if (fragment.Damage != 0)
            yield return CompactAttribute.Create(Settings.Current.FragmentDamage, AmmoAttributeIds.FragmentDamage, "FragmentDamage",
                values.Damage, values.DamageText,
                displayName: "Fragment damage");

        if (fragment.PenetrationPower != 0)
            yield return CompactAttribute.Create(Settings.Current.FragmentPenetration, AmmoAttributeIds.FragmentPenetration, "FragmentPenetrationPower",
                values.Penetration, values.PenetrationText,
                displayName: "Fragment penetration");

        if (fragment.ArmorDamage != 0)
            yield return CompactAttribute.Create(Settings.Current.FragmentArmorDamage, AmmoAttributeIds.FragmentArmorDamage, "FragmentArmorDamage",
                values.ArmorDamage, values.ArmorDamageText,
                displayName: "Fragment armor damage",
                tooltip: () => Tooltips.ArmorDamage);
    }
}
