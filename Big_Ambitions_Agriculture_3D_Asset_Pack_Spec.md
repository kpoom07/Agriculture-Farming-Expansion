# Big Ambitions – Agriculture & Farming Expansion
# Master 3D Asset Pack Design Specification (54 Models)

**Version:** 1.0  
**Status:** Master Production Specification & Concept Art Alignment  
**Target Game:** Big Ambitions (Vanilla + Real Life Overhaul Compatible)  
**Art Direction:** Stylized Realistic (Big Ambitions Industrial & Commercial Standard)  
**Reference Documents:**
- `Big_Ambitions_Hydroponics_Vertical_Rack_3D_Asset_Spec.md` (Prototype Standard)
- `Big_Ambitions_Agriculture_Farming_Expansion_Spec.md` (Gameplay & Simulation Spec)
- `ASSET_REUSE_REPORT.md` & `API_COMPATIBILITY_REPORT.md`
- `ConceptArt/Agriculture_Asset_Pack_Concept_Sheet_01.jpg` (First Concept Art Sheet)

---

## 1. วัตถุประสงค์และขอบเขตเอกสาร (Purpose & Scope)

เอกสารฉบับนี้ขยายมาตรฐานจากเอกสารต้นแบบ **Hydroponics Vertical Farming Rack (`HVR`)** เพื่อใช้เป็น **มาตรฐานการผลิตกลาง (Master 3D Production Bible)** สำหรับชุดโมเดลธุรกิจเกษตรกรรมและอุตสาหกรรมอาหารครบทั้ง **5 หมวดหลัก จำนวนรวม 54 โมเดล**

| หมวดหมู่ (Category) | รหัสหมวด | จำนวนเป้าหมาย | บทบาทหลักในเกม |
|---|---|---:|---|
| **1. Hydroponics & Greenhouse** | `HYD` | 12 | ระบบปลูกพืชไร้ดิน ชั้นปลูกแนวตั้ง ระบบน้ำ สารอาหาร และควบคุมสภาพแวดล้อม |
| **2. Farm Equipment** | `FEQ` | 10 | เครื่องเพาะเมล็ด ผสมปุ๋ย กรองน้ำ คัดแยก ล้าง ชั่งน้ำหนัก และบรรจุผลผลิต |
| **3. Livestock** | `LVS` | 10 | โรงเรือนสัตว์ปีก คอกปศุสัตว์ รางอาหาร/น้ำ เครื่องรีดนม และถังเก็บน้ำนมดิบ |
| **4. Food Processing** | `FPR` | 12 | สายพานแปรรูป เครื่องล้าง หั่น ผสม พาสเจอร์ไรซ์ ชีส โยเกิร์ต น้ำผลไม้ และบรรจุขวด |
| **5. Warehouse & Logistics** | `WHL` | 10 | ชั้นวางพาเลท ลังผลผลิต พาเลท รถลาก ตู้แช่เย็น จุดโหลดสินค้า และถังของเสีย |
| **รวมทั้งหมด** | — | **54** | ครอบคลุมตั้งแต่ต้นน้ำ (เพาะปลูก/ปศุสัตว์) กลางน้ำ (แปรรูป) ถึงปลายน้ำ (คลัง/กระจายสินค้า) |

> **ข้อสำคัญ (Critical Disclaimer):**  
> ภาพ `Agriculture_Asset_Pack_Concept_Sheet_01.jpg` เป็น **Concept Art สำหรับอ้างอิงรูปลักษณ์และภาษาการออกแบบ (Visual Language)** เท่านั้น ไม่ใช่ไฟล์โมเดล 3D สำเร็จรูปพร้อมนำเข้าเกม และสัดส่วนในภาพยังไม่ได้เทียบกับ Asset ต้นฉบับของ Big Ambitions โดยตรง ก่อนล็อกขนาดขั้นสุดท้าย (Final Lock) ต้องตรวจสอบ Bounding Box, ขนาด Grid, แกน Pivot, Shader (URP/HDRP) และ `NavMeshObstacle` จาก Prefab จริงในตัวเกม (`E:\Games\Big Ambitions`) ทุกครั้ง

---

## 2. มาตรฐานการออกแบบกลางร่วมกันทุกชิ้น (Global Production Standards)

ทุกโมเดลทั้ง 54 ชิ้นต้องปฏิบัติตามมาตรฐานเดียวกันเพื่อให้วางร่วมกันในอาคาร Warehouse / Factory ของเกมได้กลมกลืนเหมือนเป็น Asset ดั้งเดิมของ Big Ambitions

### 2.1 สรุปมาตรฐานหลัก

| รายการ | มาตรฐานที่บังคับใช้ | รายละเอียดเชิงเทคนิค |
|---|---|---|
| **Art Style** | Stylized Realistic แบบ Big Ambitions | รูปทรงอุตสาหกรรมสะอาดตา ขอบลบมุม (Bevel) จับแสงชัด อ่าน Silhouette ออกทันทีจากมุมกล้อง Isometric ไม่ทำสมจริงสกปรก (Gritty) หรือการ์ตูนสีสดเกินจริง |
| **Scale** | อิงขนาดตัวละครและ Grid ของเกม | อ้างอิงความสูงตัวละคร ~1.75–1.80 m, ความสูงโต๊ะทำงานมาตรฐาน ~0.85–0.90 m, ช่องทางเดินพนักงานขั้นต่ำ 0.80–1.00 m และหมุนวางได้ทีละ 90° |
| **Geometry** | Low–Medium Poly | เน้นรูปทรงหลักชัดเจน ซ่อนหน้าที่มองไม่เห็น ใช้ Normal/Decal แทนร่องน็อตเล็ก ๆ และใช้ Instancing กับชิ้นส่วนซ้ำ |
| **Texture** | PBR (Metallic / Roughness) | แยกวัสดุโลหะพ่นสี สแตนเลส พลาสติกด้าน ยาง และกระจกด้วยค่า Roughness/Metallic ที่ชัดเจน หลีกเลี่ยงตัวอักษรจิ๋วที่อ่านไม่ออกในมุมสูง |
| **Collision** | แยก Collision Mesh + `NavMeshObstacle` | ใช้ Box/Convex Hull อย่างง่าย แยกจาก Render Mesh และเว้นช่อง Workpoint ด้านหน้าไม่ให้บล็อกการเดินของ NPC |
| **Interaction** | กำหนดจุดใช้งานชัดเจน | ผูกกับ `ItemInstance` GUID ของอุปกรณ์จริง ใช้ดูสถานะ ตั้งค่าพืช/สูตรผลิต เปิด-ปิด และซ่อมบำรุง (**ห้ามกดปุ่มเสกผลผลิตทันที**) |
| **Input / Output** | กำหนดจุดรับวัตถุดิบและส่งสินค้า (`ANCHOR_*`) | กำหนด Empty Transform / Metadata สำหรับน้ำ ไฟฟ้า เมล็ด อาหารสัตว์ วัตถุดิบ สินค้าสำเร็จรูป และของเสีย |
| **NPC** | มีจุดยืนและจุดทำงาน (`WP_*`) | กำหนดจุดยืนหน้าเครื่อง หน้าแผงควบคุม จุดเติมวัตถุดิบ และจุดซ่อมบำรุง พร้อมทิศทางหันหน้า (`Forward`) เข้าหาเครื่อง |
| **Variants** | สีและระดับคุณภาพหลายแบบ | ใช้ Base Mesh ร่วมกัน แล้วสลับชุด Component / สี Accent / จำนวนชั้น เพื่อแบ่งรุ่น Basic, Standard, Pro และ Premium |

### 2.2 งบประมาณ Polygon แบ่งตามขนาดโมเดล (Polygon Budget Tiers)

อ้างอิงฐานจาก `HVR` Spec และแบ่งเป็น 4 ระดับตามความซับซ้อนของอุปกรณ์:

| Tier | ประเภทโมเดล | LOD0 (ใกล้) | LOD1 (กลาง) | LOD2 (ไกล) | Collision Mesh |
|---|---|---:|---:|---:|---:|
| **Tier S (Props)** | ลัง พาเลท ถาดปลูก ถังขยะ เครื่องชั่งเล็ก | 300 – 1,500 tris | 150 – 600 tris | 60 – 250 tris | 1–2 Boxes (12–24 tris) |
| **Tier M (Support)** | รางอาหาร ปั๊มน้ำ ถังเดี่ยว โต๊ะคัดแยก รถเข็น | 1,500 – 4,500 tris | 800 – 2,000 tris | 300 – 800 tris | 1–3 Boxes (12–36 tris) |
| **Tier L (Standard Machine)** | ชั้น NFT โต๊ะ DWC เครื่องล้าง เครื่องหั่น เครื่องผสม | 4,500 – 9,000 tris | 2,000 – 4,500 tris | 800 – 1,500 tris | 2–4 Boxes (24–48 tris) |
| **Tier XL (Hero Complex)** | Vertical Rack, เล้าไก่, สถานีรีดนม, เครื่องบรรจุขวด, จุดโหลดสินค้า | 8,000 – 15,000 tris | 3,500 – 7,000 tris | 1,000 – 2,500 tris | 3–6 Boxes (36–72 tris) |

> **หมายเหตุ:** หาก Pipeline การนำเข้า Mod ของเกมใช้ Single Mesh โดยไม่สลับ LOD อัตโนมัติ ให้ยึดงบประมาณกึ่งกลางระหว่าง **LOD0 ตอนต้น – LOD1 ตอนปลาย** (เช่น เครื่องจักรหลักไม่เกิน 5,000–7,500 tris) เพื่อป้องกัน FPS ตกเมื่อผู้เล่นวางเครื่องจักร 30–50 ชิ้นในโกดังเดียว

### 2.3 คลังวัสดุกลางที่ใช้ร่วมกันทั้งชุด (Shared Master PBR Material Library)

เพื่อควบคุม Art Style ให้เป็นหนึ่งเดียวตามภาพ Concept Art และเปิดทางให้ทำ Static/Dynamic Batching ลด Draw Calls จึงกำหนดคลังวัสดุกลาง 14 รายการสำหรับใช้ซ้ำทั่วทั้ง 54 โมเดล:

