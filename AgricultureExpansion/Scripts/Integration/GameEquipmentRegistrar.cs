#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AgricultureExpansion.Models;
using AgricultureExpansion.Utilities;
using BAModAPI;
using BigAmbitions.Items;
using Buildings;
using Dialogs;
using Entities;
using Helpers;
using Services;
using UI.Smartphone.Apps.Contacts;
using UnityEngine;

namespace AgricultureExpansion.Integration
{
    /// <summary>
    /// Registers custom physical agricultural & food-processing equipment into ItemsGetter, PrefabCache,
    /// Furniture Stores, and AgriFarm Supply Co.
    /// Product & produce storage shelves use 100% Native Big Ambitions shelves/fridges directly
    /// (ba:itemname_palletshelf, ba:itemname_storageshelf, ba:itemname_industrialfridge, etc.).
    /// </summary>
    public sealed class GameEquipmentRegistrar
    {
        public const string EquipmentItemPrefix = "agrifarm:itemname_eq";
        public const string SupplierContactId = "agrifarm_supplier_contact";
        public const string SupplierDescriptionKey = "agrifarm.supplier.description";
        public static readonly Address SupplierAddress = new("agrifarm:street_harvest_lane", 204);

        /// <summary>
        /// Native Big Ambitions storage shelves, cold storage, produce crates, pallets, conveyors, and carts
        /// offered directly alongside farm machines so players use 100% native storage shelves for all produce.
        /// </summary>
        public static readonly string[] NativeWarehouseAndShelfItems =
        {
            "ba:itemname_palletshelf",
            "ba:itemname_storageshelf",
            "ba:itemname_industrialfridge",
            "ba:itemname_industrialfreezer",
            "ba:itemname_smallindustrialfreezer",
            "ba:itemname_woodenproductcrate",
            "ba:itemname_fruitpallet",
            "ba:itemname_pallet",
            "ba:itemname_conveyorbelt",
            "ba:itemname_handtruckspawner",
            "ba:itemname_flatbedspawnerstacked",
            "ba:itemname_recyclebin"
        };

