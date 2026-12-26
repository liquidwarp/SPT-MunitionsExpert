using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using Il2CppInterop.Runtime;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Liquidwarp.MunitionsExpert;

internal static class AmmoAttributeIds
{
    // Keep these IDs stable. They are also registered on EFT's EItemAttributeId.
    public const EItemAttributeId ArmorDamage = (EItemAttributeId)(-7703);
    public const EItemAttributeId FragmentationChance = (EItemAttributeId)(-7702);
    public const EItemAttributeId RicochetChance = (EItemAttributeId)(-7701);
    public const EItemAttributeId FragmentDamage = (EItemAttributeId)(-7704);
    public const EItemAttributeId FragmentPenetration = (EItemAttributeId)(-7705);
    public const EItemAttributeId FragmentArmorDamage = (EItemAttributeId)(-7706);

    internal static Dictionary<string, object> GetEnumValues() => new()
    {
        ["MunitionsExpert_ArmorDamage"] = (int)ArmorDamage,
        ["MunitionsExpert_FragmentationChance"] = (int)FragmentationChance,
        ["MunitionsExpert_RicochetChance"] = (int)RicochetChance,
        ["MunitionsExpert_FragmentDamage"] = (int)FragmentDamage,
        ["MunitionsExpert_FragmentPenetration"] = (int)FragmentPenetration,
        ["MunitionsExpert_FragmentArmorDamage"] = (int)FragmentArmorDamage,
    };

    internal static EItemAttributeId GetIconId(EItemAttributeId id) => id switch
    {
        FragmentDamage => EItemAttributeId.MaxAmmoDamage,
        FragmentPenetration => EItemAttributeId.AmmoPenetrationPower,
        FragmentArmorDamage => ArmorDamage,
        ArmorDamage or FragmentationChance or RicochetChance => id,
        _ => EItemAttributeId.Undefined
    };
}

internal static class IconCache
{
    private static readonly Dictionary<EItemAttributeId, Sprite> Cache = new()
    {
        [AmmoAttributeIds.ArmorDamage] = Load(nameof(AmmoAttributeIds.ArmorDamage)),
        [AmmoAttributeIds.FragmentationChance] = Load(nameof(AmmoAttributeIds.FragmentationChance)),
        [AmmoAttributeIds.RicochetChance] = Load(nameof(AmmoAttributeIds.RicochetChance)),
    };

    public static bool TryGet(EItemAttributeId id, [NotNullWhen(true)] out Sprite? sprite) => Cache.TryGetValue(id, out sprite);

    private static Sprite Load(string name)
    {
        using Stream stream = typeof(IconCache).Assembly.GetManifestResourceStream($"{name}.png")
            ?? throw new FileNotFoundException($"Missing embedded icon {name}.png");
        byte[] bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        Texture2D texture = new(2, 2, TextureFormat.RGBA32, false);
        texture.LoadImage(bytes);
        return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.zero);
    }
}

internal static class AmmoBackgroundColor
{
    // Keep item resolution and view updates separately measurable by a managed profiler.
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Apply(ItemView view)
    {
        if (!Settings.Current.ColorizeBackgrounds.Value) return;
        if (TryGet(GetItem(view), out Color color))
            ApplyColor(view, color);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Item? GetItem(ItemView view) => view.Item;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ApplyColor(ItemView view, Color color)
    {
        view.BackgroundColor = color;
        view.OriginalBackgroundColor = color;
        view.Animator.Init(color);
        view.UpdateColor();
    }

    public static bool TryGet(Item? item, out Color color)
    {
        color = default;

        var template = item switch
        {
            Ammo ammo => ammo.AmmoTemplate,
            AmmoBox box => box.GetCartridgeTemplate(),
            _ => null
        };
        if (template == null || template.PenetrationPower <= 0)
            return false;
        color = Settings.Current.GetArmorClassColor(template.GetPenetrationArmorClass());
        return true;
    }
}

internal sealed class AttributeDisplay
{
    // Only inspection and comparison on the Unity thread create these displays.
    private static readonly Dictionary<ConfigEntry<bool>, AttributeDisplay> Displays = new();

    internal static AttributeDisplay For(ConfigEntry<bool> setting, EItemAttributeId id, string? label)
    {
        if (!Displays.TryGetValue(setting, out var display))
        {
            display = new AttributeDisplay(setting, id, label);
            Displays.Add(setting, display);
        }
        return display;
    }

    // The cache retains these native delegates for the lifetime of the settings.
    private static readonly HashSet<IntPtr> DisplayPointers = new();
    internal static bool Owns(IntPtr display) => DisplayPointers.Contains(display);

    internal Il2CppSystem.Enum Id { get; }
    internal Il2CppSystem.Func<string>? Label { get; }
    internal Il2CppSystem.Func<EItemAttributeDisplayType> DisplayType { get; }

    private AttributeDisplay(ConfigEntry<bool> setting, EItemAttributeId id, string? label)
    {
        Id = Il2CppSystem.Enum.ToObject(Il2CppType.Of<EItemAttributeId>(), (int)id).Cast<Il2CppSystem.Enum>();
        if (label != null)
            Label = (Func<string>)(() => label);
        DisplayType = VisibilityFor(setting);
        DisplayPointers.Add(DisplayType.Pointer);
    }

