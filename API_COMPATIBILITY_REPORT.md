# API Compatibility Report – Agriculture & Farming Expansion

> **Date:** 2026-12-04  
> **Game Install Path:** `E:\Games\Big Ambitions` (Mono backend, `Big Ambitions_Data\Managed\*.dll`)  
> **Target Compatibility:** Vanilla Big Ambitions + Real Life Overhaul (`RealLifeOverhaul v1.0.36.0`)  
> **Mod Namespace / ID:** `AgricultureExpansion` / prefix `agrifarm:` / Save key `agrifarm_save_v1`

---

## 1. Verified Native Game APIs (`BigAmbitions.*.dll`)

All APIs below were verified directly against the installed `Managed\*.dll` assemblies and working runtime mod patterns:

| System | Verified API / Type | Support Level | Implementation Strategy |
|---|---|---|---|
| **Mod Lifecycle** | `BAModAPI.IModBigAmbitions`, `[RegisterModClass]`, `[ModEntryOnInitializationLoad]`, `[ModEntryOnCityLoad]` | Full | Two entry points: `AgriFarmInitMod` (early business/item/options registration) and `AgriFarmCityMod` (city load, prefab cache, events, world controller, UI). |
| **Mod Options** | `BigAmbitions.Mods.OptionsService.Register`, `ModOptions` | Full | Configurable toggles/multipliers (pest frequency, growth speed, upkeep, shift requirement, debug logs). |
| **Save / Load** | `SaveGameManager.Current.modData` (`Dictionary<string, string>`), `SaveGameManager.MarkChange()`, `GlobalEvents.onSaveGame` | Full | Versioned JSON schema (`SchemaVersion = 1`) stored per-save under key `agrifarm_save_v1`. Safe when mod is disabled or RLO is toggled. |
| **Time Simulation** | `GlobalEvents.onNewHour`, `GlobalEvents.onNewDay`, `TimeHelper.CurrentDay`, `TimeHelper.CurrentHour` | Full | Tick-based simulation (hourly growth/care/processing + daily upkeep/spoilage/risk), never per-frame simulation. |
| **Economy & Ledger** | `GameManager.ChangeMoneySafe(float, TransactionInfo, int?, Address, bool, bool)` | Full | Single source of truth for money changes (livestock purchases, maintenance, utilities, compost/repair). Never duplicates native rent or native payroll. |
| **Business Types** | `BAModAPI.ModdingAPI.RegisterModBusinessType(BusinessType)`, `BusinessTypeHelper.GetData(...)` | Full | Register 8 dedicated farm/processing/warehouse business types (`agrifarm:businesstype_*`) targeting `ba:buildingtype_warehouse`, cloned from Vanilla Factory/Warehouse templates. |
| **Custom Items & Products** | `BigAmbitions.Items.ItemsGetter.RegisterModItem(Item)`, `UnregisterModItem`, `GetByName`, `AllItems` | Full | Reuse existing vanilla produce/seeds/resources first; register only missing farm supplies, produce, processed goods, and physical farm equipment under `agrifarm:itemname_*`. |
| **Physical Inventory / Cargo** | `BuildingRegistration.itemInstances`, `BuildingHelper.CountTotalResourcesInStock`, `ItemInstance.ReduceFromCargo`, `ItemInstance.TryToAddToCargo(CargoInstance)`, `ItemInstance.GetMaxCargoSize()`, `CargoInstance` | Full | Inputs (seeds, water, nutrients, feed, packaging, pest spray) are consumed atomically from physical storage shelves/pallets in the building. Harvested & processed outputs are deposited as real `CargoInstance` boxes into physical storage racks / cold storage in the building. |
| **Retail & Wholesale Integration** | `BusinessType.businessProducts`, `ShelfController.RegisterItemToShow`, `Item.itemsThatCanShowcase`, `ImportExportSettings.itemsAvailable`, `ProductMarketHelper.UpdateMarketDemand` | Full (Requires In-Game Visual Verification) | New retail farm products attach to `Supermarket`, `FruitAndVegetableStore`, and `FastFoodRestaurant` catalogs and showcase shelves; seeds/supplies/feed are added to Importers and Farm Supplier Contact. |
| **Supplier Ordering** | `ContractItemsForSaleService`, `Contact.GetContact`, `CallDialogFactory.RegisterDialog`, `FurnitureDeliveryContract` | Full | Dedicated Phone Contact (`AgriFarm Supply Co.`) + Furniture Store catalog injection so players order physical racks, pens, tanks, and processing machines via native delivery contracts. |
| **Employees & Skills** | `SaveGameManager.Current.EmployeeInstances`, `EmployeeInstance.IsWorking`, `isAbsent`, `SkillHelper.Skills`, `RecruitmentAgencySettings.availableEmployeeSkills` | Full (Via Reflection for SkillHelper) | Registers farm job skills (`Farm Worker`, `Greenhouse Technician`, `Orchard Worker`, `Livestock Worker`, `Production Operator`, `Packaging Worker`, `Warehouse Worker`) into Recruitment Agencies. Never creates fake employees or duplicate payroll. |
| **In-World 3D & Employee Navigation** | `ItemController`, `PrefabHelper.PrefabCache`, `Employee`, `UnityEngine.AI.NavMeshAgent`, `NavMeshObstacle`, `Animator` | Full | Procedural 3D prefabs (`FarmCustomModelBuilder`) with `NavMeshObstacle` footprints + `FarmWorldController` that guides real on-shift indoor `Employee` NavMeshAgents to active racks, pens, troughs, machines, and compost bins, playing animations. |
| **Smartphone UI** | Custom `UnityEngine.UI` Canvas + Hotkey (`F8`) + Floating Toggle Button | Partial (Fixed `AppName` Enum) | `AppName` is a fixed enum with no `RegisterSmartphoneApp` API; uses a non-intrusive dedicated Canvas dashboard that does not conflict with Vanilla or RLO phone apps. |

