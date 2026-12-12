# Harmony patch inventory

MunitionsExpert patches **8 EFT client targets** on SPT 5.0 BE `c8ab681` (EFT 48982). SPT’s `PatchManager.EnablePatches()` discovers four `ModulePatch` classes. Harmony’s `PatchAll` discovers `ItemViewPatch`, which targets four separate view methods. A method with both a prefix and a postfix counts once. [Client registration](../Plugin.cs)

Before enabling patches, MunitionsExpert registers its three [custom attribute IDs](../MunitionsExpert.cs) on IL2CPP’s `EItemAttributeId` with the prefix `MunitionsExpert_`. For example, `MunitionsExpert_ArmorDamage` maps to `-7703`. Inspection labels and embedded icon names stay unchanged.

## Ammunition and throwable inspection

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `AmmoTemplatePatch` | `AmmoTemplate.GetCachedReadonlyQualities()` | Prefix + postfix | Records whether the cache was uninitialized (`_cachedQualities == null`) on entry. When EFT first builds it, adds the ammo attributes, including applicable wear, heat, malfunction and explosive readouts. [Patch](../AttributePatches.cs) · [Attribute definitions](../MunitionsExpert.cs) |
| `ThrowWeapPatch` | `ThrowWeap(string, ThrowWeapTemplate)` | Constructor postfix | Updates the blast-damage tooltip and fragment-count readout on existing throwable attributes, then adds the available fragment stats. [Patch](../AttributePatches.cs) · [Throwable attributes](../MunitionsExpert.cs) |
| `CompactCharacteristicPanelPatch` | `CompactCharacteristicPanel.Show(ItemAttribute, SimpleTooltip, bool, int)` | Prefix | Registers embedded icons for armor damage, fragmentation chance and ricochet chance when the sprite table lacks the ID. Checking the boxed enum at the panel avoids reboxing it in an icon-getter detour. [Patch](../AttributePatches.cs) · [Icon cache](../MunitionsExpert.cs) |

## Ammunition background colors

On EFT build 48982, Il2CppInterop warns that `ItemView.UpdateStaticInfo()` is inlined into `GridItemView.UpdateStaticInfo()`. Grid refreshes therefore bypass the base postfix. MunitionsExpert patches the grid override directly, so stash tiles still receive their ammo color. The base postfix covers views that use the inherited implementation. [Patch targets](../BackgroundColorPatches.cs)

With colorization enabled, ammo with positive penetration power uses the configured color for its penetration class. Each of the four item views writes its own base color during binding. Their shared postfix updates the current and original background colors, initializes the animator with that color, then calls EFT’s `UpdateColor()` to apply the current highlight state. [Color selection](../MunitionsExpert.cs) · [Settings](../Settings.cs)

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `ItemViewPatch` | `ItemView.UpdateStaticInfo()` | Postfix | Applies the ammo color to views using the base item binding. [Source](../BackgroundColorPatches.cs) |
| `ItemViewPatch` | `GridItemView.UpdateStaticInfo()` | Postfix | Reapplies the color when an inventory grid cell binds or refreshes its item. [Source](../BackgroundColorPatches.cs) |
| `ItemViewPatch` | `SelectableSlotItemView.UpdateStaticInfo()` | Postfix | Colors the selectable slot after its override assigns the slot background. [Source](../BackgroundColorPatches.cs) |
| `ItemViewPatch` | `TextOnlySelectableSlotItemView.UpdateStaticInfo()` | Postfix | Colors the text-only slot after its own binding override. [Source](../BackgroundColorPatches.cs) |
| `EntityIconPatch` | `EntityIcon.Show(Item)` | Postfix | Applies the same penetration-class color to the handbook icon’s color panel. [Source](../BackgroundColorPatches.cs) |

## Verification

The offline tests check for duplicate IDs and conflicts with the installed enum. For a runtime check, load ArmorExpert and MunitionsExpert in both orders. Use `Il2CppSystem.Enum.GetNames(Il2CppType.Of<EItemAttributeId>())` to verify that all stock entries and both sets of custom names survive. The generated managed enum only contains the stock entries.

Run `./build.ps1 -Test` from the checkout root. The compatibility tests resolve the four SPT patch targets, check the four color-binding methods and verify the three embedded icons. Separate tests check the fragment cap and the armor-damage percentage calculation against the installed native game code. [Build script](../build.ps1) · [Binding and icon tests](../Tests/ClientCompatibilityTests.cs) · [Native calculation tests](../Tests/GameCalculationTests.cs)
