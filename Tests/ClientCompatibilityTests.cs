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
    public void ThrowableAttributeCallbacksDoNotRetainTheirOwner()
    {
        var item = _context.LoadFromAssemblyName(new AssemblyName("Assembly-CSharp"))
            .GetType("EFT.InventoryLogic.Item") ?? throw new TypeLoadException("EFT.InventoryLogic.Item");
        var captures = typeof(ThrowWeapExtensions).GetNestedTypes(BindingFlags.NonPublic)
            .SelectMany(t => t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic));
        Assert.That(captures.Where(field => item.IsAssignableFrom(field.FieldType)), Is.Empty,
            "The native grenade owns its callbacks. Capturing the item keeps both alive.");
    }

    [Test]
    public void ArmorDamageDisplaysShareAnIdButFollowIndependentSettings()
    {
        var config = new ConfigFile(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()), false)
            { SaveOnConfigSet = false };
        var ammo = config.Bind("Inspect Stats", "Armor damage", true, "");
        var fragment = config.Bind("Inspect Stats", "Fragment armor damage", false, "");
        var ammoDisplay = AttributeDisplay.For(ammo, AmmoAttributeIds.ArmorDamage, "Armor damage");
        var fragmentDisplay = AttributeDisplay.For(fragment, AmmoAttributeIds.ArmorDamage, "Fragment armor damage");
        Assert.That(fragmentDisplay, Is.Not.SameAs(ammoDisplay));
        var ammoVisibility = AttributeDisplay.VisibilityFor(ammo);
        var fragmentVisibility = AttributeDisplay.VisibilityFor(fragment);
        Assert.That(ammoVisibility(), Is.EqualTo(EItemAttributeDisplayType.Compact));
        Assert.That(fragmentVisibility(), Is.EqualTo(EItemAttributeDisplayType.Special));

        ammo.Value = false;
        fragment.Value = true;
        Assert.That(AttributeDisplay.For(ammo, AmmoAttributeIds.ArmorDamage, "Armor damage"), Is.SameAs(ammoDisplay));
        Assert.That(AttributeDisplay.For(fragment, AmmoAttributeIds.ArmorDamage, "Fragment armor damage"), Is.SameAs(fragmentDisplay));
        Assert.That(ammoVisibility(), Is.EqualTo(EItemAttributeDisplayType.Special));
        Assert.That(fragmentVisibility(), Is.EqualTo(EItemAttributeDisplayType.Compact));
    }

    [Test]
    public void InjectedAttributesHaveDistinctIdsOutsideTheInstalledEnum()
    {
        var stock = _context.LoadFromAssemblyName(new AssemblyName("Assembly-CSharp"))
            .GetType("EFT.InventoryLogic.EItemAttributeId") ?? throw new TypeLoadException("EFT.InventoryLogic.EItemAttributeId");
        var values = AmmoAttributeIds.GetEnumValues();
        Assert.That(values.Values, Is.Unique);
        foreach (var (name, value) in values)
        {
            Assert.That(stock.IsEnumDefined(name), Is.False, name);
            Assert.That(stock.IsEnumDefined(value), Is.False, name);
        }
        foreach (var field in typeof(AmmoAttributeIds).GetFields(BindingFlags.Public | BindingFlags.Static))
            Assert.That(values[$"MunitionsExpert_{field.Name}"], Is.EqualTo(field.GetRawConstantValue()));
    }

    [TestCase("CompactCharacteristicPanelPatch", "EFT.UI.CompactCharacteristicPanel", "Show",
        "EFT.InventoryLogic.ItemAttribute", "EFT.UI.SimpleTooltip", "System.Boolean", "System.Int32")]
    [TestCase("AmmoTemplatePatch", "EFT.InventoryLogic.AmmoTemplate", "GetCachedReadonlyQualities")]
    [TestCase("AmmoBoxInspectPatch", "EFT.UI.ItemSpecificationPanel", "RecreateAttributeBars")]
    [TestCase("ThrowWeapPatch", "EFT.InventoryLogic.ThrowWeap", ".ctor",
        "System.String", "EFT.InventoryLogic.ThrowWeapTemplate")]
    [TestCase("EntityIconPatch", "EFT.HandBook.EntityIcon", "Show",
        "EFT.InventoryLogic.Item")]
    [TestCase("GridItemViewPatch", "EFT.UI.DragAndDrop.GridItemView", "UpdateStaticInfo")]
    [TestCase("SelectableSlotItemViewPatch", "EFT.UI.DragAndDrop.SelectableSlotItemView", "UpdateStaticInfo")]
    [TestCase("TextOnlySelectableSlotItemViewPatch", "EFT.UI.DragAndDrop.TextOnlySelectableSlotItemView", "UpdateStaticInfo")]
    public void PatchResolvesInstalledSignature(string patchName, string declaringType, string methodName, params string[] parameters)
    {
        Type patch = PluginAssembly.GetType($"Liquidwarp.MunitionsExpert.{patchName}") ?? throw new TypeLoadException(patchName);
        Assert.That(patch.BaseType?.FullName, Is.EqualTo("SPTushonka.Reflection.Patching.ModulePatch"));
        // GetTargetMethod only inspects types. Skip the base constructor, which initializes Harmony.
        object instance = RuntimeHelpers.GetUninitializedObject(patch);
        var lookup = patch.GetMethod("GetTargetMethod", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new MissingMethodException(patchName, "GetTargetMethod");
        var target = lookup.Invoke(instance, null) as MethodBase
            ?? throw new AssertionException($"{patchName} did not resolve {declaringType}.{methodName}");
        Assert.That(Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod(target), Is.Not.Null,
            $"{patchName} must bind to a generated IL2CPP method with a native pointer field");
        Assert.That(target.DeclaringType?.FullName, Is.EqualTo(declaringType));
        Assert.That(target.Name, Is.EqualTo(methodName));
        Assert.That(target.GetCustomAttribute<InlinedIntoAttribute>()?.Count ?? 0, Is.Zero,
            $"Check native callers that bypass {patchName}.");
        var targetParameters = target.GetParameters();
        Assert.That(targetParameters.Select(p => p.ParameterType.FullName), Is.EqualTo(parameters));
        if (target is MethodInfo method)
        {
            string expectedReturn = patchName == "AmmoTemplatePatch"
                ? "Il2CppSystem.Collections.Generic.List`1[EFT.InventoryLogic.ItemAttribute]"
                : "System.Void";
            Assert.That(method.ReturnType.ToString(), Is.EqualTo(expectedReturn));
        }

        var hooks = patch.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
            .Where(m => m.Name is "PatchPrefix" or "PatchPostfix").ToArray();
        string[] expectedHooks = patchName switch
        {
            "AmmoTemplatePatch" => ["PatchPrefix", "PatchPostfix"],
            "CompactCharacteristicPanelPatch" or "AmmoBoxInspectPatch" => ["PatchPrefix"],
            _ => ["PatchPostfix"]
        };
        Assert.That(hooks.Select(h => h.Name), Is.EquivalentTo(expectedHooks));
        foreach (var hook in hooks)
        {
            Assert.That(hook.CustomAttributes.Select(a => a.AttributeType.FullName),
                Does.Contain($"SPTushonka.Reflection.Patching.{hook.Name}Attribute"));
            var arguments = hook.GetParameters();
            if (patchName == "AmmoTemplatePatch")
            {
                var state = arguments.Single(p => p.Name == "__state");
                bool prefix = hook.Name == "PatchPrefix";
                Assert.That(state.IsOut, Is.EqualTo(prefix));
                Assert.That(state.ParameterType, Is.EqualTo(prefix ? typeof(bool).MakeByRefType() : typeof(bool)));
            }
            foreach (var argument in arguments)
            {
                if (argument.Name == "__state" && patchName == "AmmoTemplatePatch") continue;
                var supplied = argument.Name == "__instance" && !target.IsStatic
                    ? target.DeclaringType
                    : targetParameters.SingleOrDefault(p => p.Name == argument.Name)?.ParameterType;
                Assert.That(argument.ParameterType.IsAssignableFrom(supplied), Is.True,
                    $"{patchName}.{hook.Name}({argument.Name}) expects {argument.ParameterType}, {target.Name} supplies {supplied}");
            }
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