| Material ID | ชื่อวัสดุ | หมวดที่ใช้หลัก | Base Color / Albedo แนะนำ | Metallic / Roughness |
|---|---|---|---|---|
| `MAT_Metal_DarkGrey` | เหล็กโครงสร้างพ่นสีเทาเข้ม | `HYD`, `FEQ`, `WHL` | Charcoal Grey (`#3A3F45`) | Metallic 0.75 / Roughness 0.45 |
| `MAT_Metal_LightGrey` | โลหะพ่นสีเทาอ่อน/ขาวอุตสาหกรรม | `HYD`, `FEQ`, `FPR` | Cool Industrial Grey (`#C8CFD6`) | Metallic 0.60 / Roughness 0.40 |
| `MAT_Stainless_Brushed` | สแตนเลสเกรดอาหาร (Food-grade 304) | `LVS`, `FPR`, `FEQ` | Silver Neutral (`#D4DAE0`) | Metallic 0.90 / Roughness 0.28 |
| `MAT_Galvanized_Steel` | เหล็กชุบซิงค์/ตะแกรงกรง | `LVS`, `WHL` | Matte Zinc (`#A8B0B8`) | Metallic 0.80 / Roughness 0.52 |
| `MAT_Plastic_White` | พลาสติกขาวด้าน (ถาดปลูก/ราง NFT) | `HYD`, `FEQ` | Clean Matte White (`#ECEFF2`) | Metallic 0.00 / Roughness 0.55 |
| `MAT_HDPE_Tank` | พลาสติกถังน้ำ/สารอาหาร/ลังผลผลิต | `HYD`, `FEQ`, `WHL` | White / Blue (`#2B7BCB`) / Yellow / Green (`#4C9A2A`) | Metallic 0.00 / Roughness 0.42 |
| `MAT_PVC_Pipe` | ท่อน้ำและข้อต่อ PVC | `HYD`, `FEQ`, `LVS` | Schedule-80 Grey (`#6F7780`) / White | Metallic 0.00 / Roughness 0.38 |
| `MAT_Wood_Natural` | ไม้สน/ไม้พาเลท/โครงเล้าไก่ | `LVS`, `WHL` | Warm Pine / Crate Wood (`#B98B56`) | Metallic 0.00 / Roughness 0.68 |
| `MAT_Roof_AsphaltMetal` | หลังคาเล้าไก่ลอนสีเทาเข้ม | `LVS` | Slate Dark (`#363B40`) | Metallic 0.35 / Roughness 0.60 |
| `MAT_Rubber_Belt` | สายพานลำเลียง ล้อรถเข็น ซีลยาง | `FEQ`, `FPR`, `WHL` | Dark Rubber (`#232629`) | Metallic 0.00 / Roughness 0.78 |
| `MAT_Accent_Industrial` | สี Accent แยกหมวด/ระดับคุณภาพ | ทุกหมวด | Rack Orange (`#E86A17`), Rack Blue (`#1F5AA6`), Pallet Yellow (`#E5A91A`), Pump Blue (`#1E5B94`) | Metallic 0.45 / Roughness 0.38 |
| `MAT_LED_Grow` | หลอดไฟปลูกพืช Emissive | `HYD` | Soft White-Violet (`#E8C8FF`) | Emissive เฉพาะหน้าหลอด |
| `MAT_Screen_HMI` | หน้าจอแผงควบคุมดิจิทัล & Stack Light | `HYD`, `FEQ`, `LVS`, `FPR`, `WHL` | Dark Glass (`#141A21`) + UI Glow เล็กน้อย | Metallic 0.10 / Roughness 0.15 |
| `MAT_Foliage_Crop` | ต้นกล้า ผักใบ ผลผลิต และอาหารสัตว์ | `HYD`, `FEQ`, `LVS`, `FPR`, `WHL` | Fresh Lettuce Green (`#5BB336`) / Grain Gold (`#D2A24C`) | Metallic 0.00 / Roughness 0.65 |

### 2.4 Pivot, แกนพิกัด และโครงสร้าง Collection มาตรฐานใน Blender

ทุกไฟล์ `.blend` ต้องจัดโครงสร้างตามมาตรฐานเดียวกับ `HVR_VerticalFarmingRack`:
- **Origin / Pivot:** อยู่กึ่งกลาง Footprint ด้านล่างสุดระดับพื้น (`Z = 0` ใน Blender / `Y = 0` ใน Unity) ยกเว้นโคมไฟแขวนเพดานที่สามารถมี Variant Pivot ด้านบนหรือใช้ขาตั้งพื้น
- **Transform:** ต้อง `Apply All Transforms` (Scale = `1,1,1`, Rotation = `0,0,0`, ห้ามมี Negative Scale)
- **Naming Prefix:**
  - `SM_<CAT>_<Code>_<Part>` — Render Static Mesh (เช่น `SM_HYD_NFT_Frame`)
  - `ANIM_<CAT>_<Code>_<Part>` — ชิ้นส่วนเคลื่อนไหว (เช่น ใบพัด `ANIM_HYD_CLC_Fan`, พืชเติบโต `ANIM_HYD_NFT_Crops`)
  - `COL_<CAT>_<Code>_<Index>` — Collision Mesh แยกชิ้น
  - `WP_<CAT>_<Code>_<Role>` — จุดยืนและทิศทางทำงานของพนักงาน NPC
  - `ANCHOR_<CAT>_<Code>_<IO>` — จุดเชื่อมต่อ Input / Output ของระบบผลิต

---

## 3. การวิเคราะห์ภาพ Concept Art ชุดแรกและชุดชิ้นส่วน Modular ร่วม

### 3.1 การจับคู่วัตถุในภาพ Concept Art เข้ากับผังมาตรฐาน 54 โมเดล

จากการตรวจสอบภาพ `Agriculture_Asset_Pack_Concept_Sheet_01.jpg` เทียบกับเป้าหมาย 54 โมเดลใน Appendix A มีข้อสังเกตสำคัญเพื่อจัดระเบียบก่อนผลิตจริงดังนี้:

1. **กลุ่มที่ 1 ในภาพ (Hydroponics & Greenhouse):** แสดงโมเดลหลักครบทั้ง *NFT 3-Tier Rack*, *Vertical 5-Tier Rack (พร้อมตู้ไฟข้าง)*, *DWC Floating Raft Table + โคมไฟแขวน + ปั๊มใต้โต๊ะ* และ *ชุดถังขาว (Nutrient) + ถังน้ำเงิน (Water) + ปั๊มหอยโข่ง + ท่อ PVC* ซึ่งสามารถแตกชิ้นส่วนย่อยออกมาเป็น `Grow Light`, `Grow Tray`, `Water Pump` และ `Irrigation Pipe` ได้ทันทีโดยไม่ต้องปั้นซ้ำจากศูนย์
2. **การจัดหมวดของ Seedling Table และ Climate Controller:** ในภาพ Concept วาง *โต๊ะเพาะกล้าพร้อมไฟ LED* และ *ตู้แอร์อุตสาหกรรม (HVAC)* ไว้ภายใต้ป้าย `2. Farm Equipment` แต่ในบัญชีเป้าหมาย 54 ชิ้น (Appendix A) ทั้งสองรายการนี้อยู่ในหมวด **Hydroponics & Greenhouse (`HYD_07`, `HYD_08`)** เอกสารนี้จึงคงรหัสหมวดไว้ที่ `HYD` ตามโควตา 12 ชิ้น และเชื่อมโยงภาพอ้างอิงจากกรอบที่ 2 ของภาพ Concept อย่างชัดเจน
3. **ความต่อเนื่องของสายพานแปรรูป (`FEQ` ↔ `FPR`):** เครื่องคัดแยก/บรรจุกล่องในหมวด 2 และเครื่องล้าง/หั่น/บรรจุขวดในหมวด 4 มีความสูงสายพานและโครงขาสแตนเลสใกล้เคียงกันมาก จึงกำหนดมาตรฐาน **ความสูงหน้าสายพานร่วมกันที่ `0.85 m`** และความกว้างรางมาตรฐาน **`0.75 m`** เพื่อให้ผู้เล่นวางต่อกันเป็นสายการผลิต (Inline Production Line) ในโกดังได้อย่างสวยงาม
4. **พาเลทกระสอบวัตถุดิบในกลุ่มที่ 5:** ในภาพหมวด 5 มีทั้ง *ลังไม้*, *ลังพลาสติกสีเขียวซ้อนพาเลท* และ *กระสอบอาหารสัตว์/เมล็ดพันธุ์ซ้อนพาเลท* ซึ่งสามารถจัดเป็น Visual Cargo State ของ `Pallet` (`WHL_04`) และ `Storage Bin` (`WHL_03`) เพื่อใช้แสดงปริมาณสต็อกจริงในคลังสินค้า

### 3.2 ชิ้นส่วน Modular กลางที่สร้างครั้งเดียวแล้วใช้ซ้ำข้ามหมวด (`SHARED_KIT`)

ก่อนขึ้นโมเดลแยก 54 ชิ้น ให้ปั้นชุด **Modular Sub-Components 10 ชิ้น** นี้ก่อน เพราะนำไปประกอบได้มากกว่า 35 โมเดล:
1. `SHARED_FrameProfile_40mm` — เสาและคานเหล็กกล่อง/ฉากพร้อมขาปรับระดับ (`Support Feet`)
2. `SHARED_CasterWheel_Swivel` — ล้อเลื่อนอุตสาหกรรมพร้อมแป้นเบรก (ใช้กับรถเข็น กรงขนส่ง ถังขยะ)
3. `SHARED_ControlBox_HMI` — ตู้ควบคุมโลหะพร้อมหน้าจอมืด ปุ่มหยุดฉุกเฉิน และไฟสถานะ
4. `SHARED_StackLight_3Color` — เสาไฟสัญญาณสถานะ 3 สี เขียว/เหลือง/แดง (ปรากฏบนเครื่องจักรในภาพหมวด 2 และ 4)
5. `SHARED_GrowLight_Bar` — รางไฟ LED ขาวอมม่วงสำหรับติดตั้งใต้ชั้นหรือแขวนสลิง
6. `SHARED_CentrifugalPump` — มอเตอร์ปั๊มน้ำสีน้ำเงินพร้อมหน้าแปลนท่อ
7. `SHARED_PipeKit_PVC_SS` — ชุดท่อตรง ข้องอ 90° สามทาง วาล์วบอล และเกจวัดแรงดัน
8. `SHARED_ConveyorFrame_1m` — โครงสายพานสแตนเลส 1 เมตร ขาปรับระดับ และลูกกลิ้งหัว-ท้าย
9. `SHARED_Tray_Hydro` — ถาดปลูกขาวพร้อมฝาเจาะรูและก้อนผัก 3 ระยะ (ต้นกล้า / กำลังโต / พร้อมเก็บเกี่ยว)
10. `SHARED_ProduceCrate_Green` — ลังพลาสติกโปร่งสีเขียวมาตรฐานวางซ้อนบนพาเลทและบนสายพานได้พอดี

---

## 4. แผนการคัดแยก Vanilla Reuse vs การผลิตโมเดลใหม่ (Reuse Strategy)

ตามนโยบายของโปรเจกต์ (`ASSET_REUSE_REPORT.md` และ Appendix A) เราตรวจสอบรหัสไอเทมต้นฉบับจากไฟล์ตัวเกม Big Ambitions (`StreamingAssets\locale\en.json`) เพื่อจำแนกว่าชิ้นใดควร **Reuse ทันที**, **ใช้เป็นต้นแบบอ้างอิง/Reskin**, หรือ **ปั้นใหม่ทั้งหมด (New Custom Mesh)**:

| แนวทางผลิต | จำนวน | คำอธิบายและเหตุผลทางเทคนิค |
|---|---:|---|
| **A. Direct Vanilla Reuse / Reskin** | **7 ชิ้น** | ใช้ Prefab ของเกมโดยตรงหรือสลับสี/วัสดุ เพื่อให้ระบบ `StorageShelf` (`cargoCapacity`), พนักงานคลังสินค้า และ BizMan Logistics ทำงานได้ 100% โดยไม่พัง |
| **B. Hybrid / Vanilla-Referenced Custom** | **9 ชิ้น** | ปั้นโมเดลใหม่ตาม Concept Art แต่ยึดขนาด Footprint, ความสูงสายพาน และพฤติกรรม Prefab จากเครื่องจักรโรงงานเดิมของเกม (เช่น `ba:itemname_bottlingmachine`, `ba:itemname_conveyorbelt`, `ba:itemname_packagingmachine`) |
| **C. Modular Derivative Mesh** | **20 ชิ้น** | ประกอบและดัดแปลงจาก `SHARED_KIT` และโครงหลักของ Hero Mesh (ช่วยลดเวลาปั้นและลดขนาด Texture Memory) |
| **D. New Hero Custom Mesh** | **18 ชิ้น** | โมเดลเอกลักษณ์เฉพาะทางเกษตรกรรมที่ไม่มีในเกมเดิมเลย (เช่น ชั้นปลูกแนวตั้ง, โต๊ะ DWC, เล้าไก่, เครื่องรีดนม, ถังนมเย็น, ถังชีส) |
| **รวมทั้งหมด** | **54 ชิ้น** | ครบทุกหมวดโดยใช้ทรัพยากรการผลิตอย่างคุ้มค่าที่สุด |

