using BepInEx.Configuration;
using System;
using UnityEngine;

namespace Liquidwarp.MunitionsExpert;

internal sealed class Settings
{
    private const string ColorsSection = "Background Colors";
    private const string StatsSection = "Inspect Stats";

    // Plugin.Load binds all entries before enabling any patches.
    public static Settings Current { get; private set; } = null!;
    public static void Init(ConfigFile config) => Current = new(config);

    public ConfigEntry<bool> ColorizeBackgrounds { get; }
    private ConfigEntry<Color>[] ArmorClassColors { get; }

    public ConfigEntry<bool> ArmorDamage { get; }
    public ConfigEntry<bool> DurabilityBurn { get; }
    public ConfigEntry<bool> HeatFactor { get; }
    public ConfigEntry<bool> FragmentationChance { get; }
    public ConfigEntry<bool> RicochetChance { get; }
    public ConfigEntry<bool> MisfireChance { get; }
    public ConfigEntry<bool> FeedFailureChance { get; }
    public ConfigEntry<bool> BlastDamage { get; }
    public ConfigEntry<bool> ExplosionRadius { get; }
    public ConfigEntry<bool> FuseArming { get; }
    public ConfigEntry<bool> FragmentCount { get; }
    public ConfigEntry<bool> FragmentDamage { get; }
    public ConfigEntry<bool> FragmentPenetration { get; }
    public ConfigEntry<bool> FragmentArmorDamage { get; }

    private Settings(ConfigFile config)
    {
        if (!TomlTypeConverter.CanConvert(typeof(Color)))
            TomlTypeConverter.AddConverter(typeof(Color), new TypeConverter
            {
                ConvertToString = (value, _) => "#" + ColorUtility.ToHtmlStringRGBA((Color)value),
                ConvertToObject = (text, _) => ColorUtility.TryParseHtmlString(text, out Color color)
                    ? color
                    : throw new FormatException($"Invalid RGBA color '{text}'."),
            });

        int order = 1000;
        ConfigEntry<T> Bind<T>(string section, string key, T defaultValue, string description) =>
            config.Bind(section, key, defaultValue,
                new ConfigDescription(description, null, new ConfigurationManagerAttributes { Order = order-- }));

        ConfigEntry<Color> BindColor(string key, Color defaultValue, string penetrates) =>
            Bind(ColorsSection, key, defaultValue, $"Background color of ammo with penetration {penetrates}.");

        ConfigEntry<bool> BindStat(string key, string description) => Bind(StatsSection, key, true, description);

        ColorizeBackgrounds = Bind(ColorsSection, "Enabled", true,
            "Color ammo icon backgrounds by armor class penetration.");
        ArmorClassColors = [
            BindColor("Unarmored", new Color32(120, 40, 135, 38), "< 10"),
            BindColor("Class 1", new Color32(0, 60, 170, 38), "< 20"),
            BindColor("Class 2", new Color32(0, 150, 150, 38), "< 30"),
            BindColor("Class 3", new Color32(70, 140, 0, 38), "< 40"),
            BindColor("Class 4", new Color32(170, 170, 0, 38), "< 50"),
            BindColor("Class 5", new Color32(140, 70, 0, 38), "< 60"),
            BindColor("Class 6+", new Color32(170, 20, 0, 38), ">= 60"),
        ];

        ArmorDamage = BindStat("Armor damage", $"Show armor damage percentage. {Tooltips.ArmorDamage}");
        DurabilityBurn = BindStat("Durability burn", "Show weapon durability burn modifier.");
        HeatFactor = BindStat("Heat", "Show weapon heat modifier.");
        FragmentationChance = BindStat("Fragmentation chance",
            $"Show chance for the bullet to fragment. {Tooltips.FragmentationChance}");
        RicochetChance = BindStat("Ricochet chance", $"Show chance for the bullet to ricochet. {Tooltips.RicochetChance}");
        MisfireChance = BindStat("Misfire chance", "Show misfire malfunction chance.");
        FeedFailureChance = BindStat("Feed failure chance", "Show feed failure malfunction chance.");
        BlastDamage = BindStat("Blast damage", $"Show explosion damage of explosive rounds. {Tooltips.BlastDamage}");
        ExplosionRadius = BindStat("Explosion radius", "Show explosion radius of explosive rounds.");
        FuseArming = BindStat("Fuse arming", "Show fuse arming time and distance of explosive rounds.");
        FragmentCount = BindStat("Fragment count", $"Show fragment count of explosive rounds. {Explosives.FragmentTooltip}");
        FragmentDamage = BindStat("Fragment damage", "Show fragment damage of explosive rounds and grenades.");
        FragmentPenetration = BindStat("Fragment penetration", "Show fragment penetration of explosive rounds and grenades.");
        FragmentArmorDamage = BindStat("Fragment armor damage",
            $"Show fragment armor damage of explosive rounds and grenades. {Tooltips.ArmorDamage}");
    }

    public Color GetArmorClassColor(int armorClass) =>
        ArmorClassColors[AmmoStats.ColorIndex(armorClass, ArmorClassColors.Length)].Value;
}
