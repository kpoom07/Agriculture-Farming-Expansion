# Asset Reuse Report – Agriculture & Farming Expansion

> **Date:** 2026-12-04  
> **Policy:** Reuse existing Vanilla Big Ambitions items, models, and systems first; create new IDs/procedural 3D models only where Vanilla has no suitable equivalent.

---

## 1. Existing Vanilla Products Reused Directly (Zero Duplicate IDs)

Verified directly from `E:\Games\Big Ambitions\Big Ambitions_Data\StreamingAssets\locale\en.json`:

| Use Case | Reused Vanilla Item ID | Display Name | Notes |
|---|---|---|---|
| **Water Input** | `ba:itemname_water` | Water | Used for Hydroponics, Orchard irrigation, and Livestock drinking troughs. |
| **Lettuce Seed & Crop** | `ba:itemname_lettuceseeds` → `ba:itemname_lettuce` | Seeds (Lettuce) → Bag of Lettuce | Native produce & seed pair. |
| **Tomato Seed & Crop** | `ba:itemname_tomatoseeds` → `ba:itemname_tomato` | Seeds (Tomato) → Bag of Tomatoes | Native produce & seed pair. |
| **Bell Pepper Crop** | `ba:itemname_pepper` | Pepper | Native produce (new seed `agrifarm:itemname_pepperseeds` added). |
| **Apple Seed & Fruit** | `ba:itemname_appleseeds` → `ba:itemname_apple` | Seeds (Apple) → Bag of Apples | Native orchard pair. |
| **Banana Seed & Fruit** | `ba:itemname_bananaseeds` → `ba:itemname_banana` | Seeds (Banana) → Bag of Bananas | Native orchard pair. |
| **Grapes** | `ba:itemname_grapes` | Grapes | Native produce (new sapling `agrifarm:itemname_grapeseeds` added). |
| **Raw/Dairy Milk** | `ba:itemname_milk` | Milk | Used as Dairy Cow output and input for Bottled Milk / Cheese / Yogurt. |
| **Cheese** | `ba:itemname_cheese` | Cheese | Native dairy processing output. |
| **Tomato Sauce / Paste** | `ba:itemname_tomatopaste` | Tomato Paste | Native tomato processing output. |
| **Beef Output** | `ba:itemname_groundbeef` | Ground Beef | Native meat output from Meat Cow processing. |
| **Packaging (Box / Glass / Plastic)** | `ba:itemname_closedcardboardbox`, `ba:itemname_glass`, `ba:itemname_plastic` | Cardboard Box / Glass / Plastic | Used for packaging & bottling fallback where applicable. |
| **Poultry Feed Candidate** | `ba:itemname_cornkernels` | Popcorn Kernels | Accepted as valid poultry feed alongside `agrifarm:itemname_poultryfeed`. |

---

## 2. New Mod Products Added (With Justification)

