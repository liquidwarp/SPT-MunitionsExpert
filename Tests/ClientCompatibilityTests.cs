using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using NUnit.Framework;

namespace Liquidwarp.MunitionsExpert.Tests;

public sealed class ClientCompatibilityTests
{
    private static readonly Assembly PluginAssembly = typeof(AmmoStats).Assembly;
    private readonly AssemblyLoadContext _context = AssemblyLoadContext.GetLoadContext(PluginAssembly);
    private readonly string _bepInEx = Path.Combine((string)AppContext.GetData("SPTPath"), "BepInEx");

    [OneTimeSetUp]
    public void UseInstalledAssemblies() => _context.Resolving += Resolve;

    [OneTimeTearDown]
    public void ReleaseResolver() => _context.Resolving -= Resolve;

    private Assembly Resolve(AssemblyLoadContext context, AssemblyName name)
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
    public void InjectedAttributesHaveDistinctIdsOutsideTheInstalledEnum()
    {
        var stock = _context.LoadFromAssemblyName(new AssemblyName("Assembly-CSharp"))
            .GetType("EFT.InventoryLogic.EItemAttributeId", throwOnError: true);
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
    [TestCase("ThrowWeapPatch", "EFT.InventoryLogic.ThrowWeap", ".ctor",
        "System.String", "EFT.InventoryLogic.ThrowWeapTemplate")]
    [TestCase("EntityIconPatch", "EFT.HandBook.EntityIcon", "Show",
        "EFT.InventoryLogic.Item")]
    [TestCase("ItemViewPatch", "EFT.UI.DragAndDrop.ItemView", "UpdateStaticInfo")]
    [TestCase("GridItemViewPatch", "EFT.UI.DragAndDrop.GridItemView", "UpdateStaticInfo")]
    [TestCase("SelectableSlotItemViewPatch", "EFT.UI.DragAndDrop.SelectableSlotItemView", "UpdateStaticInfo")]
    [TestCase("TextOnlySelectableSlotItemViewPatch", "EFT.UI.DragAndDrop.TextOnlySelectableSlotItemView", "UpdateStaticInfo")]
    public void PatchResolvesInstalledSignature(string patchName, string declaringType, string methodName, params string[] parameters)
    {
        Type patch = PluginAssembly.GetType($"Liquidwarp.MunitionsExpert.{patchName}", throwOnError: true);
        Assert.That(patch.BaseType.FullName, Is.EqualTo("SPTushonka.Reflection.Patching.ModulePatch"));
        // GetTargetMethod only inspects types. Skip the base constructor, which initializes Harmony.
        object instance = RuntimeHelpers.GetUninitializedObject(patch);
        var lookup = patch.GetMethod("GetTargetMethod", BindingFlags.NonPublic | BindingFlags.Instance);
        var target = (MethodBase)lookup.Invoke(instance, null);
        Assert.That(target, Is.Not.Null);
        Assert.That(target.DeclaringType.FullName, Is.EqualTo(declaringType));
        Assert.That(target.Name, Is.EqualTo(methodName));
        Assert.That(target.GetParameters().Select(p => p.ParameterType.FullName), Is.EqualTo(parameters));
        if (target is MethodInfo method)
        {
            string expectedReturn = patchName == "AmmoTemplatePatch"
                ? "Il2CppSystem.Collections.Generic.List`1[EFT.InventoryLogic.ItemAttribute]"
                : "System.Void";
            Assert.That(method.ReturnType.ToString(), Is.EqualTo(expectedReturn));
        }

        // Harmony binds ordinary prefix/postfix arguments by name.
        var hooks = patch.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
            .Where(m => m.Name is "PatchPrefix" or "PatchPostfix").ToArray();
        Assert.That(hooks, Is.Not.Empty);
        foreach (var hook in hooks)
        {
            Assert.That(hook.CustomAttributes.Select(a => a.AttributeType.FullName),
                Does.Contain($"SPTushonka.Reflection.Patching.{hook.Name}Attribute"));
            foreach (var argument in hook.GetParameters().Where(p => !p.Name.StartsWith("__", StringComparison.Ordinal)))
                Assert.That(target.GetParameters().Any(p => p.Name == argument.Name && p.ParameterType == argument.ParameterType),
                    Is.True, $"{patchName} requires {argument.Name} on {target.Name}");
        }
    }

    [TestCase("ArmorDamage.png")]
    [TestCase("FragmentationChance.png")]
    [TestCase("RicochetChance.png")]
    public void PluginEmbedsPngUnderIconCacheName(string name)
    {
        using var stream = PluginAssembly.GetManifestResourceStream(name);
        Assert.That(stream, Is.Not.Null, name);
        byte[] header = new byte[8];
        stream.ReadExactly(header);
        Assert.That(header, Is.EqualTo(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }));
    }
}