### ตารางอ้างอิงรหัส Vanilla Asset จริงที่ตรวจสอบพบในเกม

| Vanilla Item ID | ชื่อในเกม | นำมาอ้างอิง / Reuse กับโมเดลในแผน |
|---|---|---|
| `ba:itemname_hydroponicplanter` | Hydroponic Planter | อ้างอิงขนาดตัวละครและ Shader ต้นไม้สำหรับ `HYD_01`–`HYD_03` |
| `ba:itemname_garden` / `ba:itemname_groundplant04` | Garden Workstation / Planter Box | อ้างอิงขนาดโต๊ะทำสวนและจุดยืนทำงานสำหรับ `HYD_07`, `HYD_12` |
| `ba:itemname_wallairconditionerinterior` | Air Conditioner | อ้างอิง Shader โลหะ/พัดลมสำหรับ `HYD_08` (Climate Controller) |
| `ba:itemname_conveyorbelt` / `conveyorbeltsplitter` | Conveyor Belt / Splitter | Reuse หรือเทียบขนาดรอยต่อสายพานสำหรับ `FPR_01`, `FEQ_05`–`FEQ_08` |
| `ba:itemname_foodcuttingmachine` | Food Cutting Machine | เทียบขนาดและโครงสร้างสำหรับ `FPR_03` (Cutter) |
| `ba:itemname_industrialblendingmachine` | Industrial Blending Machine | เทียบขนาดและมอเตอร์กวนสำหรับ `FPR_04` (Mixer) |
| `ba:itemname_bottlingmachine` | Bottling Machine | เทียบขนาดสายพานบรรจุขวดสำหรับ `FPR_09` (Bottle Filler) |
| `ba:itemname_packagingmachine` | Packaging Machine | เทียบขนาดเครื่องซีลและบรรจุหีบห่อสำหรับ `FEQ_08`, `FPR_10` |
| `ba:itemname_standingdigitalscale` | Standing Digital Scale | Reuse/ขยายฐานเป็นเครื่องชั่งผลผลิต `FEQ_09` (Crop Scale) |
| `ba:itemname_palletshelf` / `ba:itemname_storageshelf` | Pallet Shelf / Storage Shelf | **Direct Reuse แนะนำสูงสุด** สำหรับ `WHL_01` (Pallet Rack) เพื่อรองรับกล่อง `CargoInstance` จริง |
| `ba:itemname_pallet` / `decorativepallet01..03` | Pallet / Decorative Pallet | **Direct Reuse** สำหรับ `WHL_04` (Pallet) |
| `ba:itemname_fruitpallet` / `woodenproductcrate` | Fruit Pallet / Wooden Product Crate | อ้างอิงสัดส่วนลังผักผลไม้สำหรับ `WHL_02`, `WHL_03` |
| `ba:itemname_handtruck` / `handtruckspawner` / `flatbedspawnerstacked` | Hand Truck / Station / Flatbed | อ้างอิงระบบเข็นของจริงของผู้เล่นสำหรับ `WHL_05`, `WHL_06` |
| `ba:itemname_industrialfridge` / `industrialfreezer` | Industrial Fridge / Freezer | **Direct Reuse / Hybrid** สำหรับ `WHL_07` (Cold Storage Unit) |
| `ba:itemname_trashbin` / `ba:itemname_recyclebin` | Trash Bin / Recycle Bin | **Reskin Reuse** สำหรับ `WHL_10` (Waste Bin) |

---

## 5. บัญชีสเปกรายละเอียดครบทั้ง 54 โมเดล (Master 54-Asset Catalog)

> **หมายเหตุการอ่านตาราง:**  
> - ขนาด **Blockout (W × D × H)** มีหน่วยเป็นเมตร (`กว้าง × ลึก × สูง`) สำหรับตั้งต้นใน Blender ก่อนปรับเข้า Grid จริงของเกม  
> - **Workpoints (`WP_*`)** ระบุตำแหน่งที่ NPC เดินมายืนนอกขอบเขต Collision (ระยะห่างจากหน้าเครื่อง ~0.45–0.60 m)  
> - **Anchors (`ANCHOR_*`)** ระบุชนิด Input (`IN:`) และ Output (`OUT:`) สำหรับผูกกับ Simulation Logic ของ Mod

---

### 5.1 หมวดที่ 1: Hydroponics & Greenhouse (เป้าหมาย 12 โมเดล)

อ้างอิงภาพ Concept กลุ่มที่ 1 (และกลุ่มที่ 2 บางส่วนสำหรับโต๊ะเพาะกล้าและเครื่องควบคุมอากาศ):

