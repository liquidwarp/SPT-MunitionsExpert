# Harmony patch inventory

[MunitionsExpert](../Plugin.cs) registers six [custom attribute IDs](../MunitionsExpert.cs) on IL2CPP’s `EItemAttributeId`, then patches **8 client targets** on EFT 48982. The names use the `MunitionsExpert_` prefix, for example `MunitionsExpert_ArmorDamage` (`-7703`).

## Ammunition and throwable inspection

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `MunitionsInspectPatch` | `ItemSpecificationPanel.RecreateAttributeBars()` | Prefix | Prepares the inspected round, ammo box or grenade before EFT filters its rows. [Patch](../AttributePatches.cs) · [Row preparation](../AmmoAttributes.cs) |
| `MunitionsComparePatch` | `ItemSpecificationPanel.SyncCompareAttributes(Item)` | Prefix | Prepares the comparison item before EFT matches its attributes. [Patch](../AttributePatches.cs) |
| `MunitionsCharacteristicsPatch` | `CharacteristicsPanel.Show(Item, Item)` | Prefix | Prepares both items in the separate characteristics panel. [Patch](../AttributePatches.cs) |
| `MunitionsIconPatch` | `CompactCharacteristicPanel.Show(ItemAttribute, SimpleTooltip, bool, int)` | Prefix | Supplies missing icons for the six custom stats. Fragment rows reuse the corresponding direct-hit sprites. [Patch](../AttributePatches.cs) · [Icon mapping](../MunitionsExpert.cs) |

Explosive rounds and throwables show nonzero fragment damage, penetration and armor damage when the fragment count is positive and the fragment type resolves to an ammo template. Each stat has its own switch under **Inspect Stats**. [Explosives](../MunitionsExpert.cs) reads `ExplosionSharedMethods.MAX_FRAGMENTS` once for both readouts, their tooltips and the setting description. A count of `30 (120)` means EFT caps the 120 fragments requested by the template at 30. [Readout calculations](../AmmoStats.cs) · [Settings](../Settings.cs)

[Cartridge lookup](../AmmoBoxExtensions.cs) requires one slot filter with a single allowed ID. Loaded boxes use `StackSlot.Last`. Each inspection calls `GetCachedReadonlyQualities()` even when the cache is warm so other mods can adjust the returned rows. Only empty previews need to look up the filter ID in the template database. Both paths use the same per-round stats, tooltips, background color and settings as loose ammo.

## Ammunition background colors

On EFT build 48982, `GridItemView.UpdateStaticInfo()` inlines the base color assignment. MunitionsExpert patches the grid override directly. Stock EFT does not allow loose ammunition in quick slots, so those views need no color hook. [Patch targets](../BackgroundColorPatches.cs)

**Background Colors** is enabled by default. Ammo with zero or negative penetration keeps its stock color. For positive penetration, the mod selects the highest armor class whose resistance the round meets, falling back to **Unarmored**. Classes 6 and above share **Class 6+**. The numbers in the setting descriptions assume stock resistances. The calculation uses the current game configuration. [Class selection](../AmmoStats.cs) · [Settings](../Settings.cs) · [Boundary tests](../Tests/AmmoStatTests.cs)

With **Background Colors** disabled, the grid and selectable slot hooks return before reading `view.Item`. The handbook hook checks the same setting before resolving the color. When enabled, the three item view postfixes update the current and original background colors, initialize the animator with that color, then call EFT’s `UpdateColor()` to apply the current highlight state. [Color application](../MunitionsExpert.cs)

| Patch | Target | Hook | Feature |
| --- | --- | --- | --- |
| `GridItemViewPatch` | `GridItemView.UpdateStaticInfo()` | Postfix | Reapplies the color when an inventory grid cell binds or refreshes its item. [Source](../BackgroundColorPatches.cs) |
| `SelectableSlotItemViewPatch` | `SelectableSlotItemView.UpdateStaticInfo()` | Postfix | Colors the selectable slot after its override assigns the slot background. [Source](../BackgroundColorPatches.cs) |
| `TextOnlySelectableSlotItemViewPatch` | `TextOnlySelectableSlotItemView.UpdateStaticInfo()` | Postfix | Colors the text-only slot after its own binding override. [Source](../BackgroundColorPatches.cs) |
| `EntityIconPatch` | `EntityIcon.Show(Item)` | Postfix | Applies the same penetration-class color to the handbook icon’s color panel. [Source](../BackgroundColorPatches.cs) |

