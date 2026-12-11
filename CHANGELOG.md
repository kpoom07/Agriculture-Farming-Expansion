# Changelog – Agriculture & Farming Expansion

## v1.1.0 (2026-12-05)
- **Section 23 – Dynamic AI Farming Competitors & Market Competition:**
  - Added 6 AI competitor profiles (`Budget Producer`, `Premium Grower`, `Hydroponics Specialist`, `Livestock Specialist`, `Integrated Agribusiness`, `Local Family Farm`) with real cash balances, premises rent, staff wages, resource costs, production capacity, pricing reactions, expansion, downsizing, and closure after sustained losses (`CompetitorAIService`).
  - Added Shared Agricultural Market model with supply/demand price elasticity, sales-based Market Share calculation, Market News feed, and `Market/Rivals` Dashboard tab (transparently labeled `[Simulated]`).
- **Section 24 – Agricultural University & Professional Education System:**
  - Added `EducationAdapter` (Vanilla standalone + RLO read-only co-existence), 40 agricultural courses across 6 departments (`Data/courses.json`), and 4 Bachelor's Degree programs (`Data/degrees.json`).
  - Implemented full academic progression (`AgriUniversityService` + `AgriUniversityCampusController`): prerequisites, timetable conflict checks, On-Campus (`EducationDoorController`) & Online (Home Computer) attendance, progressive homework release & late penalties, farm-linked Practical Training, Midterm & Final Examinations, A–F grading, GPA/Credits, Retakes, Merit Scholarships, Education Loans, and balanced farm progression modifiers.
  - Added `University` tab to Farm Management Dashboard and class-start notifications.
- **Persistence & Testing:** Upgraded Save Schema to `v2` (with automatic `v1 → v2` migration) and expanded automated unit test suite to 9/9 passing scenarios.

## v1.0.0 (2026-12-04)
- **Phase 0:** Completed SDK & API Compatibility Audit (`API_COMPATIBILITY_REPORT.md`), Vanilla Asset Reuse Audit (`ASSET_REUSE_REPORT.md`), and Implementation Plan (`IMPLEMENTATION_PLAN.md`).
- **Core & Persistence:** Implemented versioned per-save JSON persistence (`agrifarm_save_v1`) in `SaveGameManager.Current.modData` with idempotent hourly/daily tick guards.
- **Business Types & Staff:** Registered 8 Farm Business Types on `ba:buildingtype_warehouse` and 7 Farm Job Skills in Recruitment Agencies.
- **Physical Equipment & 3D World:** Registered 23 physical equipment items with procedural 3D models (`FarmCustomModelBuilder`), `NavMeshObstacle` footprints, `AgriFarm Supply Co.` Phone Contact, and `FarmWorldController` employee walking/animation driver.
- **Simulation Systems:** Implemented Hydroponics & Orchard growth + quality tiers, Livestock welfare & production (with Butchery requirement for meat), atomic multi-input Processing & Compost queues, and Pest/Disease Biosecurity.
- **Products & Market:** Reused existing vanilla produce/seeds/resources first and registered 40 missing agricultural inputs/outputs into `ItemsGetter`, Showcase Shelves, Supermarkets, Fruit & Vegetable Stores, and Importers.
- **UI & Localization:** Added non-intrusive Farm Management Dashboard (`F8` / `FARM` button) with EN & TH localization.
- **Testing:** Added automated test suite (`AgricultureExpansion.Tests`) verifying all 7 core scenarios & POCs.

## Fix: animal pens/trough rendered pitch black
- Root cause: ApplyMaterial (FarmCustomModelBuilder.cs) set albedo texture slots to null on a cloned native material. Game uses HDRP (Unity.RenderPipelines.HighDefinition.Runtime.dll in Managed); a null albedo binds the shader default which can be black, so BaseColor x black = black. Metallic up to 1.0 without reflection probes also darkened metal parts.
- Fix: prefer HDRP/Lit material, assign Texture2D.whiteTexture to _BaseColorMap/_MainTex/_BaseMap, clear normal/mask/detail maps + disable their keywords, cap metallic at 0.45, set HDRP _EmissiveColor. Logs chosen shader once to Player.log.
- Pig pen: half-canopy roof is intentional (sleeping area); added 3 support posts so it no longer looks like a slipped lid.


