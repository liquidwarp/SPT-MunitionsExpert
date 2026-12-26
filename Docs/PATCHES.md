# Harmony patch inventory

[MunitionsExpert](../Plugin.cs) registers three [custom attribute IDs](../MunitionsExpert.cs) on IL2CPP’s `EItemAttributeId`, then patches **8 client targets** on EFT 48982. The names use the `MunitionsExpert_` prefix, for example `MunitionsExpert_ArmorDamage` (`-7703`).

## Ammunition and throwable inspection

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `AmmoTemplatePatch` | `AmmoTemplate.GetCachedReadonlyQualities()` | Prefix + postfix | Records whether the cache was uninitialized (`_cachedQualities == null`) on entry. When EFT first builds it, adds the ammo attributes, including applicable wear, heat, malfunction and explosive readouts. [Patch](../AttributePatches.cs) · [Attribute definitions](../MunitionsExpert.cs) |
| `AmmoBoxInspectPatch` | `ItemSpecificationPanel.RecreateAttributeBars()` | Prefix | Adds the round’s cached inspection rows before EFT filters them for display. Preserves existing box rows and skips rows already added on a previous inspection. [Patch](../AttributePatches.cs) · [Box lookup](../AmmoBoxExtensions.cs) |
| `ThrowWeapPatch` | `ThrowWeap(string, ThrowWeapTemplate)` | Constructor postfix | Updates the blast-damage tooltip and fragment-count readout on existing throwable attributes even when **Blast damage** and **Fragment count** are off. Those switches control the added rows on explosive rounds. [Patch](../AttributePatches.cs) · [Throwable attributes](../MunitionsExpert.cs) |
| `CompactCharacteristicPanelPatch` | `CompactCharacteristicPanel.Show(ItemAttribute, SimpleTooltip, bool, int)` | Prefix | Reads the boxed ID with `TryUnbox` and supplies missing icons for armor damage, fragmentation chance and ricochet chance. [Patch](../AttributePatches.cs) · [Icon cache](../MunitionsExpert.cs) |

Explosive rounds and throwables both gain fragment damage, penetration and armor damage when the fragment count is positive and the fragment type resolves to an ammo template. Each stat has its own switch under **Inspect Stats**. [Explosives](../MunitionsExpert.cs) reads `ExplosionSharedMethods.MAX_FRAGMENTS` once for both readouts, their tooltips and the setting description. A count of `30 (120)` means EFT caps the 120 fragments requested by the template at 30. [Readout calculations](../AmmoStats.cs) · [Settings](../Settings.cs)

Ammo packs and boxes must have one slot filter with a single allowed ID. Loaded boxes use `StackSlot.Last`. Each inspection calls `GetCachedReadonlyQualities()` even when the cache is warm so other mods can adjust the returned rows. Only empty previews need to look up the filter ID in the template database. Both paths use the same per-round stats, tooltips, background color and settings as loose ammo.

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

## Row lifetime

Rows with the same setting, ID and optional label share the boxed ID and display delegates. **Armor damage** and **Fragment armor damage** use one ID with independent settings.

Grenades own their inspection rows. Grenades with the same fragment count share a callback capturing only that count. Explosive rounds and grenades using the same fragment template share its damage, penetration and armor damage callbacks. [Row factory](../FragmentRows.cs) · [Throwable attributes](../MunitionsExpert.cs)

## Verification

Run `./build.ps1 -Test` for [binding and icons](../Tests/ClientCompatibilityTests.cs), ID conflicts, [native calculations](../Tests/GameCalculationTests.cs), [box contents and repeated inspection](../Tests/AmmoBoxTests.cs) and [fragment callback sharing](../Tests/FragmentRowTests.cs).

1. Compare a loaded box, its handbook preview and a loose round. Toggle a stat and reopen inspection. Each enabled row should appear once.
2. With ammo and a grenade already loaded, enable only one armor damage setting, then reverse them. Verify each row follows its own switch and keeps EFT’s label unless overridden. Inspect a grenade above the native fragment cap and check the count and tooltip.
3. Load ArmorExpert and MunitionsExpert in both orders. Check stock and custom names with `Il2CppSystem.Enum.GetNames(Il2CppType.Of<EItemAttributeId>())`. The managed enum contains only stock entries.
