# Changelog โ€“ Agriculture & Farming Expansion

## Unreleased
- **Operator Skill Production Bonus (`ProcessingService`, `FarmSimulationCoordinator`):**
  - Processing machine speed and output now scale with the average primary-skill % of on-shift operators (cleaners and drivers/warehouse logistics staff excluded). Defaults: speed ร—0.8 โ’ ร—1.6, output ร—1.0 โ’ ร—1.4 from 0% โ’ 100% skill. Compost bin is unaffected.
  - New `balance.json` keys: `processingSpeedMultiplier`, `processingOutputMultiplier`, `operatorSkillSpeedAtZero/AtMax`, `operatorSkillOutputAtZero/AtMax`. Fractional output carries over between batches.
  - Dashboard shows operator skill and the resulting multipliers; machine status notes show the per-batch bonus.

## v1.2.0 (2026-12-11)
- **Production Lines & Native Requirements (`ProductionLineService`, `AgriProductionLineRequirement`):**
  - Added connected multi-stage production lines (produce washing/bagging, dairy pasteurizer/bottle filler/cheese vat/yogurt tank, juicer/bottler, egg grading/packing, dedicated pig pen & butchery).
  - Added green around-zone placement borders (`1.65m` perimeter padding) and nearby milking/butchery radius (`7.50m`) shown in Interior Designer via `ItemController.directionIndicators`.
  - Enabled native red `(!)` warning icons and `SimpleOverlayType.Requirements` hover checklists with zero-lag `BuildingManager.Instance.allItemControllers` tracking and `AgriWarningIconCleaner` to eliminate ghost icons or NREs across all scenes and Blueprint Creator.
- **Farm-to-Warehouse Logistics & Pallet Shelf Support (`FarmWarehouseDispatchService`, `GameFarmWorldAdapter`):**
  - Added per-farm auto-dispatch to player Destination Warehouses or Import/Export wholesale selling, bounded by real assigned/parked delivery vehicle cargo capacity and driver availability, with 3 dispatch modes (`AllOutputs`, `KeepProcessingInputs`, `ProcessedOnly`).
  - Added full `ba:itemname_palletshelf` support (`ba:itemname_pallet` + `NestedCargoInstance` boxes) for warehouse deposits and automatic empty-pallet cleanup on withdrawal.
  - Fixed unscheduled farm delivery drivers / warehouse workers being reported as `0 on-shift` (`Waiting for on-shift driver`).
- **Retail Showcase Shelves (`GameProductAdapter`):**
  - Separated retail `ShowcaseTemplateItemIds` from prefab templates so **Fresh Pork** (`agrifarm:itemname_pork`), **Packed Butchered Meat** (`agrifarm:itemname_packedmeat`), and **Ground Beef** (`ba:itemname_groundbeef`) appear in both **Industrial Cooler** and **Industrial Freezer**.
  - Fixed **Fresh Goat Milk**, **Pasteurized Bottled Milk**, and **Cold-Pressed Fruit Juice** showcase shelf placement with automatic `ba:itemname_freshfood` fallback.
- **UI, RLO Integration & Physical Rival Farms:**
  - Mounted **Farm Manager** and **Agri University** natively inside Big Ambitions `FullMenu.appsContainer` & HUD phone bar with RLO-style UI layout (`Scripts/UI/RloClone/`).
  - Added soft-reflection RLO bridges (`RLOHiringBridge`, `RLOUniversityBridge`) and physical Rival Farm spawning/takeover/closure (`GameRivalFarmBuilder`).
  - Unified farm business type registration (`agrifarm:businesstype_farm_livestock`) with automatic legacy migration and native storage shelves policy.
- **3D Visuals & Materials (`FarmCustomModelBuilder`):**
  - Fixed pitch-black HDRP rendering on animal pens/troughs (`HDRP/Lit`, `Texture2D.whiteTexture`, capped metallic), added pig-pen canopy support posts, native-style port drop-zones, and rounded animal meshes.
- **Testing:** Expanded automated unit test suite to **20/20** passing scenarios.

## v1.1.0 (2026-12-05)
- **Section 23 โ€“ Dynamic AI Farming Competitors & Market Competition:**
  - Added 6 AI competitor profiles (`Budget Producer`, `Premium Grower`, `Hydroponics Specialist`, `Livestock Specialist`, `Integrated Agribusiness`, `Local Family Farm`) with real cash balances, premises rent, staff wages, resource costs, production capacity, pricing reactions, expansion, downsizing, and closure after sustained losses (`CompetitorAIService`).
  - Added Shared Agricultural Market model with supply/demand price elasticity, sales-based Market Share calculation, Market News feed, and `Market/Rivals` Dashboard tab (transparently labeled `[Simulated]`).
- **Section 24 โ€“ Agricultural University & Professional Education System:**
  - Added `EducationAdapter` (Vanilla standalone + RLO read-only co-existence), 40 agricultural courses across 6 departments (`Data/courses.json`), and 4 Bachelor's Degree programs (`Data/degrees.json`).
  - Implemented full academic progression (`AgriUniversityService` + `AgriUniversityCampusController`): prerequisites, timetable conflict checks, On-Campus (`EducationDoorController`) & Online (Home Computer) attendance, progressive homework release & late penalties, farm-linked Practical Training, Midterm & Final Examinations, Aโ€“F grading, GPA/Credits, Retakes, Merit Scholarships, Education Loans, and balanced farm progression modifiers.
  - Added `University` tab to Farm Management Dashboard and class-start notifications.
- **Persistence & Testing:** Upgraded Save Schema to `v2` (with automatic `v1 โ’ v2` migration) and expanded automated unit test suite to 9/9 passing scenarios.

## v1.0.0 (2026-12-04)
- **Phase 0:** Completed SDK & API Compatibility Audit (`API_COMPATIBILITY_REPORT.md`), Vanilla Asset Reuse Audit (`ASSET_REUSE_REPORT.md`), and Implementation Plan (`IMPLEMENTATION_PLAN.md`).
- **Core & Persistence:** Implemented versioned per-save JSON persistence (`agrifarm_save_v1`) in `SaveGameManager.Current.modData` with idempotent hourly/daily tick guards.
- **Business Types & Staff:** Registered 8 Farm Business Types on `ba:buildingtype_warehouse` and 7 Farm Job Skills in Recruitment Agencies.
- **Physical Equipment & 3D World:** Registered 23 physical equipment items with procedural 3D models (`FarmCustomModelBuilder`), `NavMeshObstacle` footprints, `AgriFarm Supply Co.` Phone Contact, and `FarmWorldController` employee walking/animation driver.
- **Simulation Systems:** Implemented Hydroponics & Orchard growth + quality tiers, Livestock welfare & production (with Butchery requirement for meat), atomic multi-input Processing & Compost queues, and Pest/Disease Biosecurity.
- **Products & Market:** Reused existing vanilla produce/seeds/resources first and registered 40 missing agricultural inputs/outputs into `ItemsGetter`, Showcase Shelves, Supermarkets, Fruit & Vegetable Stores, and Importers.
- **UI & Localization:** Added non-intrusive Farm Management Dashboard (`F8` / `FARM` button) with EN & TH localization.
- **Testing:** Added automated test suite (`AgricultureExpansion.Tests`) verifying all 7 core scenarios & POCs.
