# Big Ambitions Agriculture Mod
# 3D Asset Design Specification — Hydroponics Vertical Farming Rack

**Version:** 1.0  
**Status:** Prototype specification  
**Target:** Big Ambitions  
**Art direction:** Stylized Realistic, consistent with Big Ambitions  
**Purpose:** First 3D asset prototype and reusable production standard for the Agriculture Asset Pack

---

## 1. เป้าหมาย

เอกสารนี้กำหนดการออกแบบโมเดล 3D ชิ้นแรกของ Mod คือ **Hydroponics Vertical Farming Rack** ชั้นปลูกผักไฮโดรโปนิกส์แนวตั้งสำหรับใช้งานในโรงงานหรือโกดังของ Big Ambitions

โมเดลต้องเป็นอุปกรณ์ที่ผู้เล่นวางและจัด Layout ได้จริง เชื่อมต่อระบบน้ำ สารอาหาร ไฟฟ้า และระบบผลิต มีจุดให้ NPC เดินไปทำงาน รวมถึงรองรับการปลูก เติบโต เก็บเกี่ยว และบำรุงรักษา

> ข้อควรระวัง: ขนาด Grid, Pivot, แกนพิกัด, Shader, Texture format, Collision format และ Import pipeline ต้องตรวจสอบจาก Asset จริงและ Mod SDK/API ของ Big Ambitions ก่อนล็อกค่าขั้นสุดท้าย ตัวเลขในเอกสารนี้เป็นค่า Blockout เบื้องต้น ไม่ใช่ค่าที่รับรองว่าเกมใช้โดยตรง

## 2. Design Overview

### 2.1 รูปลักษณ์

ชั้นปลูกแนวตั้งสไตล์อุตสาหกรรม ประกอบด้วย:
- โครงเหล็กสี่เสา
- ชั้นปลูก 4 ระดับ
- ถาดปลูกและช่องวางกระถางแบบ Modular
- LED Grow Light ใต้ชั้น
- ท่อจ่ายน้ำและท่อระบาย/หมุนเวียน
- ถัง Nutrient Solution
- ปั๊มน้ำ
- แผงควบคุม
- ช่องด้านหน้าให้พนักงานเข้าถึงเพื่อเก็บเกี่ยวและซ่อมบำรุง

**Silhouette:** สี่เหลี่ยมผืนผ้าสูง อ่านรูปทรงชัดจากมุม Isometric ของเกม ไม่ใช้รายละเอียดเล็กมากเกินไป

### 2.2 Visual Language

| ส่วน | รูปแบบ |
|---|---|
| โครงหลัก | เหล็กพ่นสีเทาเข้มหรือเทาอ่อน |
| ถาดปลูก | พลาสติก/โลหะสีขาวหรือเทาอ่อน |
| ท่อน้ำ | PVC สีเทาหรือขาว |
| ถังสารอาหาร | พลาสติกทึบสีขาวขุ่นหรือฟ้า |
| Grow Light | Housing สีขาว แสงขาวอมม่วงอ่อน |
| Control Panel | กล่องโลหะ หน้าจอสีเข้ม |
| Safety Detail | สติกเกอร์เตือนขนาดเล็ก |

ใช้สี Accent เช่น เขียว ฟ้า หรือส้มเพื่อแยกชิ้นส่วน แต่ไม่ใช้สีสดทุกชิ้นจนดูเป็นของเล่น

## 3. ขนาดและสัดส่วนเบื้องต้น

### 3.1 Blockout Dimensions

ค่าเริ่มต้นสำหรับ Blockout ใน Blender:

| Dimension | ค่าเริ่มต้น |
|---|---:|
| Width | 2.0 m |
| Depth | 1.2 m |
| Height | 2.2 m |
| Growing levels | 4 |
| Front working access | อย่างน้อย 0.8 m |
| Side service clearance | ประมาณ 0.3–0.5 m หาก Layout อนุญาต |

ต้องปรับตาม Grid และสัดส่วนตัวละครในเกมหลังตรวจสอบ Asset reference จริง

### 3.2 Proportion Rules

- ความสูงไม่บดบังมุมกล้องหรือดูใหญ่เกินอุปกรณ์โรงงานอื่น
- ความลึกเพียงพอให้ถาดและท่ออยู่ภายในโครง
- แต่ละชั้นมีช่องว่างสำหรับต้นผักและ Grow Light
- ด้านหน้าเปิดโล่งให้ NPC เข้าถึง
- ถังและปั๊มไม่ยื่นเข้าไปในทางเดินหลัก
- ไม่มีชิ้นส่วนลอยหรือซ้อนกันโดยไม่ตั้งใจ