        private static readonly FieldInfo? DefaultMarketPriceField =
            typeof(Item).GetField("defaultMarketPrice", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo? PrefabCacheField =
            typeof(PrefabHelper).GetField("PrefabCache", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly FieldInfo? ItemControllerCacheField =
            typeof(PrefabHelper).GetField("ItemControllerCache", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly FieldInfo? ShelfItemNamesField =
            typeof(BuildingHelper).GetField("ShelfItemNames", BindingFlags.NonPublic | BindingFlags.Static);

        private readonly List<string> _registeredItemNames = new();
        private readonly List<(string ItemName, string TemplateItemName, string? CustomVisualId)> _prefabMappings = new();
        private readonly Dictionary<Address, List<string>> _originalAddressCatalog = new();
        private readonly Dictionary<string, List<string>> _originalContactCatalog = new();
        private bool _itemsRegistered;
        private bool _cityHooked;

        public static string NormalizeSuffix(string id) => (id ?? string.Empty).Replace("_", string.Empty).ToLowerInvariant();
        public static string GetEquipmentItemName(string equipmentId) => EquipmentItemPrefix + NormalizeSuffix(equipmentId);

        /// <summary>
        /// Resolves the actual Big Ambitions itemName to place in buildings:
        /// returns native game shelf/fridge IDs for storage units, and mod item IDs for custom machines.
        /// </summary>
        public static string ResolvePlacementItemName(string equipmentId, FarmConfigDatabase? config = null)
        {
            var eq = config?.GetEquipment(equipmentId);
            if (eq != null && !string.IsNullOrWhiteSpace(eq.NativeItemName))
                return eq.NativeItemName;

            if (string.Equals(equipmentId, "farm_storage_rack", StringComparison.OrdinalIgnoreCase))
                return "ba:itemname_palletshelf";
            if (string.Equals(equipmentId, "farm_cold_storage", StringComparison.OrdinalIgnoreCase))
                return "ba:itemname_industrialfridge";

            return GetEquipmentItemName(equipmentId);
        }

        public static string ExtractPrefabKey(string itemName)
        {
            if (string.IsNullOrEmpty(itemName))
                return string.Empty;

            var parts = itemName.Split('_');
            return parts.Length >= 2 ? parts[1] : itemName;
        }

        public static string? TryExtractEquipmentId(string? itemName, FarmConfigDatabase? config = null)
        {
            if (string.IsNullOrEmpty(itemName) || !itemName!.StartsWith(EquipmentItemPrefix, StringComparison.OrdinalIgnoreCase))
                return null;

            string suffix = itemName.Substring(EquipmentItemPrefix.Length);
            if (config != null)
            {
                var match = config.Equipment.FirstOrDefault(e =>
                    string.Equals(NormalizeSuffix(e.EquipmentId), suffix, StringComparison.OrdinalIgnoreCase));
                if (match != null)
                    return match.EquipmentId;
            }

            return suffix switch
            {
                "hydroponicrack" => "hydroponic_rack",
                "verticalrack" => "vertical_rack",
                "dwctable" => "dwc_table",
                "seedlingtable" => "seedling_table",
                "watertank" => "water_tank",
                "nutrienttank" => "nutrient_tank",
                "ledgrowlight" => "led_grow_light",
                "climatecontrol" => "climate_control",
                "orchardplanter" => "orchard_planter",
                "irrigationsystem" => "irrigation_system",
                "fertilizermixer" => "fertilizer_mixer",
                "washingsortingstation" => "washing_sorting_station",
                "baggingmachine" => "bagging_machine",
                "chickenpen" => "chicken_pen",
                "eggcollectiontable" => "egg_collection_table",
                "dairycowpen" => "dairy_cow_pen",
                "livestockpen" => "livestock_pen",
                "pigpen" => "pig_pen",
                "feedtrough" => "feed_trough",
                "watertrough" => "water_trough",
                "milkingmachine" => "milking_machine",
                "milktank" => "milk_tank",
                "ventilationunit" => "ventilation_unit",
                "conveyorbelt" => "conveyor_belt",
                "vegetablewasher" => "vegetable_washer",
                "juicermachine" => "juicer_machine",
                "pasteurizermachine" => "pasteurizer_machine",
                "cheesevat" => "cheese_vat",
                "yogurttank" => "yogurt_tank",
                "bottlefiller" => "bottle_filler",
                "packagingmachine" => "packaging_machine",
                "butcherystation" => "butchery_station",
                "compostbin" => "compost_bin",
                "loadingstation" => "loading_station",
                "farmstoragerack" => "farm_storage_rack",
                "farmcoldstorage" => "farm_cold_storage",
                _ => suffix
            };
        }

        public static void MapPrefabToTemplate(string newItemName, string templateItemName, string? customEquipmentId = null)
        {
            try
            {
                string templateKey = ExtractPrefabKey(templateItemName);
                string newKey = ExtractPrefabKey(newItemName);

                ItemController? controller = null;
                try { controller = PrefabHelper.LoadItemControllerFromPrefab(templateItemName); } catch { }
                if (controller == null)
                {
                    try { controller = PrefabHelper.LoadItemControllerFromPrefab(templateKey); } catch { }
                }

                GameObject? prefab = controller != null ? controller.gameObject : null;
                if (prefab == null && !string.IsNullOrEmpty(templateKey))
                {
                    try { prefab = PrefabHelper.LoadPrefabAssetByName(templateKey); } catch { }
                    if (prefab != null && controller == null)
                        controller = prefab.GetComponent<ItemController>();
                }
                if (prefab == null)
                {
                    try { prefab = PrefabHelper.LoadPrefabAssetByName("smallbox"); } catch { }
                    if (prefab != null && controller == null)
                        controller = prefab.GetComponent<ItemController>();
                }
                if (!string.IsNullOrEmpty(customEquipmentId) && prefab != null)
                {
                    var customGo = FarmCustomModelBuilder.CreateCustomEquipmentPrefab(customEquipmentId!, prefab);
                    prefab = customGo;
                    var customCtrl = customGo.GetComponent<ItemController>();
                    if (customCtrl != null)
                    {
                        customCtrl.itemName = newItemName;
                        controller = customCtrl;
                    }
                }

                if (PrefabCacheField?.GetValue(null) is Dictionary<string, UnityEngine.Object> prefabCache)
                {
                    var matchingEntries = prefabCache
                        .Where(kv =>
                            !string.IsNullOrEmpty(templateKey) &&
                            kv.Key.IndexOf(templateKey, StringComparison.OrdinalIgnoreCase) >= 0 &&
                            kv.Key.IndexOf("agrifarm:", StringComparison.OrdinalIgnoreCase) < 0 &&
                            kv.Key.IndexOf("ardl:", StringComparison.OrdinalIgnoreCase) < 0 &&
                            !kv.Key.Contains("/eq") &&
                            !kv.Key.Contains("/furn"))
                        .ToList();

                    foreach (var kv in matchingEntries)
                    {
                        string mappedKey = ReplaceCaseInsensitive(kv.Key, templateKey, newKey);
                        if (!string.Equals(mappedKey, kv.Key, StringComparison.Ordinal))
                        {
                            UnityEngine.Object? val = kv.Value is ItemController
                                ? (UnityEngine.Object?)controller
                                : (UnityEngine.Object?)prefab ?? kv.Value;

                            if (val != null)
                                prefabCache[mappedKey] = val;
                        }
                    }

                    UnityEngine.Object? fallbackVal = (UnityEngine.Object?)prefab ?? controller;
                    if (fallbackVal != null)
                    {
                        prefabCache["Prefabs/" + newKey + ".prefab"] = fallbackVal;
                        prefabCache[newKey] = fallbackVal;
                        prefabCache[newItemName] = fallbackVal;
                        prefabCache["Prefabs/Items/" + newKey] = fallbackVal;
                        prefabCache["Items/" + newKey] = fallbackVal;
                    }
                }

                if (controller != null && ItemControllerCacheField?.GetValue(null) is Dictionary<string, ItemController> ctrlCache)
                {
                    ctrlCache[newKey] = controller;
                    ctrlCache[newItemName] = controller;
                }
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Could not map prefab cache for '{newItemName}': {ex.Message}");
            }
        }

        private static string ReplaceCaseInsensitive(string input, string search, string replacement)
        {
            if (string.IsNullOrEmpty(input) || string.IsNullOrEmpty(search))
                return input;

            int idx = input.IndexOf(search, StringComparison.OrdinalIgnoreCase);
            return idx < 0 ? input : input.Substring(0, idx) + replacement + input.Substring(idx + search.Length);
        }

        public void RegisterItemsEarly(FarmConfigDatabase config)
        {
            if (_itemsRegistered || ItemsGetter.AllItems == null)
                return;

            var allItems = ItemsGetter.AllItems
                .Where(i => i != null && !string.IsNullOrEmpty(i.itemName) && !ItemsGetter.IsModItem(i.itemName))
                .ToList();
            if (allItems.Count == 0)
                return;

            var tableTemplate = allItems.FirstOrDefault(i => i.itemName == "ba:itemname_table1")
                                ?? allItems.FirstOrDefault(i => (i.type & ItemType.Table) != 0 && i.isFurniture)
                                ?? allItems.FirstOrDefault(i => i.isFurniture);

            if (tableTemplate == null)
                return;

            // Collect all connectable modular item names so Big Ambitions allows flush 0.00m edge-to-edge placement!
            var connectableItemNames = new List<string>(NativeWarehouseAndShelfItems);
            foreach (var eq in config.Equipment)
            {
                if (!eq.IsStorageShelf && string.IsNullOrWhiteSpace(eq.NativeItemName))
                    connectableItemNames.Add(GetEquipmentItemName(eq.EquipmentId));
            }
            string[] overlapNeighbors = connectableItemNames.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

            int count = 0;
            var registeredItems = new List<Item>();

            foreach (var eq in config.Equipment)
            {
                // Storage shelves & cold storage use 100% Native Big Ambitions items directly (no duplicate mod shelf items!)
                if (eq.IsStorageShelf || !string.IsNullOrWhiteSpace(eq.NativeItemName))
                    continue;

                string itemName = GetEquipmentItemName(eq.EquipmentId);
                if (ItemsGetter.GetByName(itemName, suppressError: true) != null)
                    continue;

                try
                {
                    var item = UnityEngine.Object.Instantiate(tableTemplate);
                    item.name = itemName;
                    item.itemName = itemName;
                    item.isFurniture = true;
                    item.gridSize = 0.25f;
                    item.degreesPerRotation = 90f;
                    item.wallOverlapMargin = 0.05f;
                    item.itemsThatCanOverlapWith = overlapNeighbors;
                    item.wholesalePrice = Math.Max(50f, eq.PurchasePrice);
                    DefaultMarketPriceField?.SetValue(item, Math.Max(50f, eq.PurchasePrice));
                    item.isADemandedProduct = false;
                    item.isSpecialRivalOnly = false;
                    item.isSeasonalForSale = false;
                    item.buildingHeightRequirement = 0f;
                    item.furnitureRequirements = AgriProductionLineRequirement.BuildRequirementsForEquipment(eq.EquipmentId);
                    item.type &= ~ItemType.FactoryMachine;

                    // Register active farm stations & processing machines as native EmployeeWorkstations
                    // so BizMan Schedule & BuildingRegistration.GetAssignableItems can assign farm/factory workers directly.
                    bool isWorkableStation =
                        string.Equals(eq.StationKind, "CropStation", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(eq.StationKind, "OrchardStation", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(eq.StationKind, "LivestockPen", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(eq.StationKind, "ProcessingMachine", StringComparison.OrdinalIgnoreCase);

                    if (isWorkableStation)
                    {
                        item.assignable = true;
                        item.type |= ItemType.EmployeeWorkstation;
                        item.suitableSkills = GameSkillRegistrar.AllFarmSkillIds
                            .Concat(new[] { "ba:skill_factoryworker" })
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .ToArray();
                    }

                    ItemsGetter.RegisterModItem(item);
                    registeredItems.Add(item);
                    _registeredItemNames.Add(itemName);
                    _prefabMappings.Add((itemName, tableTemplate.itemName, eq.EquipmentId));
                    count++;
                }
                catch (Exception ex)
                {
                    ModLogger.Warn($"Failed to register equipment '{itemName}': {ex.Message}");
                }
            }

            try
            {
                if (ShelfItemNamesField?.GetValue(null) is HashSet<string> shelfSet)
                    shelfSet.Clear();
            }
            catch { }

            ModLogger.Info($"Early-registered {count} modular agricultural & processing machine(s) (using Native Big Ambitions shelves for produce storage).");
            _itemsRegistered = true;
        }

        public void EnsurePrefabsMapped(FarmConfigDatabase config)
        {
            if (!_itemsRegistered)
                RegisterItemsEarly(config);

            foreach (var (itemName, templateItemName, customVisualId) in _prefabMappings)
            {
                MapPrefabToTemplate(itemName, templateItemName, customVisualId);
                GameItemVisualHelper.RegisterItemIcon(itemName, templateItemName, null, "ba:itemname_table1");
            }
        }

        public void RegisterCitySupplyAndPrefabs(FarmConfigDatabase config)
        {
            EnsurePrefabsMapped(config);

            if (_cityHooked || _registeredItemNames.Count == 0)
                return;

            // Offer custom farm machines + native game shelves/fridges/conveyors/pallets at AgriFarm Supply Co.
            var supplierCatalog = _registeredItemNames
                .Concat(NativeWarehouseAndShelfItems.Where(id => ItemsGetter.GetByName(id, suppressError: true) != null))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            RegisterSupplierContact(supplierCatalog);
            AddToFurnitureStores(_registeredItemNames);
            _cityHooked = true;
        }

        public void ResetCityHooks()
        {
            try
            {
                ContractItemsForSaleService.RemoveContact(SupplierContactId);
                ContractItemsForSaleService.RemoveContactForAddress(SupplierAddress);
            }
            catch { }

            foreach (var kv in _originalAddressCatalog)
            {
                try { ContractItemsForSaleService.SetItemsForAddress(kv.Key, kv.Value); } catch { }
            }
            _originalAddressCatalog.Clear();

            foreach (var kv in _originalContactCatalog)
            {
                try { ContractItemsForSaleService.SetItemsForContact(kv.Key, kv.Value); } catch { }
            }
            _originalContactCatalog.Clear();
            _cityHooked = false;
        }

        public void UnregisterAll()
        {
            ResetCityHooks();
            FarmCustomModelBuilder.CleanupAll();
            AgriProductionLineRequirement.CleanupAll();

            foreach (var itemName in _registeredItemNames)
            {
                try { ItemsGetter.UnregisterModItem(itemName); } catch { }
            }
            _registeredItemNames.Clear();
            _prefabMappings.Clear();
            _itemsRegistered = false;
        }

        private void RegisterSupplierContact(List<string> allItemNames)
        {
            try
            {
                ContractItemsForSaleService.SetContactForAddress(SupplierAddress, SupplierContactId);
                ContractItemsForSaleService.SetItemsForContact(SupplierContactId, new HashSet<string>(allItemNames));

                var contact = Contact.GetContact(SupplierContactId, ContactCategoryName.FurnitureAndEquipment, SupplierDescriptionKey);
                if (contact != null)
                {
                    var dialogType = (CallDialogType)ModEnumHash.GetSafeHash("agrifarm_supplier_dialog");
                    contact.callDialogTypeOverride = dialogType;
                    CallDialogFactory.RegisterDialog(dialogType, () => new FarmSupplierDialog());

                    if (contact.messagesQueue == null || contact.messagesQueue.Count == 0)
                        contact.SendMessage(new TextMessage("agrifarm.supplier.welcome_sms"), sendNotificationInstantly: false);
                }

                ModLogger.Info($"Registered AgriFarm Supply Co. Phone Contact ({allItemNames.Count} machines & native warehouse shelves).");
            }
            catch (Exception ex)
            {
                ModLogger.Error("Failed to register AgriFarm Supply Co. Phone Contact", ex);
            }
        }

        private void AddToFurnitureStores(List<string> itemNames)
        {
            if (BuildingHelper.SpecialServiceBuildings == null)
                return;

            foreach (var kv in BuildingHelper.SpecialServiceBuildings)
            {
                if (kv.Value?.SpecialService?.settings is not FurnitureStoreSettings)
                    continue;

                try
                {
                    if (ContractItemsForSaleService.TryGetItemsForAddress(kv.Key, out var existing) && existing != null)
                    {
                        if (!_originalAddressCatalog.ContainsKey(kv.Key))
                            _originalAddressCatalog[kv.Key] = existing.ToList();

                        ContractItemsForSaleService.SetItemsForAddress(kv.Key, existing.Concat(itemNames).Distinct(StringComparer.OrdinalIgnoreCase).ToList());
                    }

                    if (ContractItemsForSaleService.TryGetContactIdForAddress(kv.Key, out var contactId) && !string.IsNullOrEmpty(contactId))
                    {
                        if (ContractItemsForSaleService.TryGetItemsForContact(contactId, out var cItems) && cItems != null)
                        {
                            if (!_originalContactCatalog.ContainsKey(contactId))
                                _originalContactCatalog[contactId] = cItems.ToList();

                            ContractItemsForSaleService.SetItemsForContact(contactId, cItems.Concat(itemNames).Distinct(StringComparer.OrdinalIgnoreCase).ToList());
                        }
                    }
                }
                catch { }
            }
        }
    }
}