    internal static Func<EItemAttributeDisplayType> VisibilityFor(ConfigEntry<bool> setting) => () =>
        setting.Value ? EItemAttributeDisplayType.Compact : EItemAttributeDisplayType.Special;
}

internal static class CompactAttribute
{
    public static bool TryGetId(ItemAttribute? attribute, out EItemAttributeId id)
    {
        id = default;
        return attribute?.Id is { } boxed && boxed.TryUnbox(out id);
    }

    public static ItemAttribute Create(ConfigEntry<bool> setting, EItemAttributeId id, string name, Func<float> @base, Func<string> value,
        string? displayName = null, Func<string>? tooltip = null,
        EItemAttributeLabelVariations labelVariations = default, bool lessIsGood = false)
    {
        var display = AttributeDisplay.For(setting, id, displayName);
        var attribute = new ItemAttribute(display.Id)
        {
            Name = name,
            Base = @base,
            StringValue = value,
            DisplayType = display.DisplayType,
            LabelVariations = labelVariations,
            LessIsGood = lessIsGood,
        };
        if (display.Label is not null)
            attribute.DisplayNameFunc = display.Label;
        if (tooltip != null)
            attribute.Tooltip = tooltip;
        return attribute;
    }
}

internal static class Tooltips
{
    public const string ArmorDamage = "Indicative value, actual durability loss also depends on penetration, armor class and material.";
    public const string FragmentationChance = "Indicative value, actual chance depends on the penetrated surface.";
    public const string RicochetChance = "World surfaces only, no effect on armor. Indicative value, actual chance depends on surface and impact angle.";
    public const string BlastDamage = "Per exposed body part within the inner blast radius. Falls off with distance and cover.";
    public static string FragmentsCount(int cap) => $"Indicative value, the game fires at most {cap} fragments per explosion.";
}

internal static class AmmoTemplateExtensions
{
    public static void AddExtraAttributes(this AmmoTemplate instance)
    {
        // EFT checks Base after construction. Skip rows it would discard before converting delegates.
        if (instance.ArmorDamage != 0)
            instance.SafelyAddQualityToList(CompactAttribute.Create(Settings.Current.ArmorDamage, AmmoAttributeIds.ArmorDamage,
                nameof(AmmoAttributeIds.ArmorDamage),
                () => instance.ArmorDamage,
                () => AmmoStats.ArmorDamage(instance.ArmorDamage),
                displayName: "Armor damage",
                tooltip: () => Tooltips.ArmorDamage));

        if (AmmoStats.HasModifier(instance.DurabilityBurnModificator))
            instance.SafelyAddQualityToList(CompactAttribute.Create(Settings.Current.DurabilityBurn, EItemAttributeId.DurabilityBurn,
                EItemAttributeId.DurabilityBurn.GetName(),
                () => instance.DurabilityBurnModificator - 1f,
                () => AmmoStats.Modifier(instance.DurabilityBurnModificator),
                labelVariations: EItemAttributeLabelVariations.Colored,
                lessIsGood: true));

        if (AmmoStats.HasModifier(instance.HeatFactor))
            instance.SafelyAddQualityToList(CompactAttribute.Create(Settings.Current.HeatFactor, EItemAttributeId.HeatFactor,
                EItemAttributeId.HeatFactor.GetName(),
                () => instance.HeatFactor - 1f,
                () => AmmoStats.Modifier(instance.HeatFactor),
                labelVariations: EItemAttributeLabelVariations.Colored,
                lessIsGood: true));

        if (instance.FragmentationChance != 0f)
            instance.SafelyAddQualityToList(CompactAttribute.Create(Settings.Current.FragmentationChance, AmmoAttributeIds.FragmentationChance,
                nameof(AmmoAttributeIds.FragmentationChance),
                () => instance.FragmentationChance,
                () => AmmoStats.Chance(instance.FragmentationChance),
                displayName: "Fragmentation chance",
                tooltip: () => Tooltips.FragmentationChance));

        if (instance.RicochetChance != 0f)
            instance.SafelyAddQualityToList(CompactAttribute.Create(Settings.Current.RicochetChance, AmmoAttributeIds.RicochetChance,
                nameof(AmmoAttributeIds.RicochetChance),
                () => instance.RicochetChance,
                () => AmmoStats.Chance(instance.RicochetChance),
                displayName: "Ricochet chance",
                tooltip: () => Tooltips.RicochetChance));

        if (instance.MalfMisfireChance != 0f)
            instance.SafelyAddQualityToList(CompactAttribute.Create(Settings.Current.MisfireChance, EItemAttributeId.MalfMisfireChance,
                EItemAttributeId.MalfMisfireChance.GetName(),
                () => instance.MalfMisfireChance,
                () => AmmoTemplate.MalfChancesKeys[AmmoStats.MisfireTier(instance.MalfMisfireChance, AmmoTemplate.MaxMalfMisfireChance)].Localized()));

        if (instance.MalfFeedChance != 0f)
            instance.SafelyAddQualityToList(CompactAttribute.Create(Settings.Current.FeedFailureChance, EItemAttributeId.MalfFeedChance,
                EItemAttributeId.MalfFeedChance.GetName(),
                () => instance.MalfFeedChance,
                () => AmmoTemplate.MalfChancesKeys[AmmoStats.FeedFailureTier(instance.MalfFeedChance, AmmoTemplate.MaxMalfFeedChance)].Localized()));

        if (AmmoStats.HasBlast(instance.HasGrenaderComponent, instance.MaxExplosionDistance))
            instance.AddExplosiveAttributes();
    }