## 4. Component Breakdown

แยก Mesh เป็น Component เพื่อทำ Variant และซ่อมบำรุงได้ง่าย

| Component ID | Component | รายละเอียด |
|---|---|---|
| HVR_FRAME | Main Frame | เสาและคานโครงสร้าง |
| HVR_TRAY | Growing Tray | ถาดปลูกแต่ละระดับ |
| HVR_CHANNEL | Plant Channels | รางปลูก/ช่องวางกระถาง |
| HVR_LIGHT | LED Grow Light | โคมไฟใต้ชั้น |
| HVR_WATER_IN | Water Inlet | จุดรับน้ำ |
| HVR_NUTRIENT | Nutrient Tank | ถังสารอาหาร |
| HVR_PUMP | Water Pump | ปั๊มหมุนเวียนน้ำ |
| HVR_PIPE_IN | Supply Pipe | ท่อจ่าย |
| HVR_PIPE_OUT | Drain Pipe | ท่อกลับ/ระบาย |
| HVR_CONTROL | Control Panel | แผงควบคุม |
| HVR_CABLE | Cable Set | สายไฟและรางเก็บสาย |
| HVR_FOOT | Support Feet | ฐานรองและปรับระดับ |

Main Frame, Tray, Light และ Tank ควรเป็น Mesh แยกกัน เพื่อรองรับการเปลี่ยนชิ้นส่วนและทำ LOD

## 5. Concept View Requirements

ก่อนขึ้นโมเดลจริง ต้องจัดทำภาพอ้างอิง:

1. **Front View** — เห็นชั้นปลูกทั้ง 4 ระดับและแผงควบคุม
2. **Side View** — เห็นความลึก ถัง ปั๊ม และแนวท่อ
3. **Back View** — เห็นท่อจ่าย/ท่อกลับ สายไฟ และจุด Service
4. **Isometric View** — ภาพหลักสำหรับตรวจรูปร่าง
5. **Exploded View** — แยก Component ให้เห็นวิธีประกอบ
6. **Top View** — ตรวจ Footprint และตำแหน่งท่อ
7. **Interaction View** — แสดงจุดยืน NPC และตำแหน่งทำงาน

ทุกภาพต้องแสดงโมเดลเดียวกัน สัดส่วนและตำแหน่ง Component ต้องตรงกัน

## 6. Materials & Textures

### 6.1 Material Set

| Material ID | ใช้กับ | คุณสมบัติ |
|---|---|---|
| MAT_Metal_Painted | โครงเหล็ก | Painted metal, roughness ปานกลาง |
| MAT_Stainless | ปั๊ม/ข้อต่อ | Stainless steel |
| MAT_Plastic_White | ถาดปลูก | Matte plastic |
| MAT_PVC | ท่อ | PVC กึ่งด้าน |
| MAT_Tank | ถังสารอาหาร | Opaque plastic |
| MAT_LED | Grow Light | Emissive เฉพาะหลอด |
| MAT_Screen | หน้าจอ | Dark glass |
| MAT_Rubber | ฐาน/ซีล | Rubber |

### 6.2 Texture Guidelines

- ใช้ Texture Resolution เท่าที่จำเป็นกับขนาดที่เห็นในเกม
- หลีกเลี่ยงตัวหนังสือเล็กที่อ่านไม่ออกจากมุม Isometric
- ใช้ Roughness/Metallic แยกวัสดุให้ชัด
- หลีกเลี่ยง Noise และคราบสกปรกมากเกินไป
- ใช้ Decal เตือนเฉพาะจุดที่มีเหตุผล
- ตรวจสอบ Material/Shader กับ Renderer ของเกม

### 6.3 Visual States

เตรียมแนวทางสำหรับ:
- Powered Off
- Powered On
- Needs Maintenance
- Water Supply Problem
- Nutrient Problem
- Pest/Disease Warning

หาก API ไม่รองรับการเปลี่ยน Material Runtime ให้ใช้ Indicator หรือ UI state แทน ห้ามสร้าง Mesh ซ้ำจำนวนมากโดยไม่จำเป็น

## 7. Geometry & Optimization

### 7.1 Modeling Rules

- ใช้ Bevel เฉพาะขอบที่ช่วยจับแสง
- หลีกเลี่ยงชิ้นส่วนเล็กที่ไม่มีผลต่อ Silhouette
- ใช้ Linked Mesh/Instancing กับชิ้นส่วนซ้ำ เช่น เสา น็อต และโคมไฟ
- ซ่อนพื้นผิวที่มองไม่เห็นเมื่อประกอบเสร็จ
- ใช้ Normal/Texture แทน Geometry สำหรับรายละเอียดเล็ก
- แยก Moving Parts เฉพาะชิ้นส่วนที่ต้อง Animation จริง