| New Item ID | Display Name | Category | Justification (Not in Vanilla) |
|---|---|---|---|
| `agrifarm:itemname_spinachseeds` / `spinach` | Spinach Seeds / Fresh Spinach | Seeds / Fresh Vegetables | Not present in Vanilla catalog. |
| `agrifarm:itemname_cucumberseeds` / `cucumber` | Cucumber Seeds / Fresh Cucumber | Seeds / Fresh Vegetables | Not present in Vanilla catalog. |
| `agrifarm:itemname_strawberryseeds` / `strawberry` | Strawberry Seeds / Fresh Strawberries | Seeds / Fresh Vegetables | Not present in Vanilla catalog. |
| `agrifarm:itemname_basilseeds` / `basil` | Basil Seeds / Fresh Basil | Seeds / Fresh Vegetables | Not present in Vanilla catalog. |
| `agrifarm:itemname_mushroomspores` / `mushroom` | Mushroom Spores / Fresh Mushrooms | Seeds / Fresh Vegetables | Not present in Vanilla catalog. |
| `agrifarm:itemname_pepperseeds` | Bell Pepper Seeds | Seeds | Vanilla has `ba:itemname_pepper` but no pepper seeds. |
| `agrifarm:itemname_orangeseeds` / `orange` | Orange Sapling / Fresh Oranges | Seeds / Fresh Fruits | Vanilla only has `orangepeels`, not whole oranges. |
| `agrifarm:itemname_lemonseeds` / `lemon` | Lemon Sapling / Fresh Lemons | Seeds / Fresh Fruits | Not present in Vanilla catalog. |
| `agrifarm:itemname_mangoseeds` / `mango` | Mango Sapling / Fresh Mangoes | Seeds / Fresh Fruits | Not present in Vanilla catalog. |
| `agrifarm:itemname_grapeseeds` | Grape Vine Cuttings | Seeds | Vanilla has `ba:itemname_grapes` but no vine seeds. |
| `agrifarm:itemname_nutrientsolution` | Hydroponic Nutrient Solution | Farming Supplies | Required for Hydroponics loop; not in Vanilla. |
| `agrifarm:itemname_fertilizer` | Organic Fertilizer | Farming Supplies | Required for Orchard & Compost loop; not in Vanilla. |
| `agrifarm:itemname_poultryfeed` | Poultry Feed | Farming Supplies | Dedicated chicken feed (vanilla `cornkernels` also accepted). |
| `agrifarm:itemname_livestockfeed` | Livestock Hay & Feed | Farming Supplies | Required for Dairy Cow, Meat Cow, Goat, Sheep. |
| `agrifarm:itemname_pigfeed` | Pig Feed | Farming Supplies | Required for Pig farming. |
| `agrifarm:itemname_pestcontrol` | Bio-Safe Pest Control Spray | Farming Supplies | Required for Pest & Biosecurity treatment. |
| `agrifarm:itemname_emptybottle` | Empty Glass Bottle | Farming Supplies | Required for Bottled Milk & Fruit Juice recipes. |
| `agrifarm:itemname_eggcartonempty` | Empty Egg Carton | Farming Supplies | Required for Egg Sorting / Packing recipe. |
| `agrifarm:itemname_eggs` | Fresh Farm Eggs | Eggs & Dairy | Not present in Vanilla catalog. |
| `agrifarm:itemname_goatmilk` | Fresh Goat Milk | Eggs & Dairy | Not present in Vanilla catalog. |
| `agrifarm:itemname_pork` | Fresh Pork Cuts | Raw Meat | Not present in Vanilla catalog. |
| `agrifarm:itemname_wool` | Raw Wool Fleece | Animal By-products | Not present in Vanilla catalog. |
| `agrifarm:itemname_manure` | Organic Manure | Animal By-products | Required for Waste & Compost cycle. |
| `agrifarm:itemname_compost` | Rich Farm Compost | Animal By-products | Output of Compost Bin; converts to Fertilizer. |
| `agrifarm:itemname_bottledmilk` | Pasteurized Bottled Milk | Processed Food | Pasteurizer output. |
| `agrifarm:itemname_yogurt` | Farm Fresh Yogurt | Processed Food | Dairy processing output. |
| `agrifarm:itemname_fruitjuice` | Cold-Pressed Fruit Juice | Processed Food | Juicer output. |
| `agrifarm:itemname_packedfruit` | Packed Fresh Fruit | Processed Food | Packing Line output. |
| `agrifarm:itemname_packedveg` | Packed Fresh Vegetables | Processed Food | Packing Line output. |
| `agrifarm:itemname_eggcarton` | Packed Egg Carton (12x) | Processed Food | Egg Sorting / Packing output. |
| `agrifarm:itemname_packedmeat` | Packed Butchered Meat | Processed Food | Butchery / Packing output. |
| `agrifarm:itemname_yarn` | Spun Wool Yarn | Processed Food / Textile | Textile processing output. |

---

## 3. Physical Farm Equipment & 3D Asset Mapping

