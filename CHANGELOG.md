# Changelog – Agriculture & Farming Expansion

## v1.0.0 (2026-12-04)
- **Phase 0:** Completed SDK & API Compatibility Audit (`API_COMPATIBILITY_REPORT.md`), Vanilla Asset Reuse Audit (`ASSET_REUSE_REPORT.md`), and Implementation Plan (`IMPLEMENTATION_PLAN.md`).
- **Core & Persistence:** Implemented versioned per-save JSON persistence (`agrifarm_save_v1`) in `SaveGameManager.Current.modData` with idempotent hourly/daily tick guards.
- **Business Types & Staff:** Registered 8 Farm Business Types on `ba:buildingtype_warehouse` and 7 Farm Job Skills in Recruitment Agencies.
- **Physical Equipment & 3D World:** Registered 23 physical equipment items with procedural 3D models (`FarmCustomModelBuilder`), `NavMeshObstacle` footprints, `AgriFarm Supply Co.` Phone Contact, and `FarmWorldController` employee walking/animation driver.
- **Simulation Systems:** Implemented Hydroponics & Orchard growth + quality tiers, Livestock welfare & production (with Butchery requirement for meat), atomic multi-input Processing & Compost queues, and Pest/Disease Biosecurity.
- **Products & Market:** Reused existing vanilla produce/seeds/resources first and registered 40 missing agricultural inputs/outputs into `ItemsGetter`, Showcase Shelves, Supermarkets, Fruit & Vegetable Stores, and Importers.
- **UI & Localization:** Added non-intrusive Farm Management Dashboard (`F8` / `FARM` button) with EN & TH localization.
- **Testing:** Added automated test suite (`AgricultureExpansion.Tests`) verifying all 7 core scenarios & POCs.
