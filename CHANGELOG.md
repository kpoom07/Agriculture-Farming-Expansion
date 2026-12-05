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