| Equipment ID | Display Name | Template / Reuse Method | Procedural 3D Visual (`FarmCustomModelBuilder`) |
|---|---|---|---|
| `hydroponic_rack` | Hydroponic Grow Rack (NFT/DWC/Drip) | Cloned from `ba:itemname_hydroponicplanter` or `ba:itemname_table1` | Custom 3-tier hydroponic rack with water trough, growing plants (animated growth scale), and overhead LED bar. |
| `vertical_rack` | Vertical Farming Tower | Cloned from `ba:itemname_table1` | Tall 5-tier industrial vertical farm rack with purple-white grow LEDs. |
| `water_tank` | Hydroponic Water Tank | Cloned from `ba:itemname_table1` | Blue cylindrical water reservoir tank with pump gauge. |
| `nutrient_tank` | Nutrient Dosing Tank | Cloned from `ba:itemname_table1` | Teal dosing tank with animated mixing indicator. |
| `led_grow_light` | Industrial LED Grow Light | Cloned from `ba:itemname_table1` | Overhead gantry frame with glowing full-spectrum LED panels. |
| `climate_control` | Climate Control HVAC Unit | Cloned from `ba:itemname_table1` | Industrial white/silver climate control cabinet with spinning fan blade. |
| `orchard_planter` | Indoor Orchard Planter Box | Cloned from `ba:itemname_garden` or `ba:itemname_table1` | Raised wooden planter box with growing fruit tree trunk & leafy canopy. |
| `irrigation_system` | Drip Irrigation Manifold | Cloned from `ba:itemname_table1` | Manifold pump & pipe hub for orchard watering. |
| `chicken_pen` | Poultry Coop & Nesting Pen | Cloned from `ba:itemname_table1` | Enclosed wire-frame coop with nesting boxes and animated poultry figures. |
| `dairy_cow_pen` | Dairy Cow Barn Stall | Cloned from `ba:itemname_table1` | Wooden barn stall with bedding, rail fence, and cow model. |
| `livestock_pen` | Livestock Barn Pen (Pig/Meat Cow/Goat/Sheep) | Cloned from `ba:itemname_table1` | Configurable livestock barn pen with rail fence & animal models. |
| `feed_trough` | Animal Feed Trough | Cloned from `ba:itemname_table1` | Long metal/wood feed trough showing fill level. |
| `water_trough` | Animal Water Trough | Cloned from `ba:itemname_table1` | Galvanized water trough with blue water surface. |
| `milking_machine` | Automated Milking Station | Cloned from `ba:itemname_table1` | Stainless steel milking parlor station with milk collection canister. |
| `ventilation_unit` | Barn Ventilation Fan | Cloned from `ba:itemname_table1` | Industrial exhaust fan housing with rotating blades. |
| `washing_sorting_station` | Produce Washing & Sorting Line | Cloned from `ba:itemname_table1` | Stainless steel wash basin + conveyor belt. |
| `juicer_machine` | Industrial Fruit Juicer | Cloned from `ba:itemname_table1` | Commercial fruit press with hopper & bottle filler. |
| `pasteurizer_machine` | Dairy Pasteurizer & Bottler | Cloned from `ba:itemname_table1` | Stainless steel twin-vat pasteurizer with temperature dial. |
| `packaging_machine` | Automated Packaging Line | Cloned from `ba:itemname_table1` | Packaging conveyor with sealing gantry. |
| `butchery_station` | Meat Processing & Packing Bench | Cloned from `ba:itemname_table1` | Hygienic stainless steel butchery & vacuum-sealing station. |
| `compost_bin` | Organic Compost Tumbler | Cloned from `ba:itemname_table1` | Rotating compost drum converting manure & crop waste into Compost/Fertilizer. |
| `farm_storage_rack` | Farm Supply & Produce Rack | **Direct Reuse** of Vanilla `StorageShelf` (`cargoCapacity > 0`) | Native `StorageShelf` so BizMan Logistics Manager & boxes work natively. |
| `farm_cold_storage` | Farm Cold Storage Rack | **Direct Reuse** of Vanilla `StorageShelf` / `IndustrialFridge` (`cargoCapacity > 0`) | Native `StorageShelf` with cold-storage spoilage reduction bonus. |
