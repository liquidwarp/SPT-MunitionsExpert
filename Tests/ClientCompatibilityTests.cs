using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using BepInEx.Configuration;
using EFT.InventoryLogic;
using Il2CppInterop.Common;
using Il2CppInterop.Common.Attributes;
using NUnit.Framework;

namespace Liquidwarp.MunitionsExpert.Tests;

public sealed class ClientCompatibilityTests
{
    private static readonly Assembly PluginAssembly = typeof(AmmoStats).Assembly;
    private readonly AssemblyLoadContext _context = AssemblyLoadContext.GetLoadContext(PluginAssembly)
        ?? throw new InvalidOperationException("Missing plugin assembly load context.");
    private readonly string _bepInEx = Path.Combine(
        AppContext.GetData("SPTPath") as string ?? throw new InvalidOperationException("Missing SPTPath."), "BepInEx");

    [OneTimeSetUp]
    public void UseInstalledAssemblies() => _context.Resolving += Resolve;

    [OneTimeTearDown]
    public void ReleaseResolver() => _context.Resolving -= Resolve;

    private Assembly? Resolve(AssemblyLoadContext context, AssemblyName name)
    {
        foreach (string folder in new[] { "interop", "core", @"plugins\sptushonka" })
        {
            string path = Path.Combine(_bepInEx, folder, name.Name + ".dll");
            if (File.Exists(path))
                return context.LoadFromAssemblyPath(path);
        }
        return null;
    }

    [Test]
    [NonParallelizable]
    public void DisabledBackgroundsReturnBeforeReadingTheView()
    {
        // Settings.Init needs Unity. Bind only the switch and restore the previous settings.
        var config = new ConfigFile(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()), false)
            { SaveOnConfigSet = false };
        var enabled = config.Bind("Background Colors", "Enabled", false, "");
        var settings = RuntimeHelpers.GetUninitializedObject(typeof(Settings));
        typeof(Settings).GetField("<ColorizeBackgrounds>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance)!
            .SetValue(settings, enabled);
        var current = typeof(Settings).GetProperty(nameof(Settings.Current))!;
        var previous = current.GetValue(null);
        try
        {
            current.SetValue(null, settings);
            // Any attempt to read view.Item on this path would throw.
            AmmoBackgroundColor.Apply(null!);
        }
        finally
        {
            current.SetValue(null, previous);
        }
    }

    [Test]
    public void ArmorDamageDisplaysHaveIndependentIdsAndSettings()
    {
        var config = new ConfigFile(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()), false)
            { SaveOnConfigSet = false };
        var ammo = config.Bind("Inspect Stats", "Armor damage", true, "");
        var fragment = config.Bind("Inspect Stats", "Fragment armor damage", false, "");
        Assert.That(AmmoAttributeIds.FragmentArmorDamage, Is.Not.EqualTo(AmmoAttributeIds.ArmorDamage));
        var ammoVisibility = AttributeDisplay.VisibilityFor(ammo);
        var fragmentVisibility = AttributeDisplay.VisibilityFor(fragment);
        Assert.That(ammoVisibility(), Is.EqualTo(EItemAttributeDisplayType.Compact));
        Assert.That(fragmentVisibility(), Is.EqualTo(EItemAttributeDisplayType.Special));

