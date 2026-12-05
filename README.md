# Agriculture & Farming Expansion (v1.1.0)

> **Big Ambitions Official Modding SDK Mod** · Mono (`.NET Framework 4.7.2`) · Full **English & Thai** Localization · **Vanilla & RealLifeOverhaul (RLO)** Compatible

Bring full **Physical In-World Agriculture, Hydroponics, Orchards, Livestock, Food Processing, and Biosecurity** into **Big Ambitions**. Rent real Warehouse buildings, order physical racks, planters, animal pens, troughs, and processing machines from **AgriFarm Supply Co.**, hire real farm workers through Recruitment Agencies who physically walk (`NavMeshAgent`) between stations, consume real seeds/water/nutrients/feed from storage racks, and deposit harvested & processed `CargoInstance` boxes directly onto physical storage shelves for sale in Supermarkets and Fruit & Vegetable Stores.

> **Physical Gameplay Guarantee:** Zero "click button to produce" shortcuts. All crops, animal products, and processed foods require physical equipment placed in a real warehouse, real raw inputs in storage, time, utilities, and on-shift employees.

---

## Key Features / ฟีเจอร์หลัก

1. **8 Ownable Agricultural Business Types (`agrifarm:businesstype_*`)**
   - Established on `ba:buildingtype_warehouse` using Big Ambitions' native Business Creation & BizMan workflow (zero duplicate rent or payroll — seamlessly compatible with **Vanilla** and **RealLifeOverhaul**):
     - `Hydroponic Farm` · `Greenhouse Farm` · `Orchard` · `Poultry Farm` · `Dairy Farm` · `Livestock Farm` · `Agricultural Processing Facility` · `Farm Distribution Warehouse`

2. **Hydroponics & Indoor Orchards (`Data/crops.json`)**
   - **8 Hydroponic / Specialty Crops:** Lettuce, Spinach, Tomato, Cucumber, Strawberry, Bell Pepper, Basil, Mushroom (NFT, DWC, Drip, Vertical Farming, Mushroom Room).
   - **6 Perennial Orchard Trees:** Apple Tree, Orange Tree, Banana Tree, Grape Vine, Lemon Tree, Mango Tree (initial growth + recurring regrow cycles without re-consuming saplings).
   - **4 Quality Tiers (`Poor`, `Normal`, `Good`, `Premium`)** driven by Water Tanks, Nutrient Tanks, LED Grow Lights, Climate Control HVAC, Cleanliness, Equipment Condition, and Biosecurity.

3. **Livestock Welfare & Production (`Data/animals.json`)**
   - **6 Livestock Species:** Chicken (Eggs), Dairy Cow (Milk), Meat Cow (Beef), Pig (Pork), Dairy Goat (Goat Milk), Sheep (Wool) — all generating Manure by-products.
   - Real Feed (including vanilla `Popcorn Kernels` for poultry) & Water consumption from physical storage racks.
   - Animal Health & Pen Cleanliness welfare tracking; Meat animals strictly require an active physical **Butchery Station** in the facility.

4. **Food Processing & Organic Compost Loop (`Data/recipes.json`)**
   - **14 Recipes** across Washing & Sorting Lines, Industrial Juicers, Dairy Pasteurizers, Automated Packaging Lines, Butchery Stations, and Organic Compost Tumblers:
     - Bottled Milk, Farmhouse Cheese, Farm Fresh Yogurt, Apple/Orange/Grape Juice, Tomato Sauce, Packed Vegetables, Packed Fruit, Egg Cartons, Butchered & Packed Meat, Wool Yarn, and Manure → Organic Fertilizer.
   - Atomic multi-input validation guarantees zero partial deduction when any ingredient is missing.

5. **23 Physical 3D Equipment Items (`AgriFarm Supply Co.`)**
   - Order via Phone **Contacts → Furniture & Equipment → AgriFarm Supply Co.**, Furniture Stores, or Importers.
   - Procedural 3D prefabs (`FarmCustomModelBuilder`) with `NavMeshObstacle` footprints and live animations (ventilation fans, compost drum, processing machines).
   - `Farm Supply & Produce Rack` and `Farm Cold Storage Unit` clone native `StorageShelf` (`cargoCapacity > 0`) for full BizMan Logistics Manager compatibility.

6. **7 Native Farm Job Skills & In-World Employee Navigation**
   - Recruited through standard Recruitment Agencies: `Farm Worker`, `Greenhouse Technician`, `Orchard Worker`, `Livestock Worker`, `Production Operator`, `Packaging Worker`, `Farm Warehouse Worker`.
   - `FarmWorldController` guides real on-shift indoor `Employee` NavMeshAgents between active racks, pens, troughs, and machines.

7. **Pest, Disease & Biosecurity System**
   - Risk-driven outbreaks (`Aphids`, `Whiteflies`, `Spider Mites`, `Fungal Disease`, `Dirty Pen`, `Animal Illness`, `Ventilation Failure`) triggered by neglect/hygiene rather than arbitrary RNG.
   - Resolved by cleaning facilities/pens and applying real **Bio-Safe Pest Control Spray** from physical storage.

