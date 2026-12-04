# Implementation Plan – Agriculture & Farming Expansion

## Architecture Overview

Following the verified architecture of `AdvancedRDLab` and the core physical gameplay requirements in Section 22 of the specification:

```text
AgricultureExpansion/
├── AgricultureExpansion.csproj        # net472 C# mod assembly targeting Big Ambitions Managed DLLs
├── Data/
│   ├── crops.json                     # 8 Hydroponic crops + 6 Orchard trees (data-driven)
│   ├── animals.json                   # 6 Livestock species (Chicken, Dairy Cow, Meat Cow, Pig, Goat, Sheep)
│   ├── recipes.json                   # 11 Processing & Compost recipes (Raw -> Intermediate -> Finished)
│   ├── equipment.json                 # 23 Physical farm equipment definitions (footprint, power, maintenance)
│   └── balance.json                   # Economy, quality thresholds, pest risk, spoilage, and tick settings
├── Locales/
│   ├── en.json                        # Full English localization
│   └── th.json                        # Full Thai localization
└── Scripts/
    ├── Plugin/                        # AgriFarmMod.cs (Init + City mod entry points & ModOptions)
    ├── Core/                          # ConfigLoader, SaveManager, RuntimeContext, FarmScheduler
    ├── Models/                        # Enums, ConfigModels, FarmData, StationData, SaveData, Alerts
    ├── Farming/                       # CropSimulationService (Hydroponics + Orchard + Quality)
    ├── Livestock/                     # LivestockSimulationService (Feed/Water/Health/Cleanliness/Output)
    ├── Production/                    # ProcessingService (Recipes, Machine Queue, Compost/Waste)
    ├── Biosecurity/                   # PestAndDiseaseService (Risk calculation, Outbreaks, Treatment)
    ├── Economy/                       # FarmEconomyService (KPIs, Daily Upkeep, Utilities, Spoilage)
    ├── Integration/
    │   ├── Interfaces/                # IFarmWorldAdapter, IFarmEconomyAdapter, IFarmProductAdapter
    │   ├── GameBusinessTypeRegistrar  # Registers 8 Farm Business Types on ba:buildingtype_warehouse
    │   ├── GameSkillRegistrar         # Registers 7 Farm Job Skills into Recruitment Agencies
    │   ├── GameEquipmentRegistrar     # Registers 23 Physical Equipment items + Supplier Contact + Stores
    │   ├── GameProductAdapter         # Registers new Farm Products + Shelves + Store Catalogs + Market Demand
    │   ├── GameFarmWorldAdapter       # Scans placed stations, employees, consumes & deposits REAL CargoInstances
    │   ├── GameEconomyAdapter         # Safe GameManager.ChangeMoneySafe wrapper
    │   ├── FarmSupplierDialog         # Native Phone Call ordering dialog for AgriFarm Supply Co.
    │   ├── FarmCustomModelBuilder     # Procedural 3D prefabs + NavMeshObstacle footprints
    │   └── FarmWorldController        # In-world MonoBehaviour: employee NavMesh walking + station animations
    ├── UI/                            # FarmDashboardUI + FarmUiFactory (monitoring & config only, no instant produce)
    └── Utilities/                     # ModLogger, ModLoc, FarmIconGenerator, IdGenerator
```

## Phased Delivery & Verification

1. **Phase 0 – Audit & Plan:** `API_COMPATIBILITY_REPORT.md`, `ASSET_REUSE_REPORT.md`, `IMPLEMENTATION_PLAN.md` (Done).
2. **Phase 1 – Core Business, Config & Save:** 8 Business Types, 7 Farm Skills, Data-driven JSON configs, Schema v1 per-save persistence (`agrifarm_save_v1`).
3. **Phase 2 – Physical Hydroponics & Orchard MVP:** Placed Hydroponic/Vertical/Orchard stations consume real Seeds, Water, Nutrients, and Power; employees walk to stations; harvest deposits real `CargoInstance` boxes into physical storage racks.
4. **Phase 3 – Physical Livestock MVP:** Placed Chicken/Dairy/Livestock Pens + Feed/Water Troughs consume real Feed & Water; track Health, Cleanliness, Manure waste; deposit real Eggs, Milk, Wool, Manure into physical storage.
5. **Phase 4 – Processing, Compost & Biosecurity:** Placed Washing, Juicer, Pasteurizer, Packaging, Butchery, and Compost stations run recipes from real physical inventory; Pest/Disease risk engine generates alerts and requires real Pest Control Spray / Cleaning tasks.
6. **Phase 5 – Dashboard UI, Tests & Deployment:** Full multi-tab Farm Management Dashboard (zero instant-produce buttons), comprehensive xUnit/console test suite (`AgricultureExpansion.Tests`), clean build, and deployment to `ModsLocal\AgricultureExpansion`.