### 7.2 Polygon Budget — Initial Target

ตัวเลขเป็นเป้าหมายเริ่มต้น ต้อง Profiling ในเกมจริงก่อนกำหนด Final Budget

| Detail Level | Triangle Target |
|---|---:|
| LOD0 | 8,000–15,000 |
| LOD1 | 3,500–7,000 |
| LOD2 | 1,000–2,500 |
| Collision | ต่ำที่สุดเท่าที่จำเป็น |

หากเกมไม่มีระบบ LOD ที่ Mod เข้าถึงได้ ให้ใช้ Mesh ชุดเดียวที่เหมาะสมและลด Geometry ตั้งแต่ต้น

### 7.3 LOD Rules

- LOD0: รายละเอียดเต็มสำหรับระยะใกล้
- LOD1: ลดท่อ น็อต และชิ้นส่วนซ้ำที่ไม่เห็นชัด
- LOD2: คง Silhouette และ Component หลัก
- ตรวจ Pop-in และ Shading ระหว่าง LOD

## 8. Pivot, Origin & Transform

ค่าเริ่มต้นสำหรับ Blender:
- Origin อยู่กึ่งกลาง Footprint ที่ระดับพื้น หรือใช้ Convention เดียวกับ Asset reference ของเกม
- Apply Rotation และ Scale ก่อน Export
- ตั้งชื่อ Object ให้สื่อความหมาย
- ใช้แกน Up/Forward ตาม Export pipeline ของเกม
- ห้ามมี Negative Scale ที่ยังไม่ Apply
- ตรวจ Transform หลัง Import กลับเข้าโปรเจกต์ทดสอบ

**ต้องยืนยัน Pivot และ Axis จาก Asset จริงของ Big Ambitions ก่อน Export Final**

## 9. Collision & Placement

### 9.1 Collision Layout

แยก Collision ออกจาก Render Mesh:
- Main frame collision
- Tank collision
- Pump/control box collision
- Tray collision เฉพาะเมื่อจำเป็น

ข้อกำหนด:
- Collision ต้องไม่ปิดกั้นช่องที่ NPC ต้องเดินผ่าน
- ไม่มี Collision ซ้อนกันจำนวนมากโดยไม่จำเป็น
- หลีกเลี่ยง Triangle Mesh collision แบบละเอียดกับทุกชิ้นส่วน เว้นแต่ API กำหนด
- ทดสอบการเดินชนและการเข้าถึงอุปกรณ์ในเกมจริง

### 9.2 Placement Footprint

| Property | Initial Value |
|---|---|
| Base footprint | 2.0 m × 1.2 m |
| Rotation | 90-degree increments |
| Access zone | เว้นพื้นที่ด้านหน้า |
| Service zone | ด้านที่เข้าถึงปั๊ม/Control Panel |

ค่าระยะต้อง Mapping กับ Grid จริงของเกม ห้ามสมมติว่า 1 เมตรเท่ากับ 1 Grid unit

## 10. Interaction & NPC Workpoints

กำหนดจุดทำงานเป็น Transform/Empty หรือ Metadata แยกจาก Render Mesh

| Workpoint ID | ตำแหน่ง | NPC Activity |
|---|---|---|
| WP_FRONT_LEFT | ด้านหน้าซ้าย | Inspect plants |
| WP_FRONT_RIGHT | ด้านหน้าขวา | Harvest |
| WP_CONTROL | หน้า Control Panel | Operate controls |
| WP_TANK | ด้านถัง | Refill water/nutrients |
| WP_SERVICE | ด้าน Service | Maintenance |

### 10.1 Player Interaction

ใช้ Interaction สำหรับ:
- ดูสถานะเครื่อง
- ดูระดับน้ำและ Nutrient
- เปิด/ปิดระบบ หากเกมรองรับ
- ตั้งค่าชนิดพืช
- ดูความคืบหน้าการเติบโต
- ตรวจสอบปัญหาและ Maintenance

**ห้ามให้การกดปุ่ม Interaction สร้างผลผลิตทันที**

### 10.2 NPC Interaction

NPC Task ที่ต้องรองรับ:
- Inspect crop
- Refill water
- Refill nutrients
- Harvest mature crops
- Remove damaged plants
- Clean tray
- Perform maintenance

NPC ต้องเดินไปยัง Workpoint ที่ถูกต้องและไม่เดินทะลุชั้นปลูกหรือถัง