For profiling, `AmmoBackgroundColor.Apply` keeps the `GetItem` read and `ApplyColor` update in separate non-inlined methods. This lets a managed profiler distinguish wrapper resolution from visual updates. No profiler is required to use the mod.

## Row lifetime

EFT can populate many template caches while loading the menu. The mod waits for inspection or comparison to add wear, heat, malfunction and other [ammo readouts](../MunitionsExpert.cs). Loose rounds normally share the template’s native list. A round with its own list keeps its stock rows and receives the added stats as a group.

Boxes request the current list on every inspection. The [row merge](../AmmoAttributes.cs) keeps existing rows in order and appends new ones, whether the getter returns the template cache or a separate filtered list. EFT can rebuild a cache with new objects. Its nine built-in ammo stats are matched by ID and stock name. For clones of other rows, the merge checks the native boxed ID and the display, base value and text callbacks copied by `ItemAttribute.Clone()`.

EFT omits the tooltip when cloning an attribute. For explosive rounds and boxes, inspection sets the direct-hit explanation on the displayed damage row after merging. The fragment damage row has a separate ID.

The [inspection code](../AmmoAttributes.cs) treats any one of the mod’s shared display callbacks as evidence that the group is present. This survives managed wrapper replacement and leaves individual rows alone on refresh. The mod keeps no list of inspected items or templates.

EFT discards attributes whose base value is zero. MunitionsExpert checks the value before constructing a row or converting its callbacks. For heat and durability, a factor of 1 means zero change. Positive factors below 1 still show a reduction. The remaining rows go through EFT’s normal checks and read current values when displayed.

The Unity UI thread creates one display per setting on first use. Rows reuse its boxed ID and display delegates. [Fragment rows](../FragmentRows.cs) have separate IDs so EFT can distinguish them from direct hits during comparison.

| Registered name | ID | Icon source |
| --- | ---: | --- |
| `MunitionsExpert_FragmentDamage` | -7704 | `MaxAmmoDamage` |
| `MunitionsExpert_FragmentPenetration` | -7705 | `AmmoPenetrationPower` |
| `MunitionsExpert_FragmentArmorDamage` | -7706 | `MunitionsExpert_ArmorDamage` |

Grenades own their inspection rows. Inspection also updates the existing blast tooltip and fragment count even when **Blast damage** and **Fragment count** are off. Those switches control the added rows on explosive rounds. Grenades with the same fragment count share a callback capturing only that count. Explosive rounds and grenades using the same fragment template share its damage, penetration and armor damage callbacks. [Row factory](../FragmentRows.cs) · [Throwable attributes](../MunitionsExpert.cs)

## Verification

Run `./build.ps1 -Test` for [patch discovery, binding and icons](../Tests/ClientCompatibilityTests.cs), ID conflicts, [native calculations](../Tests/GameCalculationTests.cs), [cloned rows, rebuilt caches, late stock rows and explosive tooltips](../Tests/AmmoBoxTests.cs) and [fragment callback sharing](../Tests/FragmentRowTests.cs). The tests compare SPT’s discovered patches with the eight expected UI targets and verify hook attributes, signatures, native pointers and inlining metadata.

1. Compare a loaded box, its handbook preview and a loose round. Toggle a stat and reopen inspection. Each enabled row should appear once.
2. Inspect a fragmentation grenade before inspecting ammo. Check all three fragment icons, then compare two explosive ammo types. Verify direct-hit and fragment values line up separately. Toggle the two armor damage settings independently and check the count and tooltip on a grenade above the native fragment cap.
3. Load ArmorExpert and MunitionsExpert in both orders. Check stock and custom names with `Il2CppSystem.Enum.GetNames(Il2CppType.Of<EItemAttributeId>())`. The managed enum contains only stock entries.
4. Compare two ammo types before opening either separately. Check both columns and repeat with a box and an explosive round. Reopen the same items and check for duplicate rows.
5. With HitchScope retention enabled, compare the first menu snapshots from matched launches. Check MunitionsExpert delegate counts before inspection and after returning to the menu from repeated inspections of the same ammo types. Other mods can open a characteristics panel during startup.