| รหัส | ชื่อโมเดล (EN / TH) | อ้างอิง Concept / Mod ID | แนวทางผลิต & Tier | ขนาด Blockout (W×D×H) | Collision & NavMesh | NPC Workpoints (`WP_*`) | Input / Output (`ANCHOR_*`) | Variants แนะนำ |
|---|---|---|---|---|---|---|---|---|
| `HYD_01` | **Vertical Rack**<br>ชั้นปลูกไฮโดรโปนิกส์แนวตั้ง | ภาพหมวด 1 (#2 ชั้นสูง 5 ระดับ + ตู้ควบคุมข้าง)<br>Mod: `vertical_rack` | **New Hero Mesh** (ต้นแบบ `HVR`)<br>Tier XL | `2.00 × 1.20 × 2.20 m`<br>(รุ่น Compact: `1.40 × 1.00 × 2.35 m`) | แยก `COL_Main`, `COL_Tank`, `COL_Control`; เว้นหน้าโล่ง 0.85 m | `WP_Front_L` (ตรวจพืช)<br>`WP_Front_R` (เก็บเกี่ยว)<br>`WP_Control` (ตั้งค่า)<br>`WP_Service` (ซ่อม/เติมน้ำ) | `IN:` Seed, Water, Nutrient, Power<br>`OUT:` Harvest, Waste | Basic (3 ชั้น), Standard (4 ชั้น), Pro (5 ชั้น), Premium (ปิดกระจกคุมอากาศ), Empty |
| `HYD_02` | **NFT Rack**<br>ชั้นปลูกรางน้ำหมุนเวียน | ภาพหมวด 1 (#1 ชั้นแนวกว้าง 3 ระดับ โครงเหล็กเทา)<br>Mod: `hydroponic_rack` | **Modular Hero**<br>(ใช้เสา/ไฟร่วมกับ `HYD_01`)<br>Tier L | `2.20 × 1.00 × 1.85 m` | Box เดียวครอบโครงหลัก `2.20 × 1.00 × 1.85 m` | `WP_Front_L` (ปลูก/ตรวจ)<br>`WP_Front_R` (เก็บเกี่ยว)<br>`WP_SidePipe` (เช็กท่อ) | `IN:` Seed, Water, Nutrient, Power<br>`OUT:` Harvest, Waste | 2 ชั้นประหยัด, 3 ชั้นมาตรฐาน, 4 ชั้นความจุสูง; สีโครงเทาอ่อน/เทาเข้ม |
| `HYD_03` | **DWC Table**<br>โต๊ะปลูกระบบรากแช่น้ำลึก | ภาพหมวด 1 (#3 อ่างปลูกขาตั้งเหล็ก + ปั๊มน้ำด้านล่าง) | **New Hero Mesh**<br>Tier L | `2.20 × 1.20 × 0.95 m` | Box ครอบอ่างและโครงขา (รวมปั๊มใต้โต๊ะอยู่ในกรอบเดียว ไม่ยื่นเกะกะ) | `WP_Front_Center` (ปลูก/เก็บ)<br>`WP_Back_Center` (ตรวจราก)<br>`WP_PumpLower` (ซ่อมปั๊ม) | `IN:` Seed, Water, Nutrient, Power<br>`OUT:` Harvest, Waste | ถาดโฟม 18 หลุม (ผักกาด), 32 หลุม (สมุนไพร), รุ่นมีโครงค้ำต้นมะเขือเทศ |
| `HYD_04` | **Grow Light**<br>โคมไฟปลูกพืชอุตสาหกรรม LED | ภาพหมวด 1 (โคมแขวนเหนือโต๊ะ DWC)<br>Mod: `led_grow_light` | **Modular Sub-Asset**<br>Tier S/M | โคมแขวน: `1.80 × 0.35 × 0.18 m`<br>รุ่นขาตั้งคร่อม: `1.90 × 0.60 × 1.95 m` | รุ่นแขวนไม่บล็อกทางเดินพื้น; รุ่นขาตั้งมี Collision เฉพาะเสาซ้าย-ขวา | `WP_SwitchSide` (ซ่อมบำรุง/เปลี่ยนหลอด) | `IN:` Power<br>`OUT:` Light Bonus Radius | Standard White-Spectrum, Pro Full-Spectrum Violet, Twin-Bar High Output |
| `HYD_05` | **Nutrient Tank**<br>ถังจ่ายสารละลายธาตุอาหาร | ภาพหมวด 1 (#4 ถังตั้งสีขาวขุ่นพร้อมหลอดวัดระดับ)<br>Mod: `nutrient_tank` | **New Hero Support**<br>Tier M | `0.95 × 0.95 × 1.75 m` | Cylinder/Box `0.95 × 0.95 × 1.75 m` | `WP_FrontGauge` (ตรวจระดับ/เติมสารอาหาร) | `IN:` Nutrient Solution, Power<br>`OUT:` Mixed Nutrient Feed | 150L (ขาวขุ่น), 300L (ฟ้าใสเห็นระดับ), Pro Auto-Agitator |
| `HYD_06` | **Water Pump**<br>ชุดปั๊มน้ำและถังแรงดันหมุนเวียน | ภาพหมวด 1 (#4 ถังแรงดันสีน้ำเงิน + ปั๊มหอยโข่งที่พื้น)<br>Mod: `water_tank` | **Modular Support**<br>Tier M | ชุดรวมถัง: `1.15 × 0.95 × 1.55 m`<br>ปั๊มเดี่ยว: `0.65 × 0.45 × 0.45 m` | แยก 2 กล่อง (`COL_Tank` + `COL_PumpSkid`) ไม่ให้มุมว่างขวางทางเดิน | `WP_PumpSide` (ซ่อมปั๊ม/เปิดวาล์ว)<br>`WP_TankTop` (เติมน้ำสำรอง) | `IN:` Water, Power<br>`OUT:` Pressurized Water | Standard Centrifugal (สีน้ำเงิน), Dual Redundant Pump (สแตนเลสคู่) |
| `HYD_07` | **Seedling Table**<br>โต๊ะเพาะต้นกล้าพร้อมไฟอนุบาล | ภาพหมวด 2 (#1 โต๊ะเหล็กวางกระถางดำ + โครงไฟบน) | **Modular Derivative**<br>(โครงโต๊ะ + `SHARED_GrowLight_Bar`)<br>Tier M | `1.80 × 0.95 × 1.65 m` | Box เดียว `1.80 × 0.95 × 1.65 m` | `WP_Front_L` (เพาะเมล็ด)<br>`WP_Front_R` (ย้ายต้นกล้า) | `IN:` Seeds, Water, Power<br>`OUT:` Healthy Seedlings | รุ่นไม่มีไฟ (ประหยัด), รุ่นมีโครงไฟ LED, รุ่นมีฝาโดมใสคุมความชื้น |
| `HYD_08` | **Climate Controller**<br>เครื่องควบคุมอุณหภูมิและความชื้น | ภาพหมวด 2 (#3 ตู้ HVAC สีขาวเทาพัดลมกลมด้านขวา)<br>Mod: `climate_control` | **New Hero Support**<br>(ใบพัดแยก Mesh หมุนได้)<br>Tier M/L | `1.40 × 0.75 × 1.45 m` | Box เดียว `1.40 × 0.75 × 1.45 m` + เว้นหน้าตะแกรงลม 0.6 m | `WP_ControlPanel` (ตั้งอุณหภูมิ/ล้างแผ่นกรอง) | `IN:` Power<br>`OUT:` Temp/Humidity Buff | Standard HVAC (1 พัดลม), Heavy Industrial (2 พัดลมคู่), Cleanroom HEPA |
| `HYD_09` | **Grow Tray**<br>ถาดปลูกผักแบบถอดเปลี่ยน Modular | ชิ้นส่วนย่อยใน `HYD_01`–`HYD_03` | **Modular Prop**<br>(`SHARED_Tray_Hydro`)<br>Tier S | `0.95 × 0.55 × 0.16 m` | Box บาง (เมื่อวางเป็น Prop บนพื้น/ชั้น) | ใช้ร่วมกับโต๊ะหรือชั้นที่วาง | `IN:` Seed/Plug<br>`OUT:` Crop Batch | ถาดเปล่าสีขาว, ถาดสีดำเพาะกล้า, ถาดมีผักระยะ 1/2/3 |
| `HYD_10` | **Irrigation Pipe**<br>ชุดท่อกระจายน้ำและวาล์ว Manifold | ท่อ PVC เทาเชื่อมระหว่างถังกับโต๊ะในภาพหมวด 1<br>Mod: `irrigation_system` | **Modular Sub-Asset**<br>(`SHARED_PipeKit_PVC_SS`)<br>Tier S/M | แผงวาล์วตั้งพื้น: `0.90 × 0.60 × 1.10 m` | Box เฉพาะแท่นวาล์วหลัก (ท่อแนบผนัง/พื้นเตี้ยไม่บล็อก NPC ถ้าไม่จำเป็น) | `WP_ValveFront` (ปรับแรงดัน/ซ่อมรั่ว) | `IN:` Water/Nutrient<br>`OUT:` Distributed Lines | PVC สีเทา (Hydroponics), ท่อ PE สีดำน้ำหยด (Orchard Drip) |
| `HYD_11` | **Harvest Cart**<br>รถเข็นเก็บเกี่ยวผลผลิตในโรงเรือน | ต่อยอดจากโครงเหล็ก + ล้อ `SHARED_CasterWheel` | **Modular Derivative**<br>Tier M | `1.10 × 0.65 × 0.95 m` | Box `1.10 × 0.65 × 0.95 m` | `WP_HandleRear` (เข็น/วางถาดผัก) | `IN:` Harvested Trays<br>`OUT:` Transport to Packing | รถเข็น 2 ชั้นสแตนเลส, รถเข็นวางลังเขียว 4 ใบ |
| `HYD_12` | **Plant Workbench**<br>โต๊ะเตรียมปลูก ตัดแต่ง และตรวจโรคพืช | อ้างอิง `ba:itemname_garden` + โครงเหล็กหมวด 1 | **Hybrid / Derivative**<br>Tier M | `1.80 × 0.85 × 1.35 m` | Box `1.80 × 0.85 × 1.35 m` | `WP_FrontCenter` (เตรียมวัสดุปลูก/ตรวจโรค) | `IN:` Seeds, Trays, Pest Spray<br>`OUT:` Prepared Trays, Plant Waste | โต๊ะไม้กัลวาไนซ์ (เริ่มต้น), โต๊ะสแตนเลสปลอดเชื้อพร้อมชั้นแขวนอุปกรณ์ |

---

### 5.2 หมวดที่ 2: Farm Equipment (เป้าหมาย 10 โมเดล)

อ้างอิงภาพ Concept กลุ่มที่ 2 (เน้นเครื่องจักรเตรียมการผลิต คัดเกรด ชั่งตวง และบรรจุระดับฟาร์ม):

| รหัส | ชื่อโมเดล (EN / TH) | อ้างอิง Concept / Mod ID | แนวทางผลิต & Tier | ขนาด Blockout (W×D×H) | Collision & NavMesh | NPC Workpoints (`WP_*`) | Input / Output (`ANCHOR_*`) | Variants แนะนำ |
|---|---|---|---|---|---|---|---|---|
| `FEQ_01` | **Seeder**<br>เครื่องหยอดเมล็ดลงถาดอัตโนมัติ | ต่อยอดจากสายพานหมวด 2 + หัวหยอดเมล็ด | **Modular Machine**<br>Tier L | `1.65 × 0.85 × 1.35 m` | Box `1.65 × 0.85 × 1.35 m` | `WP_OperatorFront` (เติมเมล็ด/คุมเครื่อง)<br>`WP_OutRight` (รับถาดกล้า) | `IN:` Empty Trays, Seeds, Power<br>`OUT:` Seeded Trays | Semi-Auto Benchtop, Full-Auto Pneumatic Seeder |
| `FEQ_02` | **Fertilizer Mixer**<br>ชุดถังผสมปุ๋ยและสารอาหารคู่ | ภาพหมวด 2 (#2 โครงเหล็กวางถังน้ำเงิน-เหลืองคู่ + ตู้ไฟบน) | **New Hero Support**<br>Tier L | `1.35 × 0.90 × 1.65 m` | Box เดียวครอบโครงเหล็ก `1.35 × 0.90 × 1.65 m` | `WP_FrontPanel` (ตั้งสูตรผสม/เติมปุ๋ย)<br>`WP_SideValve` (ซ่อมบำรุง) | `IN:` Fertilizer/Nutrient, Water, Power<br>`OUT:` Liquid Fertilizer Mix | Twin-Tank A/B (น้ำเงิน-เหลืองตามภาพ), Triple-Tank Commercial |
| `FEQ_03` | **Water Filter**<br>เครื่องกรองน้ำสะอาด/RO ระบบฟาร์ม | ใช้โครงเหล็กและท่อร่วมกับ `FEQ_02` เปลี่ยนเป็นกระบอกกรองคู่ | **Modular Derivative**<br>Tier M | `1.00 × 0.75 × 1.55 m` | Box `1.00 × 0.75 × 1.55 m` | `WP_FrontFilter` (เปลี่ยนไส้กรอง/เช็กแรงดัน) | `IN:` Raw Water, Power<br>`OUT:` Purified Water | Carbon/Sediment Filter (กระบอกน้ำเงิน), Stainless RO Industrial |
| `FEQ_04` | **Dosing Unit**<br>ตู้จ่ายปุ๋ยและปรับค่า pH/EC อัตโนมัติ | ถอดชุดตู้ควบคุมด้านบนและปั๊มโดสจาก `FEQ_02` เป็นยูนิตเดี่ยว | **Modular Derivative**<br>Tier M | `0.90 × 0.65 × 1.40 m` | Box `0.90 × 0.65 × 1.40 m` | `WP_FrontHMI` (ปรับค่า EC/pH) | `IN:` Acid/Base/Nutrient, Power<br>`OUT:` Dosed Line | 2-Channel Basic, 4-Channel Pro Digital |
| `FEQ_05` | **Sorting Machine**<br>สายพานคัดแยกคุณภาพผลผลิตด้วยเซ็นเซอร์ | ภาพหมวด 2 (#4 สายพานมีตู้สแกนตรงกลาง + ผักกะหล่ำ/สลัด)<br>Mod: `washing_sorting_station` | **New Hero Machine**<br>Tier L | `2.60 × 0.95 × 1.35 m`<br>(ความสูงสายพาน `0.85 m`) | ยาวตามราง `2.60 × 0.95 × 1.35 m` | `WP_InfeedLeft` (ป้อนผลผลิต)<br>`WP_ScannerFront` (คุมจอ/คัดของเสีย)<br>`WP_OutfeedRight` (รับของดี) | `IN:` Raw Crops/Eggs, Power<br>`OUT:` Sorted Produce, Reject Waste | Manual Inspection Belt, Optical Camera Sorter (ตามภาพ) |
| `FEQ_06` | **Washing Machine**<br>เครื่องล้างผลผลิตระบบสเปรย์และแปรงหมุน | เชื่อมต่อสายพานความสูงเดียวกับ `FEQ_05` หุ้มอุโมงค์สแตนเลส | **Modular Machine**<br>Tier L | `2.00 × 0.95 × 1.35 m` | Box `2.00 × 0.95 × 1.35 m` | `WP_FrontDoor` (เปิดฝาล้าง/คุมเครื่อง)<br>`WP_DrainSide` (ซ่อมท่อน้ำทิ้ง) | `IN:` Dirty Produce, Water, Power<br>`OUT:` Washed Produce, Wastewater | Brush Washer (พืชหัว/ผลไม้), Gentle Mist Washer (ผักใบ) |
| `FEQ_07` | **Grading Machine**<br>เครื่องคัดขนาดและแบ่งเกรดหลายช่อง | ดัดแปลงราง `FEQ_05` เพิ่มรางแยกออกด้านข้าง 3 เกรด | **Modular Derivative**<br>Tier L | `2.40 × 1.20 × 1.30 m` | Box หลัก + กล่องรางรับด้านข้าง (ไม่ล้ำช่องเดิน NPC) | `WP_Infeed` (เทผลผลิต)<br>`WP_GradeBins` (เก็บลังแยกเกรด) | `IN:` Washed Produce, Power<br>`OUT:` Normal / Good / Premium Batches | 2-Way Size Grader, 3-Way Electronic Weight Grader |
| `FEQ_08` | **Bagging Machine**<br>เครื่องชั่งบรรจุถุงและลงกล่องอัตโนมัติ | ภาพหมวด 2 (#5 สายพานวางกล่องกระดาษ + หัวจ่าย + เสาไฟ 3 สี) | **New Hero Machine**<br>Tier L/XL | `2.20 × 1.00 × 1.55 m` | Box `2.20 × 1.00 × 1.55 m` | `WP_BoxFeed` (เติมกล่อง/ถุงเปล่า)<br>`WP_ControlRight` (คุมจอ HMI)<br>`WP_OutEnd` (ยกกล่องปิดผนึก) | `IN:` Graded Produce, Cardboard Box/Bag, Power<br>`OUT:` Packed Veg/Fruit (`CargoInstance`) | Net/Poly Bagging, Carton Box Filler (ตามภาพ) |
| `FEQ_09` | **Crop Scale**<br>เครื่องชั่งน้ำหนักผลผลิตแบบแท่นพื้น | อ้างอิง `ba:itemname_standingdigitalscale` ขยายแท่นสแตนเลส | **Hybrid / Reuse Ref**<br>Tier S | `0.80 × 0.80 × 1.15 m` | Box เตี้ยที่ฐาน + เสาจอ (หรือรวม `0.80 × 0.80 × 1.15 m`) | `WP_ScaleFront` (ยกตะกร้าชั่ง/อ่านค่า) | `IN:` Raw Harvest<br>`OUT:` Weighed Batch | Bench Scale 60kg, Heavy Platform Scale 300kg |
| `FEQ_10` | **Maintenance Bench**<br>โต๊ะซ่อมบำรุงเครื่องจักรเกษตรประจำฟาร์ม | โครงโต๊ะเหล็กหนัก + แผงแขวนประแจ + ปั๊ม/วาล์วอะไหล่ | **Modular Derivative**<br>Tier M | `1.80 × 0.80 × 1.50 m` | Box `1.80 × 0.80 × 1.50 m` | `WP_BenchFront` (ซ่อมอะไหล่/ลดค่าเสื่อมอุปกรณ์ในอาคาร) | `IN:` Spare Parts / Power<br>`OUT:` Equipment Condition Recovery | Standard Tool Bench, Pro Diagnostic & Welding Bench |

---

### 5.3 หมวดที่ 3: Livestock (เป้าหมาย 10 โมเดล)

อ้างอิงภาพ Concept กลุ่มที่ 3 (โรงเรือนสัตว์ปีก อุปกรณ์เลี้ยงสัตว์ ระบบรีดนม และถังพักน้ำนม):

| รหัส | ชื่อโมเดล (EN / TH) | อ้างอิง Concept / Mod ID | แนวทางผลิต & Tier | ขนาด Blockout (W×D×H) | Collision & NavMesh | NPC Workpoints (`WP_*`) | Input / Output (`ANCHOR_*`) | Variants แนะนำ |
|---|---|---|---|---|---|---|---|---|
| `LVS_01` | **Chicken Coop**<br>เล้าไก่ไม้พร้อมกรงตาข่ายและรังไข่ | ภาพหมวด 3 (#1 เล้าไม้หลังคาจั่วสีเข้ม ตาข่ายลวด + ไก่ด้านใน)<br>Mod: `chicken_pen` | **New Hero Mesh**<br>Tier XL | `2.60 × 1.80 × 1.85 m` | Box ครอบตัวเล้าหลัก + กล่องยื่นรังไข่ด้านซ้าย (ห้ามให้ NPC เดินทะลุตาข่าย) | `WP_NestSide_L` (เก็บไข่จากช่องข้าง)<br>`WP_DoorFront` (ให้อาหาร/ทำความสะอาด)<br>`WP_InspectFront` (ตรวจสุขภาพไก่) | `IN:` Poultry Feed, Water, Pest/Bio Spray<br>`OUT:` Fresh Eggs, Manure | Standard Wooden Coop (12 ตัว), Galvanized Commercial Layer Cage (24 ตัว) |
| `LVS_02` | **Nest Box**<br>ตู้รังวางไข่แบบแยกวางเสริม | ถอดชุดช่องวางไข่ไม้ 2 ชั้นด้านซ้ายของ `LVS_01` มาตั้งขาเหล็ก | **Modular Sub-Asset**<br>Tier M | `1.20 × 0.55 × 1.10 m` | Box `1.20 × 0.55 × 1.10 m` | `WP_FrontCollect` (เก็บไข่/ปูฟางใหม่) | `IN:` Clean Straw/Bedding<br>`OUT:` Bonus Egg Capacity & Cleanliness | 4-Slot Wood Basic, 8-Slot Roll-Away Galvanized |
| `LVS_03` | **Feeder**<br>รางให้อาหารปศุสัตว์ | ภาพหมวด 3 (#3 รางยาวขาเหล็กชุบซิงค์ มีอาหารเม็ดสีเหลืองทอง)<br>Mod: `feed_trough` | **New Support Mesh**<br>(มี Plane ระดับอาหารขยับขึ้น-ลงตามสต็อก)<br>Tier S/M | `1.60 × 0.55 × 0.70 m` | Box เตี้ย `1.60 × 0.55 × 0.70 m` | `WP_FrontPour` (เทกระสอบอาหารสัตว์) | `IN:` Poultry / Livestock / Pig Feed<br>`OUT:` Animal Nutrition Supply | Poultry Narrow Feeder, Heavy Galvanized Cattle Trough (ตามภาพ), Auto Hopper Feeder |
| `LVS_04` | **Waterer**<br>เครื่องให้น้ำสัตว์อัตโนมัติ / รางน้ำดื่ม | ภาพหมวด 3 (#4 ถังให้น้ำทรงกระบอกขาวฐานแดง + รุ่นรางน้ำคอกวัว)<br>Mod: `water_trough` | **Modular Support**<br>Tier S/M | รุ่นสัตว์ปีก (ตามภาพ): `0.65 × 0.65 × 0.85 m`<br>รุ่นรางสัตว์ใหญ่: `1.50 × 0.55 × 0.70 m` | Cylinder/Box ตามขนาดฐาน | `WP_RefillSide` (เติมน้ำ/ล้างตะไคร่) | `IN:` Water<br>`OUT:` Animal Hydration Supply | Bell Poultry Drinker (ขาว-แดงตามภาพ), Heated Float-Valve Cattle Trough |
| `LVS_05` | **Egg Collection Table**<br>โต๊ะและชั้นคัดพักแผงไข่สด | ภาพหมวด 3 (#2 ชั้นไม้บนโครงเหล็กลิ้นชัก 2 ระดับ วางไข่ไก่ขาว/น้ำตาล) | **New Hero Support**<br>Tier M | `1.35 × 0.80 × 1.25 m` | Box `1.35 × 0.80 × 1.25 m` | `WP_FrontSort` (เรียงไข่ลงแผง/คัดไข่ร้าว) | `IN:` Raw Eggs, Empty Egg Cartons<br>`OUT:` Sorted Eggs / Packed Egg Carton | 2-Tier Wood & Steel Stand (ตามภาพ), Stainless Candling Light Table |
| `LVS_06` | **Milking Station**<br>สถานีรีดนมอัตโนมัติโครงสแตนเลส | ภาพหมวด 3 (#5 โครงท่อสแตนเลส 3 ช่อง สายยางสีน้ำเงิน + ตู้ควบคุม)<br>Mod: `milking_machine` | **New Hero Machine**<br>Tier XL | `2.40 × 1.30 × 2.15 m` | Box ครอบโครงท่อและตู้ควบคุม `2.40 × 1.30 × 2.15 m` | `WP_ClusterFront` (สวมหัวรีดนม/ล้างหัวรีด)<br>`WP_PanelRight` (คุมแรงดันสุญญากาศ) | `IN:` Dairy Cow / Goat Output, Water, Power<br>`OUT:` Raw Milk / Goat Milk | Single-Stall Basic, 3-Cluster Parlor Frame (ตามภาพ), Pro Robotic Milker |
| `LVS_07` | **Milk Tank**<br>ถังสแตนเลสทำความเย็นเก็บน้ำนมดิบ | ภาพหมวด 3 (#6 ถังสแตนเลสทรงตั้ง 4 ขา พร้อมเกจและกล่องควบคุมข้าง) | **New Hero Tank**<br>Tier L | `1.35 × 1.35 × 2.05 m` | Cylinder/Box `1.35 × 1.35 × 2.05 m` | `WP_PanelRight` (เช็กอุณหภูมิ 4°C)<br>`WP_ValveFront` (ต่อท่อถ่ายน้ำนมไปแปรรูป) | `IN:` Raw Milk, Power<br>`OUT:` Chilled Raw Milk (กันบูดเสีย) | 500L Vertical Tank (ตามภาพ), 1,500L Horizontal Bulk Silo |
| `LVS_08` | **Feed Storage**<br>ถังไซโล/ตู้เก็บอาหารสัตว์เทกองในอาคาร | ดัดแปลงตัวถังทรงกระบอกจาก `LVS_07` เปลี่ยนก้นเป็นกรวยเท (Hopper) ชุบซิงค์ | **Modular Derivative**<br>Tier L | `1.40 × 1.40 × 2.35 m` | Box `1.40 × 1.40 × 2.35 m` | `WP_ChuteFront` (เปิดวาล์วตักอาหารใส่ถัง/รถเข็น) | `IN:` Feed Sacks<br>`OUT:` Bulk Feed Buffer | Galvanized Indoor Hopper Bin, Twin-Compartment Grain Bin |
| `LVS_09` | **Animal Pen**<br>คอกกั้นสัตว์ใหญ่ในโรงเรือน (วัว/หมู/แพะ/แกะ) | โครงรั้วเหล็กชุบซิงค์ผสมไม้ + พื้นฟางรองนอน<br>Mod: `dairy_cow_pen`, `livestock_pen` | **Modular Hero Structure**<br>Tier XL | `3.00 × 2.40 × 1.35 m` | Box กั้นพื้นที่คอกทั้งหมด (NPC ยืนทำงานหน้าประตูและรางริมรั้ว ไม่เดินเหยียบสัตว์) | `WP_GateFront` (ตรวจสุขภาพ/ตัดขนแกะ/จูงสัตว์)<br>`WP_CleanSide` (ตักมูลสัตว์/ปูฟาง) | `IN:` Livestock Feed, Water, Bio Spray<br>`OUT:` Milk / Meat / Wool, Manure | Dairy Cow Stall, Meat Cattle/Pig Heavy Rail Pen, Sheep/Goat Low Timber Pen |
| `LVS_10` | **Cleaning Station**<br>ชุดเครื่องฉีดน้ำแรงดันสูงและฆ่าเชื้อโรงเรือน | ตู้สแตนเลสแขวนม้วนสายฉีดน้ำ + ถังน้ำยาฆ่าเชื้อ + ถาดจุ่มรองเท้าบูต | **Modular Support**<br>Tier M | `1.10 × 0.70 × 1.35 m` | Box `1.10 × 0.70 × 1.35 m` | `WP_HoseFront` (หยิบหัวฉีดล้างคอก/ลดโอกาสเกิดโรคระบาด) | `IN:` Water, Pest/Biosecurity Solution, Power<br>`OUT:` Hygiene & Biosecurity Buff | Manual Wash Hose Reel, High-Pressure Hot-Steam Sanitizer |

---

### 5.4 หมวดที่ 4: Food Processing (เป้าหมาย 12 โมเดล)

อ้างอิงภาพ Concept กลุ่มที่ 4 (เครื่องจักรแปรรูปสแตนเลสเกรดอาหาร ความสูงสายพานมาตรฐาน `0.85 m` วางเรียงต่อกันได้):

| รหัส | ชื่อโมเดล (EN / TH) | อ้างอิง Concept / Mod ID | แนวทางผลิต & Tier | ขนาด Blockout (W×D×H) | Collision & NavMesh | NPC Workpoints (`WP_*`) | Input / Output (`ANCHOR_*`) | Variants แนะนำ |
|---|---|---|---|---|---|---|---|---|
| `FPR_01` | **Conveyor**<br>สายพานลำเลียงสแตนเลสเชื่อมต่อเครื่องจักร | ภาพหมวด 4 (#1 สายพานพื้นดำโครงขาสแตนเลส)<br>Vanilla: `ba:itemname_conveyorbelt` | **Direct Reuse / Hybrid**<br>Tier M | `2.00 × 0.75 × 0.85 m` | Box `2.00 × 0.75 × 0.85 m` | `WP_SideCheck` (จัดระเบียบของบนราง/ซ่อมสายพาน) | `IN:` Upstream Item<br>`OUT:` Downstream Item | 1m Short Link, 2m Straight (ตามภาพ), 90° Corner Turn |
| `FPR_02` | **Vegetable Washer**<br>อ่างล้างผักผลไม้ระบบฟองอากาศ | ภาพหมวด 4 (#2 อ่างสแตนเลสน้ำวนสีฟ้าใส มีท่อลมด้านบนและผักลอย) | **New Hero Machine**<br>Tier L | `2.10 × 0.95 × 1.15 m` | Box `2.10 × 0.95 × 1.15 m` | `WP_BasinFront` (เทผักลงอ่าง/ช้อนเศษใบ)<br>`WP_ValveRight` (ถ่ายน้ำทิ้ง) | `IN:` Raw Vegetables/Fruit, Water, Power<br>`OUT:` Clean Produce, Crop Waste | Single Bubble Tank (ตามภาพ), Dual-Stage Ozone Sanitizer Tank |
| `FPR_03` | **Cutter**<br>เครื่องหั่นและตัดแต่งผัก/เนื้อสัตว์บนสายพาน | ภาพหมวด 4 (#3 สายพานสแตนเลสพร้อมโครงกั้นใบมีดคัดตัด)<br>Vanilla Ref: `ba:itemname_foodcuttingmachine`, Mod: `butchery_station` | **Hybrid / Modular Machine**<br>Tier L | `2.00 × 0.90 × 1.15 m` | Box `2.00 × 0.90 × 1.15 m` | `WP_OperatorFront` (คุมใบมีด/คัดชิ้นส่วน)<br>`WP_OutRight` (รับถาดหั่นเสร็จ) | `IN:` Clean Produce / Raw Meat, Power<br>`OUT:` Cut Veg / Butchered Meat Cuts | Vegetable Dicer/Slicer (ตามภาพ), Hygienic Meat Portion Cutter |
| `FPR_04` | **Mixer**<br>ถังกวนผสมอาหารสแตนเลสพร้อมมอเตอร์บน | ภาพหมวด 4 (#6 ถังกลมสแตนเลส 4 ขา มอเตอร์สีน้ำเงินด้านบน + ตู้ไฟข้าง)<br>Vanilla Ref: `ba:itemname_industrialblendingmachine` | **New Hero Machine**<br>Tier L | `1.25 × 1.15 × 1.65 m` | Cylinder/Box `1.25 × 1.15 × 1.65 m` | `WP_LidFront` (เทวัตถุดิบ/ตรวจเนื้อซอส)<br>`WP_PanelRight` (ตั้งความเร็วกวน) | `IN:` Tomatoes / Milk / Fruit, Power<br>`OUT:` Tomato Paste / Blended Base | 200L Ribbon/Paddle Mixer (ตามภาพ), Heated Jacketed Sauce Kettle |
| `FPR_05` | **Pasteurizer**<br>เครื่องพาสเจอร์ไรซ์น้ำนมและน้ำผลไม้ | ใช้ชุดถังสแตนเลส + แผงท่อแลกเปลี่ยนความร้อน + ตู้ควบคุมร่วมกับ `FPR_04`/`LVS_07`<br>Mod: `pasteurizer_machine` | **Modular Hero Machine**<br>Tier L/XL | `1.80 × 1.05 × 1.75 m` | Box `1.80 × 1.05 × 1.75 m` | `WP_HMIFront` (ตั้งอุณหภูมิฆ่าเชื้อ/ตรวจวาล์ว) | `IN:` Raw Milk / Goat Milk / Juice, Power<br>`OUT:` Pasteurized Liquid | Batch Vat Pasteurizer, HTST Continuous Tubular Skid |
| `FPR_06` | **Cheese Vat**<br>ถังบ่มและตัดเคิร์ดผลิตชีสทรงสี่เหลี่ยม | ภาพหมวด 4 (#5 ตู้สแตนเลสทรงสี่เหลี่ยมฝาพับคู่ + แผงปุ่มกดเอียงด้านหน้า) | **New Hero Machine**<br>Tier L | `1.65 × 1.10 × 1.25 m` | Box `1.65 × 1.10 × 1.25 m` | `WP_FrontPanel` (เปิดฝาคนเคิร์ด/ตั้งเวลาอุ่นนม) | `IN:` Milk / Goat Milk, Power<br>`OUT:` Cheese (`ba:itemname_cheese`), Whey Waste | Closed Double-Lid Vat (ตามภาพ), Open Artisan Curd Harp Vat |
| `FPR_07` | **Yogurt Tank**<br>ถังหมักบ่มโยเกิร์ตควบคุมอุณหภูมิ | ดัดแปลงตัวถังกลมสแตนเลสจาก `FPR_04` (#6) ปิดฝาสนิทเพิ่มฉนวนและเกจวัดอุณหภูมิ | **Modular Derivative**<br>Tier M/L | `1.20 × 1.20 × 1.80 m` | Cylinder/Box `1.20 × 1.20 × 1.80 m` | `WP_ControlFront` (เติมหัวเชื้อ/เช็กค่า pH โยเกิร์ต) | `IN:` Pasteurized Milk, Power<br>`OUT:` Farm Fresh Yogurt (`agrifarm:itemname_yogurt`) | 300L Insulated Fermenter, Twin Culture Tank |
| `FPR_08` | **Juice Press**<br>เครื่องคั้นน้ำผลไม้สกัดเย็นแรงดันสูง | โครงสแตนเลส + กรวยเทผลไม้ด้านบน + กระบอกอัดไฮดรอลิก<br>Mod: `juicer_machine` | **New Hero Machine**<br>Tier L | `1.45 × 0.95 × 1.65 m` | Box `1.45 × 0.95 × 1.65 m` | `WP_HopperLeft` (เทแอปเปิล/ส้ม/องุ่น)<br>`WP_OutFront` (รับน้ำผลไม้/เอาากออก) | `IN:` Fresh Fruits, Power<br>`OUT:` Cold-Pressed Juice, Fruit Pulp Compost | Screw Cold Press, Pneumatic Belt Press |
| `FPR_09` | **Bottle Filler**<br>สายพานบรรจุขวดและปิดฝาอัตโนมัติ | ภาพหมวด 4 (#4 สายพานขวดแก้วฝาเขียว + ซุ้มหัวฉีดบรรจุ + จอฟ้า + เสาไฟ 3 สี)<br>Vanilla Ref: `ba:itemname_bottlingmachine` | **New Hero Machine / Hybrid**<br>Tier XL | `2.60 × 1.00 × 1.75 m` | Box ยาว `2.60 × 1.00 × 1.75 m` | `WP_BottleIn_L` (ป้อนขวดเปล่า)<br>`WP_HMIFront` (คุมหัวบรรจุ)<br>`WP_BottleOut_R` (เก็บขวดลงลัง) | `IN:` Pasteurized Milk / Juice, Empty Bottle, Power<br>`OUT:` Bottled Milk / Bottled Juice | 4-Nozzle Linear Filler (ตามภาพ), 8-Nozzle High-Speed Rotary |
| `FPR_10` | **Sealing Machine**<br>เครื่องซีลฟิล์มถาดอาหารและสุญญากาศ | ซุ้มซีลความร้อนคร่อมสายพาน ใช้ชุดตู้ควบคุมร่วมกับ `FPR_09`<br>Vanilla Ref: `ba:itemname_packagingmachine`, Mod: `packaging_machine` | **Hybrid / Modular Machine**<br>Tier L | `1.80 × 0.95 × 1.55 m` | Box `1.80 × 0.95 × 1.55 m` | `WP_FrontPanel` (เปลี่ยนม้วนฟิล์ม/คุมซีลถาดเนื้อและผัก) | `IN:` Cut Meat / Produce, Plastic/Tray, Power<br>`OUT:` Sealed Fresh Packs | Tabletop Vacuum Chamber, Inline Tray Sealer |
| `FPR_11` | **Labeler**<br>เครื่องติดฉลากสินค้าและพิมพ์วันหมดอายุ | รางสายพานสั้น + ล้อสายม้วนสติกเกอร์ฉลาก + เซ็นเซอร์ตรวจจับขวด/กล่อง | **Modular Derivative**<br>Tier M/L | `1.50 × 0.90 × 1.45 m` | Box `1.50 × 0.90 × 1.45 m` | `WP_ReelFront` (ใส่ม้วนสติกเกอร์/ตั้งฉลากแบรนด์) | `IN:` Bottled / Sealed Goods, Power<br>`OUT:` Retail-Ready Branded Goods (+Quality/Appeal) | Wrap-Around Bottle Labeler, Top-Box Print & Apply |
| `FPR_12` | **Packing Table**<br>โต๊ะสแตนเลสแพ็กสินค้าลงกล่องมาตรฐานอาหาร | โต๊ะสแตนเลสมีขอบกันตก ชั้นวางกล่องด้านบน และแท่นตัดเทป | **Modular Support**<br>Tier M | `2.00 × 0.90 × 1.45 m` | Box `2.00 × 0.90 × 1.45 m` | `WP_PackFront_L` (บรรจุสินค้าลงกล่อง)<br>`WP_PackFront_R` (ปิดเทป/ยกขึ้นพาเลท) | `IN:` Finished Products, Cardboard Box / Egg Carton<br>`OUT:` Boxed Cargo (`CargoInstance`) | Single-Side Sanitary Table, Double-Sided Packing Island |

---

### 5.5 หมวดที่ 5: Warehouse & Logistics (เป้าหมาย 10 โมเดล)

อ้างอิงภาพ Concept กลุ่มที่ 5 พร้อมเน้น **ความเข้ากันได้กับระบบคลังสินค้าและ `CargoInstance` ดั้งเดิมของ Big Ambitions**:

| รหัส | ชื่อโมเดล (EN / TH) | อ้างอิง Concept / Mod ID | แนวทางผลิต & Tier | ขนาด Blockout (W×D×H) | Collision & NavMesh | NPC Workpoints (`WP_*`) | Input / Output (`ANCHOR_*`) | Variants แนะนำ |
|---|---|---|---|---|---|---|---|---|
| `WHL_01` | **Pallet Rack**<br>ชั้นวางพาเลทเหล็กอุตสาหกรรม | ภาพหมวด 5 (#1 ชั้นเหล็กเสาน้ำเงิน-คานส้ม 3 ระดับ วางกล่องและลังผัก)<br>Vanilla: `ba:itemname_palletshelf`, `ba:itemname_storageshelf`<br>Mod: `farm_storage_rack` | **Direct Vanilla Reuse แนะนำสูงสุด** (หรือ Reskin สีส้ม-น้ำเงินบน Prefab `StorageShelf` เดิม)<br>Tier L | `2.70 × 1.10 × 2.40 m` ต่อช่วงเสา (หรือยึดขนาด `palletshelf` ของเกม 100%) | ยึด Collision เดิมของ `StorageShelf` เพื่อไม่ให้พนักงานยกกล่องของเกมติดขัด | `WP_BayFront_L` / `WP_BayFront_R` (ยกกล่องเข้า-ออกชั้นตามระบบเกม) | `IN/OUT:` Native `CargoInstance` Slots (`cargoCapacity = 120+`) | Standard Blue/Orange Rack (ตามภาพ), Galvanized Cold-Room Rack |
| `WHL_02` | **Produce Crate**<br>ลังพลาสติกโปร่งระบายอากาศใส่ผักผลไม้ | ภาพหมวด 5 (#3 ลังพลาสติกสีเขียวซ้อนกัน ใส่ส้ม แอปเปิล มะเขือเทศ ผัก)<br>Vanilla Ref: `ba:itemname_fruitpallet`, `woodenproductcrate` | **New Modular Prop**<br>(`SHARED_ProduceCrate_Green`)<br>Tier S | ลังเดี่ยว: `0.60 × 0.40 × 0.32 m`<br>ตั้งซ้อนบนพาเลท: `1.20 × 1.00 × 1.15 m` | Box เฉพาะชุดซ้อนบนพาเลท `1.20 × 1.00 × 1.15 m` | `WP_FrontPick` (ยกคัดตรวจสต็อกสด) | `IN/OUT:` Visual Cargo Prop / Retail Display Crate | ลังเปล่าซ้อนเก็บ, ลังใส่ผักใบเขียว, ลังใส่ผลไม้หลากสี (ตามภาพ) |
| `WHL_03` | **Storage Bin**<br>ลังไม้ทึบและถังเก็บวัตถุดิบเกษตรขนาดใหญ่ | ภาพหมวด 5 (#2 ลังไม้ตีโครงทแยง 2 ขนาด + #4 กองกระสอบอาหารสัตว์) | **New Modular Prop / Container**<br>Tier S/M | ลังใหญ่: `1.20 × 1.00 × 0.95 m`<br>ลังกลาง: `0.80 × 0.80 × 0.75 m` | Box ตามขนาดฐาน | `WP_BinFront` (เปิดฝาตักเมล็ดพันธุ์/หัวพืช/ขนแกะ) | `IN/OUT:` Bulk Seeds, Feed Sacks, Raw Wool, Root Crops | Wooden Crate (ตามภาพ #2), Palletized Grain Sacks (ตามภาพ #4), HDPE Macro-Bin |
| `WHL_04` | **Pallet**<br>พาเลทไม้มาตรฐานวางสินค้า | ภาพหมวด 5 (ฐานไม้ใต้ลังเขียว กระสอบ และบนชั้นวาง)<br>Vanilla: `ba:itemname_pallet`, `decorativepallet01..03` | **Direct Vanilla Reuse**<br>Tier S | `1.20 × 1.00 × 0.15 m` | Box เตี้ย (หรือยึด Prefab `ba:itemname_pallet` ของเกม) | `WP_ForkSide` (เสียบงารถลาก/วางซ้อนกล่อง) | `IN/OUT:` Floor Staging Slot | Wood Euro Pallet (ตามภาพ), Hygienic Blue Plastic Pallet |
| `WHL_05` | **Hand Pallet Truck**<br>รถลากพาเลทไฮดรอลิกสีเหลือง (ตะเข้ยกพาเลท) | ภาพหมวด 5 (#5 รถลากพาเลทสีเหลืองด้ามจับดำ)<br>Vanilla Functional Ref: `ba:itemname_handtruck`, `handtruckspawner` | **New Custom Mesh + Vanilla Spawner Hook**<br>Tier M | `1.55 × 0.68 × 1.20 m` | Box เตี้ยช่วงงา + เสาคันโยก (หากใช้เป็นจุดรับรถเข็นจริง ให้ผูกพฤติกรรม `handtruckspawner`) | `WP_HandleRear` (ผู้เล่นกดรับรถเข็นขนของ / จุดจอดประจำคลัง) | `IN/OUT:` Logistics Speed / Player Multi-Box Carry | Classic Safety Yellow (ตามภาพ), Stainless Cold-Storage Jack |
| `WHL_06` | **Utility Cart**<br>รถเข็นพื้นเรียบอเนกประสงค์ในคลังสินค้า | Vanilla Ref: `ba:itemname_flatbedspawnerstacked` + ล้อ `SHARED_CasterWheel` | **Direct Reuse / Modular Derivative**<br>Tier M | `1.25 × 0.70 × 0.95 m` | Box `1.25 × 0.70 × 0.95 m` | `WP_PushHandle` (เข็นย้ายกล่อง/ถังสารอาหารในโกดัง) | `IN/OUT:` Internal Facility Transfer | Flatbed Platform Cart, 2-Tier Lipped Utility Trolley |
| `WHL_07` | **Cold Storage Unit**<br>ตู้แช่เย็นและห้องเย็นเก็บผลผลิตสดลดการเน่าเสีย | Vanilla: `ba:itemname_industrialfridge`, `industrialfreezer`<br>Mod: `farm_cold_storage` | **Direct Reuse / Hybrid Modular Room**<br>Tier L | `2.40 × 1.20 × 2.30 m` (หรือยึดขนาด `industrialfridge` เดิม) | ยึด Collision ของ `StorageShelf` / `IndustrialFridge` | `WP_DoorFront` (เปิดประตูนำนม/เนื้อ/ผักเข้าแช่เย็น) | `IN:` Power + Perishable Cargo<br>`OUT:` Spoilage Reduction Bonus (`cargoCapacity = 120`) | Glass-Door Produce Cooler, Walk-In Insulated Freezer Bay |
| `WHL_08` | **Loading Station**<br>ประตูโหลดสินค้าพร้อมทางลาดสายพานและเสาสแกน | ภาพหมวด 5 (#7 ซุ้มประตูแถบเหลือง-ดำ ทางลาดสายพาน เสาเหลืองกันชน และตู้สแกนข้าง) | **New Hero Logistics Mesh**<br>Tier XL | `2.80 × 3.20 × 2.35 m`<br>(วางชิดผนังฝั่งประตูโกดัง) | แยก `COL_Portal`, `COL_Ramp`, `COL_Bollards`, `COL_Kiosk` ไม่ให้ขวางพื้นที่กลับตัวหน้าทางลาด | `WP_TerminalLeft` (สแกนบิลส่งของ)<br>`WP_RampFoot` (ลำเลียงกล่องขึ้นสายพาน) | `IN:` Packed Cargo Boxes, Power<br>`OUT:` Wholesale / BizMan Dispatch Throughput Bonus | Standard Roller Ramp Dock (ตามภาพ), Refrigerated Dock Seal Portal |
| `WHL_09` | **Delivery Cage**<br>รถเข็นกรงเหล็กตาข่าย 4 ล้อสำหรับกระจายสินค้า | ภาพหมวด 5 (#6 กรงลวดชุบซิงค์สี่เหลี่ยมสูงบนล้อเลื่อน 4 ล้อ) | **New Modular Logistics Mesh**<br>Tier M | `0.85 × 0.75 × 1.70 m` | Box `0.85 × 0.75 × 1.70 m` | `WP_OpenSide` (เปิดประตูลวดเรียงกล่องนม/ไข่/ผักส่งร้านค้า) | `IN/OUT:` Staged Retail Delivery Batch | Empty Wire Cage (ตามภาพ), Loaded Cage (มีกล่อง/ลังเต็มกรง), Insulated Cover Cage |
| `WHL_10` | **Waste Bin**<br>ถังคัดแยกเศษพืช มูลสัตว์ และขยะอินทรีย์มีล้อ | Vanilla Ref: `ba:itemname_recyclebin`, `ba:itemname_trashbin` + เชื่อมระบบ `compost_bin` | **Reskin Reuse / Derivative**<br>Tier S/M | ถังล้อเลื่อน: `0.75 × 0.85 × 1.15 m`<br>(ถังหมักปุ๋ย `compost_bin`: `1.10 × 0.85 × 1.30 m`) | Box ตามฐานถัง | `WP_FrontLid` (ทิ้งเศษผัก/ตักมูลสัตว์ส่งทำปุ๋ยหมัก) | `IN:` Crop Waste, Spoiled Food, Manure<br>`OUT:` Feedstock to Compost / Fertilizer (`agrifarm:itemname_compost`) | Green Organic Waste Bin, Brown Manure Bin, Rotary Compost Tumbler |

---

## 6. มาตรฐาน Collision, NPC Workpoints และ Interaction

### 6.1 กฎการสร้าง Collision และ `NavMeshObstacle`
1. **ห้ามใช้ Mesh Collider ตามรูปทรงจริงที่มีร่องซับซ้อน** — ใช้เฉพาะ Primitive Box (`COL_*`) 1–4 ชิ้นต่ออุปกรณ์ และตั้ง `NavMeshObstacle (carving = true)` ให้ขอบเขตตรงกับฐานเครื่องจริง
2. **ระยะปลอดทางเดิน (Aisle Clearance):** เมื่อวางเครื่องจักรหันหน้าเข้าหากัน ต้องเหลือทางเดินตรงกลางอย่างน้อย `1.20–1.50 m` เพื่อให้พนักงาน 2 คนเดินสวนกันหรือเข็น `Hand Truck` ผ่านได้โดยไม่ติดขัด
3. **ห้ามมีส่วนยื่นล่องหน:** ท่อน้ำหรือสายไฟที่เลื้อยตามพื้นต้องชิดโครงเครื่องภายในกรอบ Footprint เดียวกัน เพื่อไม่ให้ NPC สะดุดขอบมุม

### 6.2 มาตรฐานจุดยืน NPC (`WP_*`) และ Animation
- ทุก `WP_*` ต้องวางอยู่นอกขอบ `COL_*` ออกมาอย่างน้อย **`0.45–0.55 m`** บนระดับพื้น (`Y = 0`) และหันแกน `+Z` (Forward) เข้าหาจุดปฏิบัติงานบนตัวเครื่อง
- กิจกรรมหลักที่ `FarmWorldController` ใช้สั่งงานพนักงานตามประเภทจุดยืน:
  - `WP_*_Inspect` / `WP_*_Control` / `WP_*_HMI` → ท่ายืนกดแผงควบคุม/จดบันทึกสถานะ
  - `WP_*_Harvest` / `WP_*_Front` / `WP_*_Sort` → ท่ายืนหยิบจับระดับเอว-อก (`0.85–1.30 m`)
  - `WP_*_Tank` / `WP_*_Pour` / `WP_*_Refill` → ท่าเติมน้ำ สารอาหาร หรือเทกระสอบอาหารสัตว์
  - `WP_*_Service` / `WP_*_Clean` → ท่าซ่อมบำรุงปั๊ม วาล์ว หรือล้างทำความสะอาดคอก

### 6.3 กฎเหล็กด้าน Player Interaction และ Input/Output (`ANCHOR_*`)
- **ห้ามกดปุ่มแล้วได้สินค้าทันที:** การคลิกอุปกรณ์หรือเปิดหน้าจัดการ Station ใน Dashboard ใช้สำหรับดูค่าสถานะ (น้ำ, อาหาร, สุขภาพ, อุณหภูมิ, ความทนทาน), เลือกชนิดพืช/สูตรแปรรูป, เปิด-ปิดไฟ และสั่งซ่อมแซมเท่านั้น
- **การรับเข้า-ส่งออกสินค้าจริง (Physical Cargo):**
  - วัตถุดิบขาเข้า (`ANCHOR_*_IN`) ต้องตัดลดจากกล่องสินค้าจริงบนชั้นวางคลัง (`ItemInstance.ReduceFromCargo`) ภายในอาคารเดียวกันแบบ Atomic
  - สินค้าที่เก็บเกี่ยวหรือแปรรูปเสร็จ (`ANCHOR_*_OUT`) ต้องสร้างเป็นกล่อง `CargoInstance` จริงส่งเข้าสู่ชั้นวางสินค้า (`WHL_01` Pallet Rack หรือ `WHL_07` Cold Storage) เพื่อเข้าสู่สายส่งของร้านค้าปลีกและ BizMan Logistics ตามปกติ

---

## 7. มาตรฐานระบบ Variants และสถานะการแสดงผล (Variants & Visual States)

เพื่อให้ทั้ง 54 โมเดลขยายระดับธุรกิจได้ตั้งแต่ฟาร์มเล็กต้นเกมจนถึงโรงงานอัตโนมัติท้ายเกมโดยไม่เปลืองหน่วยความจำ ให้ใช้ระบบ **Modular Variant Tiering**:

| ระดับรุ่น (Tier) | การปรับรูปลักษณ์จาก Base Mesh | สี Accent แนะนำ | ผลต่อ Gameplay (กำหนดตัวเลขในไฟล์ Balance แยก) |
|---|---|---|---|
| **Basic** | ลดจำนวนชั้น/หัวจ่าย ใช้โครงเหล็กเทาเข้ม/ไม้ ไม่มีจอดิจิทัล | เทาด้าน / สังกะสี | ราคาถูก ใช้แรงงานพนักงานมากกว่า ความจุต่ำ |
| **Standard** | รูปทรงมาตรฐานตรงตามภาพ Concept Art มีตู้ควบคุมพื้นฐาน | น้ำเงิน / เขียวเกษตร | สมดุลต้นทุน-ผลผลิต มาตรฐานโรงงานทั่วไป |
| **Pro** | เพิ่มจำนวนชั้น (เช่น 5 ชั้น), เพิ่มถังคู่, ติดเสาไฟสถานะ 3 สี | ส้มอุตสาหกรรม / สแตนเลส | ความจุและความเร็วสูงขึ้น ประหยัดวัตถุดิบต่อหน่วย |
| **Premium** | โครงสแตนเลสเงาปลอดเชื้อ มีฝาครอบ/เซ็นเซอร์ครบ จอ HMI ใหญ่ | ขาวคลีนรูม / ขอบฟ้าสว่าง | โบนัสโอกาสได้ผลผลิตคุณภาพ `Premium` สูงสุด แต่กินไฟและค่าบำรุงสูง |

### ระบบไฟสถานะเครื่องจักรมาตรฐาน (`SHARED_StackLight_3Color` & Indicator)
เครื่องจักรในหมวด `HYD`, `FEQ`, `LVS`, `FPR` ที่ติดเสาไฟสัญญาณ 3 สี (ตามภาพ Concept หมวด 2 และ 4) หรือไฟบนตู้ควบคุม ใช้รหัสสีเดียวกันทั้งเกม:
- **ไฟเขียวติดค้าง:** เครื่องกำลังทำงานปกติ มีวัตถุดิบ น้ำ และไฟฟ้าครบ
- **ไฟเหลืองกะพริบ:** ขาดวัตถุดิบ/น้ำ/สารอาหาร/อาหารสัตว์ หรือรอพนักงานมาเก็บผลผลิตเต็มถาด
- **ไฟแดงติดค้าง:** เครื่องชำรุด (`Needs Maintenance`), ไฟดับ, หรือตรวจพบโรคพืช/โรคระบาดในคอกสัตว์
- **ไฟดับทั้งหมด:** ผู้เล่นสั่งปิดเครื่อง (`Powered Off`) เพื่อประหยัดค่าไฟฟ้า

---

## 8. ลำดับการผลิต 6 ขั้นตอนและแผนแบ่ง Batch (Production Roadmap)

เพื่อให้การพัฒนาจริงเดินหน้าได้อย่างเป็นระบบและตรวจสอบข้อผิดพลาดในเกมได้เร็วที่สุด แนะนำให้แบ่งงานผลิตทั้ง 54 โมเดลออกเป็น **4 Batches ตามลำดับการทำงาน 6 ขั้นตอน** ดังนี้:

### ลำดับการทำงานมาตรฐาน 6 ขั้นตอนต่อ 1 Batch
1. **สร้างโมเดลหลักแต่ละประเภท (Hero Blockout & Base Mesh):** ขึ้นรูปทรงหลักใน Blender ตามค่า Blockout และตรวจความชัดเจนของรูปทรงจากมุมกล้อง Isometric
2. **สร้างโมเดลย่อยและอุปกรณ์เสริม (Modular Sub-Assets & Props):** แยกชิ้นส่วน `SHARED_KIT` (ถาด โคมไฟ ปั๊ม ท่อ ลัง ตู้ไฟ) เพื่อประกอบเป็นรุ่นย่อยและโมเดลข้างเคียง
3. **ทำ Texture และ Material (PBR Texturing):** ใช้คลังวัสดุกลาง `MAT_*` ทั้ง 14 รายการ คุมโทนสีให้ตรง Concept Art และทดสอบกับแสงในเกม
4. **กำหนดขนาดจริงและ Collision (Scale Verification & Collision):** เทียบสัดส่วนกับตัวละครและ Prefab ต้นฉบับของ Big Ambitions, Apply Transform, ตั้ง Pivot ที่พื้น และสร้าง `COL_*` + `NavMeshObstacle`
5. **กำหนด Interaction / Input / Output / NPC (`WP_*` & `ANCHOR_*`):** วาง Empty Transform ของจุดยืนพนักงานและจุดเชื่อมวัตถุดิบ-ผลผลิตนอกขอบเขต Collision
6. **เตรียม Export และทดสอบใน Big Ambitions (Export & In-Game QA):** นำเข้าโปรเจกต์ทดสอบ ตรวจการวางชิดผนัง/หมุน 90°/เดินเข้าทำงานของ NPC/การเซฟโหลด และวัด FPS เมื่อวางจำนวนมาก

---

### แผนแบ่งเฟสการผลิตจริง (Batch Execution Plan)

| เฟส (Batch) | เป้าหมายหลัก | รายการโมเดลที่ดำเนินการ | จำนวน |
|---|---|---|---:|
| **Batch 0: Calibration & Reuse Lock** | ดึงค่า Scale/Grid/Pivot/Shader จริงจากตัวเกม + ล็อกชิ้นที่ Reuse จาก Vanilla ทันที | `WHL_01` (Pallet Rack), `WHL_04` (Pallet), `WHL_06` (Utility Cart), `WHL_07` (Cold Storage), `WHL_10` (Waste Bin), `FPR_01` (Conveyor), `FEQ_09` (Crop Scale) | **7 ชิ้น** |
| **Batch 1: Shared Kit + Core Hero Prototypes** | ปั้น `SHARED_KIT` 10 ชิ้น + โมเดลเอกลักษณ์ตัวแทนหมวดละ 2–3 ชิ้นเพื่อยืนยัน Pipeline ครบวงจร | `HYD_01` (Vertical Rack), `HYD_02` (NFT Rack), `HYD_03` (DWC Table), `HYD_05` (Nutrient Tank), `FEQ_02` (Fertilizer Mixer), `FEQ_05` (Sorting Machine), `LVS_01` (Chicken Coop), `LVS_06` (Milking Station), `FPR_02` (Veg Washer), `FPR_09` (Bottle Filler), `WHL_08` (Loading Station) | **11 ชิ้น** |
| **Batch 2: Primary Machines & Livestock Systems** | ขยายสายการผลิตฟาร์ม ปศุสัตว์ และโรงงานแปรรูปทั้งหมดโดยใช้โครงและวัสดุจาก Batch 1 | `HYD_04`, `HYD_06`, `HYD_07`, `HYD_08`, `FEQ_01`, `FEQ_06`, `FEQ_07`, `FEQ_08`, `LVS_03`, `LVS_04`, `LVS_05`, `LVS_07`, `LVS_09`, `FPR_03`, `FPR_04`, `FPR_05`, `FPR_06`, `FPR_07`, `FPR_08`, `FPR_10` | **20 ชิ้น** |
| **Batch 3: Support Benches, Logistics Props & Variants** | เก็บรายละเอียดโต๊ะทำงาน อุปกรณ์ซ่อมบำรุง ลัง รถลาก กรงขนส่ง และทำ Variants ครบทุก Tier | `HYD_09`, `HYD_10`, `HYD_11`, `HYD_12`, `FEQ_03`, `FEQ_04`, `FEQ_10`, `LVS_02`, `LVS_08`, `LVS_10`, `FPR_11`, `FPR_12`, `WHL_02`, `WHL_03`, `WHL_05`, `WHL_09` | **16 ชิ้น** |
| **รวมทั้งหมด** | ครบทุกหมวดพร้อมทดสอบร่วมกันทั้งห่วงโซ่อุปทาน | ครอบคลุม `HYD (12)` + `FEQ (10)` + `LVS (10)` + `FPR (12)` + `WHL (10)` | **54 ชิ้น** |

---

## 9. เกณฑ์ตรวจรับคุณภาพก่อนนำเข้า Mod จริง (Master QA Checklist)

โมเดลทุกชิ้นในทั้ง 5 หมวดต้องผ่านรายการตรวจสอบต่อไปนี้ก่อนเปลี่ยนสถานะเป็น `Production Locked`:

- [ ] **Visual & Style:** รูปทรงอ่านออกทันทีจากมุมสูง Isometric ขอบมี Bevel พอเหมาะ โทนสีและ Roughness กลมกลืนกับเฟอร์นิเจอร์โรงงานของ Big Ambitions
- [ ] **Scale & Alignment:** ความสูงโต๊ะ/สายพานสอดคล้องกับมือตัวละคร (~0.85 m) โมเดลสายพานในหมวด `FEQ` และ `FPR` วางต่อกันได้พอดี และหมุนได้ทุก 90° โดยไม่เหลื่อม Grid
- [ ] **Transform & Pivot:** Pivot อยู่กึ่งกลางฐานที่ระดับพื้น (`0,0,0`), ไม่มี Negative Scale และไม่มีหน้าซ้อนทับกระพริบ (Z-fighting)
- [ ] **Collision & Pathfinding:** พนักงาน NPC เดินเข้าถึงทุก `WP_*` ได้จริงโดยไม่เดินติดมุมถัง/รางสายพาน และไม่เดินทะลุเล้าไก่หรือคอกสัตว์
- [ ] **Gameplay Integrity:** ไม่มีการกดปุ่มที่ตัวโมเดลแล้วเสกสินค้าทันที วัตถุดิบและผลผลิตเชื่อมต่อผ่านระบบสต็อกจริง (`CargoInstance`) บนชั้นคลังสินค้า
- [ ] **Save/Load & Performance:** บันทึกและโหลดเกมแล้วตำแหน่ง การหมุน รุ่น Variant และสถานะพืช/สัตว์ไม่เพี้ยนหรือเกิดโมเดลซ้ำซ้อน และทดสอบวางรวมกันในโกดังขนาดใหญ่แล้วเฟรมเรตคงที่