หาก API ไม่รองรับ Custom NPC Navigation ให้ระบุเป็น `Not Supported` หรือใช้ Background Simulation ที่เปิดเผยข้อจำกัดอย่างชัดเจน

## 11. Production Input/Output Anchors

| Anchor ID | Type | Purpose |
|---|---|---|
| ANCHOR_WATER_IN | Input | รับน้ำ |
| ANCHOR_NUTRIENT_IN | Input | รับสารอาหาร |
| ANCHOR_POWER | Input | รับไฟฟ้า |
| ANCHOR_SEED_IN | Input | รับเมล็ด/ต้นกล้า |
| ANCHOR_HARVEST_OUT | Output | ส่งผลผลิต |
| ANCHOR_WASTE_OUT | Output | ส่งเศษพืช/ของเสีย |

Anchor เป็นข้อมูลตำแหน่งที่ระบบ Production/Logistics อ่านได้ ไม่จำเป็นต้องเป็น Mesh ที่มองเห็น

### 11.1 Production Flow

1. รับเมล็ดหรือต้นกล้า
2. ตรวจสอบน้ำและ Nutrient
3. ตรวจสอบไฟฟ้าและสถานะเครื่อง
4. เริ่มรอบปลูก
5. อัปเดต Growth ตามเวลาเกม
6. ตรวจสอบ Pest/Disease และสภาพแวดล้อม
7. เมื่อพืชโตเต็มที่ ให้สร้าง Harvest Task
8. NPC เก็บเกี่ยว
9. ผลผลิตเข้าสู่ Inventory ผ่านระบบเกม
10. เศษพืชเข้าสู่ Waste/Compost flow หากรองรับ

Production Logic ต้องอยู่ในระบบ Mod ไม่ควรฝัง Business Logic ลงใน Mesh หรือ Material

## 12. Variants

ใช้ Base Mesh ร่วมกันและเปลี่ยน Configuration/Material/Component เท่าที่ทำได้

| Variant ID | Description |
|---|---|
| HVR_BASIC | รุ่นเริ่มต้น 3 ชั้น |
| HVR_STANDARD | รุ่นมาตรฐาน 4 ชั้น |
| HVR_PRO | รุ่น Commercial 5 ชั้น |
| HVR_PREMIUM | รุ่นควบคุมสภาพแวดล้อมขั้นสูง |
| HVR_EMPTY | ชั้นเปล่าสำหรับวางถาด/อุปกรณ์ภายหลัง |

Variant ต้องมีข้อมูล:
- Purchase price
- Maintenance cost
- Power consumption
- Water consumption
- Nutrient consumption
- Production capacity
- Supported crop types
- Footprint
- Workpoints
- Input/Output anchors

อย่ากำหนดตัวเลข Economy จนกว่าจะมี Balance Specification แยกต่างหาก

## 13. Blender Scene Organization

```text
HVR_VerticalFarmingRack
├── 00_REFERENCE
├── 01_FRAME
├── 02_GROW_TRAYS
├── 03_GROW_LIGHTS
├── 04_WATER_SYSTEM
├── 05_NUTRIENT_TANK
├── 06_PUMP_AND_CONTROL
├── 07_CABLES_AND_DETAILS
├── 08_COLLISION
├── 09_LOD
├── 10_WORKPOINTS
└── 11_INPUT_OUTPUT_ANCHORS
```

Naming convention:

```text
SM_HVR_Frame
SM_HVR_Tray
SM_HVR_GrowLight
SM_HVR_NutrientTank
SM_HVR_Pump
SM_HVR_ControlPanel
COL_HVR_Main
COL_HVR_Tank
WP_HVR_Harvest_L
WP_HVR_Harvest_R
ANCHOR_HVR_WaterIn
ANCHOR_HVR_HarvestOut
```

หากตรวจพบ Naming Standard ของเกม/Mod อยู่แล้ว ให้ใช้ Convention เดิมแทน

## 14. Export & Import Pipeline

ห้ามสมมติว่าเกมรองรับ FBX, OBJ หรือ glTF โดยตรง ต้องตรวจสอบ Asset pipeline ของ Big Ambitions และ Mod SDK ก่อน

ขั้นตอน:
1. ตรวจสอบ Asset reference ของเกม
2. สร้าง Blockout ใน Blender
3. ตรวจสัดส่วนกับตัวละครและ Grid
4. สร้าง High/Low detail ตามความจำเป็น
5. ทำ UV และ Material
6. สร้าง Collision
7. กำหนด Pivot/Transform
8. สร้าง Workpoints และ Anchors เป็น Metadata
9. Export ด้วย Format ที่เกม/SDK รองรับ
10. Import เข้า Test Mod
11. ตรวจ Material, Scale, Rotation และ Collision
12. ทดสอบ Placement และ NPC access
13. ทำ Profiling
14. Lock Asset version

