# Harmony patch inventory

MunitionsExpert patches **7 EFT client targets** on SPT 5.0 BE `64eb88e` (EFT 48982). Reading boxed attribute IDs requires `TryUnbox<EItemAttributeId>`, available in Il2CppInterop 1.6.25. BE `c8ab681` ships 1.6.19 and lacks this method. SPT’s `PatchManager` discovers and enables all seven `ModulePatch` classes. Each item view patch resolves the implementation declared on that view. A method with both a prefix and a postfix counts once. [Client registration](../Plugin.cs)

Before enabling patches, MunitionsExpert registers its three [custom attribute IDs](../MunitionsExpert.cs) on IL2CPP’s `EItemAttributeId` with the prefix `MunitionsExpert_`. For example, `MunitionsExpert_ArmorDamage` maps to `-7703`. Inspection labels and embedded icon names stay unchanged.

## Ammunition and throwable inspection

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `AmmoTemplatePatch` | `AmmoTemplate.GetCachedReadonlyQualities()` | Prefix + postfix | Records whether the cache was uninitialized (`_cachedQualities == null`) on entry. When EFT first builds it, adds the ammo attributes, including applicable wear, heat, malfunction and explosive readouts. [Patch](../AttributePatches.cs) · [Attribute definitions](../MunitionsExpert.cs) |
| `ThrowWeapPatch` | `ThrowWeap(string, ThrowWeapTemplate)` | Constructor postfix | Updates the blast-damage tooltip and fragment-count readout on existing throwable attributes even when **Blast damage** and **Fragment count** are off. Those switches control the added rows on explosive rounds. [Patch](../AttributePatches.cs) · [Throwable attributes](../MunitionsExpert.cs) |
| `CompactCharacteristicPanelPatch` | `CompactCharacteristicPanel.Show(ItemAttribute, SimpleTooltip, bool, int)` | Prefix | Registers embedded icons for armor damage, fragmentation chance and ricochet chance when the sprite table lacks the ID. Checking the boxed enum at the panel avoids reboxing it in an icon-getter detour. [Patch](../AttributePatches.cs) · [Icon cache](../MunitionsExpert.cs) |

Explosive rounds and throwables both gain fragment damage, penetration and armor damage when the fragment count is positive and the fragment type resolves to an ammo template. Each stat has its own switch under **Inspect Stats**. [Explosives](../MunitionsExpert.cs) reads `ExplosionSharedMethods.MAX_FRAGMENTS` once for both readouts, their tooltips and the setting description. A count of `30 (120)` means EFT caps the 120 fragments requested by the template at 30. [Readout calculations](../AmmoStats.cs) · [Settings](../Settings.cs)

## Ammunition background colors

On EFT build 48982, `GridItemView.UpdateStaticInfo()` inlines the base color assignment. MunitionsExpert patches the grid override directly. Stock EFT does not allow loose ammunition in quick slots, so those views need no color hook. [Patch targets](../BackgroundColorPatches.cs)

**Background Colors** is enabled by default. Ammo with zero or negative penetration keeps its stock color. For positive penetration, the mod selects the highest armor class whose resistance the round meets, falling back to **Unarmored**. Classes 6 and above share **Class 6+**. The numbers in the setting descriptions assume stock resistances. The calculation uses the current game configuration. [Class selection](../AmmoStats.cs) · [Settings](../Settings.cs) · [Boundary tests](../Tests/AmmoStatTests.cs)

The three item view postfixes call the same helper, which updates the current and original background colors, initializes the animator with that color, then calls EFT’s `UpdateColor()` to apply the current highlight state. [Color application](../MunitionsExpert.cs)

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `GridItemViewPatch` | `GridItemView.UpdateStaticInfo()` | Postfix | Reapplies the color when an inventory grid cell binds or refreshes its item. [Source](../BackgroundColorPatches.cs) |
| `SelectableSlotItemViewPatch` | `SelectableSlotItemView.UpdateStaticInfo()` | Postfix | Colors the selectable slot after its override assigns the slot background. [Source](../BackgroundColorPatches.cs) |
| `TextOnlySelectableSlotItemViewPatch` | `TextOnlySelectableSlotItemView.UpdateStaticInfo()` | Postfix | Colors the text-only slot after its own binding override. [Source](../BackgroundColorPatches.cs) |
| `EntityIconPatch` | `EntityIcon.Show(Item)` | Postfix | Applies the same penetration-class color to the handbook icon’s color panel. [Source](../BackgroundColorPatches.cs) |

## Verification

Rows with the same setting, ID and optional label reuse the boxed ID and native display delegates. **Armor damage** and **Fragment armor damage** share an ID but use separate settings. With the ammunition and grenade already loaded, enable only one setting, reopen both inspection panels, then reverse the settings. Check that each row follows its own switch and that rows without a custom label still use EFT's label.

The offline tests check for duplicate IDs and conflicts with the installed enum. For a runtime check, load ArmorExpert and MunitionsExpert in both orders. Use `Il2CppSystem.Enum.GetNames(Il2CppType.Of<EItemAttributeId>())` to verify that all stock entries and both sets of custom names survive. The generated managed enum only contains the stock entries.

Run `./build.ps1 -Test` from the checkout root. The compatibility tests check the generated native pointer fields for all seven patch targets, hook attributes, argument types (including inherited `__instance` types), the ammo cache prefix and postfix’s shared `__state`, and the three embedded icons. Separate tests check the armor-damage percentage calculation and exercise the fragment formatter with the cap read from the installed native game code. The IL2CPP getter requires a running client. In game, inspect a grenade above the cap and compare its count and tooltip with the native limit. [Build script](../build.ps1) · [Binding and icon tests](../Tests/ClientCompatibilityTests.cs) · [Native calculation tests](../Tests/GameCalculationTests.cs)

Grenades own their native inspection rows. Grenades with the same fragment count share a callback that captures only that count. Grenades and explosive rounds using the same fragment template share its damage, penetration and armor damage callbacks. The [offline regression test](../Tests/FragmentRowTests.cs) runs the [row factory](../FragmentRows.cs) with managed templates. It checks that the rows stay independent, share callbacks and reflect changes to the correct template. The [capture test](../Tests/ClientCompatibilityTests.cs) checks the compiled grenade callbacks for item references. [Throwable attributes](../MunitionsExpert.cs)