8. **Dynamic AI Farming Competitors & Shared Market (Section 23)**
   - 6 independent AI farming companies (`Budget Producer`, `Premium Grower`, `Hydroponics Specialist`, `Livestock Specialist`, `Integrated Agribusiness`, `Local Family Farm`) operating under real capital, premises rent, employee wages, and resource costs — zero free money or free products.
   - Shared supply/demand market elasticity, sales-based Market Share (`Company Sales / Total Market Sales * 100`), expansion, downsizing, bankruptcy closure after sustained losses, and live Market News (transparently labeled `[Simulated]`).

9. **Agricultural University & Professional Education System (Section 24)**
   - **40 Courses across 6 Departments** (`Agricultural Science`, `Horticulture & Hydroponics`, `Plant Protection`, `Livestock & Animal Science`, `Food Processing`, `Agribusiness Management`) + **4 Bachelor's Degree Programs**.
   - Full RLO-style gameplay flow via `EducationAdapter` (Vanilla standalone + RLO co-existence): prerequisites, timetable conflict checking, On-Campus physical attendance (`EducationDoorController`) & Online Classroom at Home Computers, progressive homework with deadlines/late penalties, farm-linked Practical Training, Midterm & Final Exams, A–F grading, GPA/Credits, Retakes, Merit Scholarships, and Education Loans.

10. **Farm Management Dashboard (`F8` or `FARM` button)**
   - 8 tabs: **Overview**, **Crops**, **Livestock**, **Processing**, **Biosecurity**, **Staff/Stock**, **Market/Rivals**, and **University**.

---

## Installation / วิธีติดตั้ง

1. Copy the built `AgricultureExpansion` folder (`AgricultureExpansion.dll`, `Data/`, and `Locales/`) to:
   ```text
   %USERPROFILE%\AppData\LocalLow\Hovgaard Games\Big Ambitions\ModsLocal\AgricultureExpansion\
   ```
2. Launch **Big Ambitions**, enable **Agriculture & Farming Expansion** in the Mods menu, and load or start a city.
3. Rent a **Warehouse**, open any Farm business type, call **AgriFarm Supply Co.** in your Phone Contacts to order equipment, and press **`F8`** (or click **`FARM`**) to open the Farm Management Dashboard.

---

## Building & Testing from Source

Requires `.NET SDK 7+` and a local installation of **Big Ambitions** (default `BigAmbitionsManagedDir`: `E:\Games\Big Ambitions\Big Ambitions_Data\Managed`).

```powershell
# Build Release DLL (net472)
dotnet build AgricultureExpansion\AgricultureExpansion.csproj -c Release

# Run automated unit tests (7 end-to-end scenarios covering POC A, B, C, Orchard, Processing, Save/Load)
dotnet run --project AgricultureExpansion.Tests\AgricultureExpansion.Tests.csproj -c Release
```

---

## Project Structure

```text
├── AgricultureExpansion/               # Main Mod project (net472)
│   ├── Data/                           # JSON configs (crops, animals, recipes, equipment, balance)
│   ├── Locales/                        # English & Thai localization (en.json, th.json)
│   └── Scripts/
│       ├── Biosecurity/                # Pest & disease risk engine and treatment
│       ├── Core/                       # ConfigLoader, SaveManager (agrifarm_save_v1), Coordinator
│       ├── Farming/                    # Hydroponics & Orchard growth and quality simulation
│       ├── Integration/                # Native Big Ambitions adapters, 3D models, NavMesh controller
│       ├── Livestock/                  # Animal welfare, feed/water, and production simulation
│       ├── Models/                     # Enums, config models, farm & station state, KPIs
│       ├── Plugin/                     # Mod entry points (InitLoad, CityLoad) & Mod Options
│       ├── Production/                 # Processing machine & compost atomic queues
│       ├── UI/                         # FarmDashboardUI (F8 / FARM button)
│       └── Utilities/                  # ModLogger, ModLoc, FarmIconGenerator
├── AgricultureExpansion.Tests/         # Standalone .NET 7 unit test runner (7/7 passing)
├── API_COMPATIBILITY_REPORT.md         # Verified Big Ambitions SDK APIs & RLO matrix
├── ASSET_REUSE_REPORT.md               # Vanilla item reuse audit & new asset justifications
├── IMPLEMENTATION_PLAN.md              # Architecture & phased delivery plan
├── CHANGELOG.md                        # Version history
└── Big_Ambitions_Agriculture_Farming_Expansion_Spec.md
```

---

## Documentation

- [API_COMPATIBILITY_REPORT.md](API_COMPATIBILITY_REPORT.md) — Verified Game APIs, Known Limitations & RLO Compatibility
- [ASSET_REUSE_REPORT.md](ASSET_REUSE_REPORT.md) — Vanilla Product & Equipment Reuse Mapping
- [IMPLEMENTATION_PLAN.md](IMPLEMENTATION_PLAN.md) — Technical Architecture & Roadmap
- [CHANGELOG.md](CHANGELOG.md) — Release History