        ammo.Value = false;
        fragment.Value = true;
        Assert.That(ammoVisibility(), Is.EqualTo(EItemAttributeDisplayType.Special));
        Assert.That(fragmentVisibility(), Is.EqualTo(EItemAttributeDisplayType.Compact));
    }

    [Test]
    public void FragmentIdsReuseDirectHitIconsWithoutChangingStockIds()
    {
        Assert.That(AmmoAttributeIds.GetIconId(AmmoAttributeIds.FragmentDamage), Is.EqualTo(EItemAttributeId.MaxAmmoDamage));
        Assert.That(AmmoAttributeIds.GetIconId(AmmoAttributeIds.FragmentPenetration), Is.EqualTo(EItemAttributeId.AmmoPenetrationPower));
        Assert.That(AmmoAttributeIds.GetIconId(AmmoAttributeIds.FragmentArmorDamage), Is.EqualTo(AmmoAttributeIds.ArmorDamage));
        Assert.That(AmmoAttributeIds.GetIconId(EItemAttributeId.MaxAmmoDamage), Is.EqualTo(EItemAttributeId.Undefined));
        Assert.That(AmmoAttributeIds.GetIconId(EItemAttributeId.AmmoPenetrationPower), Is.EqualTo(EItemAttributeId.Undefined));
        foreach (var id in new[] { AmmoAttributeIds.ArmorDamage, AmmoAttributeIds.FragmentationChance, AmmoAttributeIds.RicochetChance })
            Assert.That(AmmoAttributeIds.GetIconId(id), Is.EqualTo(id));
    }

    [Test]
    public void InjectedAttributesHaveDistinctIdsOutsideTheInstalledEnum()
    {
        var stock = _context.LoadFromAssemblyName(new AssemblyName("Assembly-CSharp"))
            .GetType("EFT.InventoryLogic.EItemAttributeId") ?? throw new TypeLoadException("EFT.InventoryLogic.EItemAttributeId");
        var values = AmmoAttributeIds.GetEnumValues();
        Assert.That(values, Has.Count.EqualTo(6));
        Assert.That(values.Values, Is.Unique);
        foreach (var (name, value) in values)
        {
            Assert.That(stock.IsEnumDefined(name), Is.False, name);
            Assert.That(stock.IsEnumDefined(value), Is.False, name);
        }
        foreach (var field in typeof(AmmoAttributeIds).GetFields(BindingFlags.Public | BindingFlags.Static))
            Assert.That(values[$"MunitionsExpert_{field.Name}"], Is.EqualTo(field.GetRawConstantValue()));
    }

    [Test]
    public void AutoPatchInventoryMatchesTheVerifiedUiTargets()
    {
        // Use SPT's discovery rules without installing patches or initializing the game.
        var reflection = _context.LoadFromAssemblyName(new AssemblyName("SPTushonka.Reflection"));
        var manager = reflection.GetType("SPTushonka.Reflection.Patching.PatchManager", throwOnError: true)!;
        var discover = manager.GetMethod("GetPatches", BindingFlags.Instance | BindingFlags.NonPublic,
            [typeof(Assembly)]) ?? throw new MissingMethodException(manager.FullName, "GetPatches");
        var patches = (IEnumerable<Type>)discover.Invoke(RuntimeHelpers.GetUninitializedObject(manager), [PluginAssembly])!;
        var verified = typeof(ClientCompatibilityTests).GetMethod(nameof(PatchResolvesInstalledSignature))!
            .GetCustomAttributes<TestCaseAttribute>()
            .Select(test => PluginAssembly.GetType($"Liquidwarp.MunitionsExpert.{test.Arguments[0]}", throwOnError: true));
        Assert.That(patches, Is.EquivalentTo(verified), "Unexpected auto-patch. Check for eager template or constructor hooks.");
    }

    [TestCase("MunitionsIconPatch", "PatchPrefix", typeof(void), "EFT.UI.CompactCharacteristicPanel", "Show",
        "EFT.InventoryLogic.ItemAttribute", "EFT.UI.SimpleTooltip", "System.Boolean", "System.Int32")]
    [TestCase("MunitionsInspectPatch", "PatchPrefix", typeof(void), "EFT.UI.ItemSpecificationPanel", "RecreateAttributeBars")]
    [TestCase("MunitionsComparePatch", "PatchPrefix", typeof(void), "EFT.UI.ItemSpecificationPanel", "SyncCompareAttributes",
        "EFT.InventoryLogic.Item")]
    [TestCase("MunitionsCharacteristicsPatch", "PatchPrefix", typeof(void), "EFT.UI.CharacteristicsPanel", "Show",
        "EFT.InventoryLogic.Item", "EFT.InventoryLogic.Item")]
    [TestCase("EntityIconPatch", "PatchPostfix", typeof(void), "EFT.HandBook.EntityIcon", "Show",
        "EFT.InventoryLogic.Item")]
    [TestCase("GridItemViewPatch", "PatchPostfix", typeof(void), "EFT.UI.DragAndDrop.GridItemView", "UpdateStaticInfo")]
    [TestCase("SelectableSlotItemViewPatch", "PatchPostfix", typeof(void), "EFT.UI.DragAndDrop.SelectableSlotItemView", "UpdateStaticInfo")]
    [TestCase("TextOnlySelectableSlotItemViewPatch", "PatchPostfix", typeof(void), "EFT.UI.DragAndDrop.TextOnlySelectableSlotItemView", "UpdateStaticInfo")]
    public void PatchResolvesInstalledSignature(string patchName, string hookName, Type returnType,
        string declaringType, string methodName, params string[] parameters)
    {
        var patch = PluginAssembly.GetType($"Liquidwarp.MunitionsExpert.{patchName}", throwOnError: true)!;
        Assert.That(patch.BaseType?.FullName, Is.EqualTo("SPTushonka.Reflection.Patching.ModulePatch"));
        // Resolve the target without initializing Harmony or installing a detour.
        var lookup = patch.GetMethod("GetTargetMethod", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new MissingMethodException(patch.FullName, "GetTargetMethod");
        var target = lookup.Invoke(RuntimeHelpers.GetUninitializedObject(patch), null) as MethodInfo
            ?? throw new AssertionException($"{patchName} did not resolve {declaringType}.{methodName}");
        Assert.That(target.DeclaringType?.FullName, Is.EqualTo(declaringType));
        Assert.That(target.Name, Is.EqualTo(methodName));
        Assert.That(target.ReturnType, Is.EqualTo(returnType));
        Assert.That(Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod(target), Is.Not.Null);
        Assert.That(target.GetCustomAttribute<InlinedIntoAttribute>()?.Count ?? 0, Is.Zero,
            $"Check native callers that bypass {patchName}.");
        var targetParameters = target.GetParameters();
        Assert.That(targetParameters.Select(p => p.ParameterType.FullName), Is.EqualTo(parameters));

        var hooks = patch.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
            .Where(m => m.Name is "PatchPrefix" or "PatchPostfix").ToArray();
        Assert.That(hooks.Select(h => h.Name), Is.EquivalentTo(new[] { hookName }));
        var hook = hooks.Single();
        Assert.That(hook.CustomAttributes.Select(a => a.AttributeType.FullName),
            Does.Contain($"SPTushonka.Reflection.Patching.{hookName}Attribute"));
        foreach (var argument in hook.GetParameters())
        {
            var supplied = argument.Name switch
            {
                "__instance" when !target.IsStatic => target.DeclaringType,
                "__result" when returnType != typeof(void) => returnType.MakeByRefType(),
                _ => targetParameters.SingleOrDefault(p => p.Name == argument.Name)?.ParameterType
            };
            bool compatible = argument.Name == "__instance"
                ? argument.ParameterType.IsAssignableFrom(supplied)
                : argument.ParameterType == supplied;
            Assert.That(compatible, Is.True,
                $"{patchName}.{hookName}({argument.Name}) expects {argument.ParameterType}, {target.Name} supplies {supplied}");
        }
    }

    [TestCase("ArmorDamage.png")]
    [TestCase("FragmentationChance.png")]
    [TestCase("RicochetChance.png")]
    public void PluginEmbedsPngUnderIconCacheName(string name)
    {
        using var stream = PluginAssembly.GetManifestResourceStream(name)
            ?? throw new AssertionException($"Missing embedded icon {name}");
        byte[] header = new byte[8];
        stream.ReadExactly(header);
        Assert.That(header, Is.EqualTo(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }));
    }
}