## Native-style port zones + round animals
- FarmCustomModelBuilder.cs: AddPortZone() adds green drop-zone outline + blue flow triangle at every input/output port (like factory machines), registered in ItemController.directionIndicators so they show in Interior Designer.
- Animal figures (cows, bulls, pigs, hens) now built from spheres/capsules via _roundMode/AddRound instead of cubes.
- Pen requirements (water trough + feed trough + milking/butchery) unchanged and enforced via native red ! warning.


## Around-zone placement & nearby barn stations
- FarmCustomModelBuilder.cs: Added AddAroundSupportZone() drawing a bright green perimeter border + corner brackets around every main object (pens, crop stations, processing machines) with 1.65m padding, shown in Interior Designer via ItemController.directionIndicators.
- ProductionLineService.cs: SupportZonePaddingMeters = 1.65f so required support items (e.g., feed/water troughs, water/nutrient tanks) can be placed anywhere around the main object inside its green border; added MaxNearbyStationDistanceMeters = 7.50f so Milking Machine / Milk Tank and Butchery Station can be placed anywhere nearby without touching the pen.
- Locales (th.json, en.json): Updated native warning tooltip text to instruct placing around the object in the green zone / nearby within 7.5m.
- Tests: Added Test 19 verifying around-zone troughs and nearby milking/butchery radius.


## Fix: Native red (!) warning icon + hover tooltip & zero-lag layout tracking
- FarmCustomModelBuilder.cs: Added DirectionIndicators to ProtectedStaticCombineNames so green borders only show in Interior Designer (not baked into static meshes); populated EntityController.renderers with active custom visual renderers (fixes EntityController.HasAnyRendererVisible() returning false which suppressed native red ! warning icons) and set itemWarningIconOffset above each object.
- GameEquipmentRegistrar.cs: Set customCtrl.itemName = newItemName on cloned custom prefabs (previously remained ba:itemname_table1, causing AgriProductionLineRequirement to skip live controllers).
- AgriProductionLineRequirement.cs & ProductionLineService.cs: Added single-pass EvaluateAllClusterConnections() and switched live snapshot to BuildingManager.Instance.allItemControllers (zero FindObjectsOfType scene-scan overhead, O(1) cached lookup per requirement).
- FarmWorldController.cs: Switched layout change check to BuildingManager.Instance.allItemControllers and cached all ItemWarningIconManager instances (Normal + Blueprint mode) once to avoid frame drops/lag.


## Fix: Floating warning icon NRE & centered icon offset
- FarmWorldController.cs: Invoke ItemWarningIconManager.ReleaseAllIcons() before RefreshCurrentBuildingWarningIcons() and only refresh managers where _isVisible == true, then invoke UpdatePositions() immediately. Eliminates per-frame NullReferenceException in ItemWarningIconManager.UpdatePositions() caused by stale/destroyed ItemControllers that froze (!) icons floating on screen.
- FarmCustomModelBuilder.cs: Lowered itemWarningIconOffset to Clamp(footprint.y * 0.45f, 0.65f, 1.05f) so the red (!) icon stays centered directly on each pen/machine in isometric view.
- AgriProductionLineRequirement.cs: Initialized localizationArguments = Array.Empty<string>() instead of null for RequirementsOverlay compatibility.


## Fix: Enable native Missing Requirements hover tooltip details
- FarmCustomModelBuilder.cs: Set ctrl.simpleOverlayType |= SimpleOverlayType.Requirements on all custom equipment prefabs (cloned table1 template lacked this flag, causing SimpleOverlay to display only the item title without the Missing Requirements checklist).


## Fix: Ghost warning icon remaining after deleting/hiding object
- FarmCustomModelBuilder.cs: Attached zero-cost event-only AgriWarningIconCleaner component to custom equipment prefabs; OnDisable/OnDestroy immediately calls FarmWorldController.NotifyItemHiddenOrDestroyed(ctrl) -> ItemWarningIconManager.HideWarningIcon(ctrl).
- FarmWorldController.cs: Replaced RefreshCurrentBuildingWarningIcons() loop with explicit UpdateWarningIcon(ic) only for activeInHierarchy controllers so deleted/hidden Interior Designer items never leave ghost (!) icons behind.


## Fix: Standalone AgriWarningIconCleaner for all scenes & Blueprint Creator
- FarmCustomModelBuilder.cs: AgriWarningIconCleaner now independently caches ItemWarningIconManager instances (works even when FarmWorldController._isInsideFarm is false, e.g. Blueprint Creator or non-farm warehouses), immediately calls HideWarningIcon(_ctrl), and prunes any destroyed/inactive entries from _activeIcons so ItemWarningIconManager.UpdatePositions() never throws NullReferenceException.