    public static int GetPenetrationArmorClass(this AmmoTemplate instance)
    {
        var armorClasses = Singleton<GlobalConfiguration>.Instance.Armor.ArmorClass;
        return AmmoStats.PenetratedClass(instance.PenetrationPower, armorClasses, static c => c.Resistance);
    }

    private static void AddExplosiveAttributes(this AmmoTemplate instance)
    {
        if (instance.ExplosionStrength != 0f)
            instance.SafelyAddQualityToList(CompactAttribute.Create(Settings.Current.BlastDamage, EItemAttributeId.MaximumThrowDamage,
                "BlastDamage",
                () => instance.ExplosionStrength,
                () => instance.ExplosionStrength.ToString(),
                displayName: "Blast damage",
                tooltip: () => Tooltips.BlastDamage));

        instance.SafelyAddQualityToList(CompactAttribute.Create(Settings.Current.ExplosionRadius, EItemAttributeId.ExplosionDistance,
            EItemAttributeId.ExplosionDistance.GetName(),
            () => instance.MaxExplosionDistance,
            () => $"{instance.MinExplosionDistance} - {instance.MaxExplosionDistance} {"meters".Localized()}"));

        if (AmmoStats.HasFuseArming(instance.FuzeArmTimeSec))
            instance.SafelyAddQualityToList(CompactAttribute.Create(Settings.Current.FuseArming, EItemAttributeId.ExplosionDelay,
                "FuzeArmTime",
                () => instance.FuzeArmTimeSec,
                () => AmmoStats.FuseArming(instance.FuzeArmTimeSec, instance.InitialSpeed),
                displayName: "Fuse arming"));

        int fragments = instance.FragmentsCount;
        if (fragments == 0) return;

        instance.SafelyAddQualityToList(CompactAttribute.Create(Settings.Current.FragmentCount, EItemAttributeId.FragmentsCount,
            EItemAttributeId.FragmentsCount.GetName(),
            () => instance.FragmentsCount,
            () => Explosives.FragmentCount(instance.FragmentsCount),
            tooltip: () => Explosives.FragmentTooltip));

        foreach (ItemAttribute attribute in Explosives.CreateFragmentAttributes(fragments, instance.FragmentType))
            instance.SafelyAddQualityToList(attribute);
    }
}

internal static class ThrowWeapExtensions
{
    // The native grenade owns the delegate. Share the readout by template count so it never captures the item.
    private static readonly Dictionary<int, Func<string>> FragmentReadouts = new();

    private static Func<string> FragmentReadout(int count)
    {
        if (!FragmentReadouts.TryGetValue(count, out var readout))
        {
            int capturedCount = count;
            readout = () => Explosives.FragmentCount(capturedCount);
            FragmentReadouts.Add(count, readout);
        }
        return readout;
    }

    public static void AddExtraAttributes(this ThrowWeap instance)
    {
        int fragments = instance.FragmentsCount;
        foreach (ItemAttribute attribute in instance.Attributes)
        {
            if (!CompactAttribute.TryGetId(attribute, out var id))
                continue;
            if (id == EItemAttributeId.MaximumThrowDamage)
            {
                attribute.Tooltip = (Func<string>)(() => Tooltips.BlastDamage);
            }
            else if (id == EItemAttributeId.FragmentsCount)
            {
                attribute.StringValue = FragmentReadout(fragments);
                attribute.Tooltip = (Func<string>)(() => Explosives.FragmentTooltip);
            }
        }

        foreach (ItemAttribute attribute in Explosives.CreateFragmentAttributes(fragments, instance.FragmentType))
            instance.SafelyAddAttributeToList(attribute);
    }
}

internal static partial class Explosives
{
    private static readonly int FragmentCap = ExplosionSharedMethods.MAX_FRAGMENTS;
    public static readonly string FragmentTooltip = Tooltips.FragmentsCount(FragmentCap);
    public static string FragmentCount(int count) => AmmoStats.FragmentCount(count, FragmentCap);

    public static IEnumerable<ItemAttribute> CreateFragmentAttributes(int fragmentsCount, string? fragmentType)
    {
        if (fragmentsCount <= 0 || string.IsNullOrEmpty(fragmentType)
            || !Singleton<ItemFactory>.Instance.ItemTemplates.TryGetValue(fragmentType, out ItemTemplate template)
            || template is not AmmoTemplate fragment)
            return [];

        return CreateFragmentRows(fragment);
    }
}