## 15. Acceptance Criteria

Prototype ผ่านเมื่อ:
- รูปร่างและสัดส่วนสอดคล้องกับ Big Ambitions
- มี Front, Side, Back, Isometric, Top และ Exploded reference
- แยก Component และ Material ถูกต้อง
- Pivot และ Scale ถูกต้องตามเกม
- Collision ไม่ขวาง NPC work area
- วางในพื้นที่โรงงาน/โกดังได้
- หมุนและจัด Layout ได้
- มี Input/Output anchors
- มี NPC Workpoints
- ไม่มีผลผลิตเกิดจากการกด Interaction โดยตรง
- ใช้ Resource และ Production logic ของ Mod
- Save/Load แล้วไม่เกิดวัตถุซ้ำ
- Performance ผ่านการทดสอบเมื่อวางอุปกรณ์หลายชิ้น

## 16. POC Test Plan

### Test A — Visual
- Import โมเดลใน Test Scene
- ตรวจ Isometric readability
- ตรวจ Material และ Lighting
- ตรวจ Scale เทียบกับตัวละคร

### Test B — Placement
- วางชิดผนังและกลางพื้นที่
- วางหลาย Rack ต่อกัน
- หมุน 90/180/270 องศา
- ตรวจ Collision และ Access Zone

### Test C — NPC
- สั่ง NPC ไปเติมน้ำ
- สั่ง NPC ตรวจพืช
- สั่ง NPC เก็บเกี่ยว
- ตรวจว่า NPC ไม่ติด Collision

### Test D — Production
- ใส่ Seedling
- ใช้น้ำและ Nutrient
- ใช้ไฟฟ้า
- เดิน Growth ตามเวลา
- สร้าง Harvest Task
- รับผลผลิตเข้า Inventory
- ตรวจ Resource Consumption

### Test E — Save/Load
- วาง Rack และเริ่มปลูก
- บันทึกและโหลดเกม
- ตรวจตำแหน่ง อุปกรณ์ สถานะการปลูก และ Inventory
- ตรวจว่าไม่มีการสร้างผลผลิตซ้ำ

## 17. Deliverables

1. Concept sheet: Front, Side, Back, Isometric, Top
2. Exploded component sheet
3. Blender source file (`.blend`) เมื่อสร้างโมเดลจริง
4. Exported game asset ใน Format ที่ SDK รองรับ
5. Texture files
6. Collision mesh
7. Workpoint/Anchor metadata
8. Asset configuration data
9. Preview render
10. Test report

**เอกสารนี้เป็น Design Specification และ Concept Production Brief ไม่ใช่ไฟล์โมเดล 3D สำเร็จรูป**

---

## Appendix A — Agriculture Asset Pack Roadmap

ใช้มาตรฐานเดียวกันกับ Asset Pack ทั้งหมด รายการต่อไปนี้เป็นแผนเริ่มต้น ไม่ได้หมายความว่าทุกชิ้นต้องสร้าง Mesh ใหม่ หากมี Asset เกมเดิมที่นำกลับมาใช้ได้อย่างถูกต้องตาม License ให้ Reuse ก่อน

| Category | Planned Assets |
|---|---|
| Hydroponics & Greenhouse | NFT Rack, DWC Table, Vertical Rack, Grow Light, Nutrient Tank, Water Pump, Seedling Table, Climate Controller, Grow Tray, Irrigation Pipe, Harvest Cart, Plant Workbench |
| Farm Equipment | Seeder, Fertilizer Mixer, Water Filter, Dosing Unit, Sorting Machine, Washing Machine, Grading Machine, Bagging Machine, Crop Scale, Maintenance Bench |
| Livestock | Chicken Coop, Nest Box, Feeder, Waterer, Egg Collection Table, Milking Station, Milk Tank, Feed Storage, Animal Pen, Cleaning Station |
| Food Processing | Conveyor, Vegetable Washer, Cutter, Mixer, Pasteurizer, Cheese Vat, Yogurt Tank, Juice Press, Bottle Filler, Sealing Machine, Labeler, Packing Table |
| Warehouse & Logistics | Pallet Rack, Produce Crate, Storage Bin, Pallet, Hand Pallet Truck, Utility Cart, Cold Storage Unit, Loading Station, Delivery Cage, Waste Bin |

จำนวนรายการเป็นแผนงานเริ่มต้น ต้องรวม/แยก Asset ตามการใช้งานจริงและข้อจำกัดของเกม