---

## 2. Known Limitations & Honest Disclosure

1. **Custom 3D AssetBundles:** Unity `2022.3.62f2` is not installed on this machine. Physical farm equipment uses procedural 3D meshes (`FarmCustomModelBuilder`) composed from native URP/HDRP materials cloned from game templates, with proper `NavMeshObstacle` footprints and animated child transforms.
2. **Per-Object 3D Raycast Click vs Station Selector:** Clicking arbitrary custom furniture in Big Ambitions triggers the native furniture context menu; station configuration (crop selection, recipe selection, toggle on/off, repair, pest treatment) is bound 1:1 to every physically placed `ItemInstance` GUID in the building and accessible in the Farm Dashboard's Station/Facility tabs (never instant-produce).
3. **Custom Delivery Trucks / Routes:** Big Ambitions does not expose a public custom vehicle routing API. Distribution uses the game's native Warehouse / BizMan Logistics Manager pipeline (`ba:buildingtype_warehouse` + real `CargoInstance` boxes on storage racks).
4. **Live In-Game Verification:** Automated C# unit tests verify all simulation math, atomic cargo transactions, save/load migration, pest/biosecurity lifecycles, and RLO isolation. In-game visual placement, employee pathing, and live retail shelf sales are marked **Implemented / Unit-Tested** until verified inside a running Big Ambitions session.

---

## 3. Real Life Overhaul (RLO) Compatibility Matrix

- **Detected RLO Version:** `RealLifeOverhaul v1.0.36.0` (optional — zero hard assembly reference).
- **Zero File Modification:** Never modifies or overwrites any file in `ModsLocal\RealLifeOverhaul\`.
- **Detection Mechanism:** Runtime read-only assembly scan (`AppDomain.CurrentDomain.GetAssemblies()`).
- **Isolation Guarantees:**
  - All BusinessType IDs use `agrifarm:businesstype_*` (never collides with Vanilla or RLO).
  - All Item IDs use `agrifarm:itemname_*` (never collides with Vanilla or RLO).
  - All Skill IDs use `agrifarm:skill_*` (never collides with Vanilla or RLO).
  - Native rent, payroll, hiring, and tax rules remain untouched so RLO rules apply transparently when installed and fall back cleanly to Vanilla when RLO is removed.
