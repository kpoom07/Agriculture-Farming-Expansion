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
    /// Registers all 23 physical agricultural equipment items (Hydroponics, Orchard, Livestock, Processing, Storage)
    /// into Big Ambitions' ItemsGetter, PrefabHelper.PrefabCache, Furniture Stores, Importers,
    /// and a dedicated Phone Contact ("AgriFarm Supply Co.").
    /// </summary>
    public sealed class GameEquipmentRegistrar
    {
        public const string EquipmentItemPrefix = "agrifarm:itemname_eq";
        public const string SupplierContactId = "agrifarm_supplier_contact";
        public const string SupplierDescriptionKey = "agrifarm.supplier.description";
        public static readonly Address SupplierAddress = new("agrifarm:street_harvest_lane", 204);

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
        private readonly List<(ImportExportSettings Settings, string ItemName)> _addedImporterEntries = new();
        private bool _itemsRegistered;
        private bool _cityHooked;

        public static string NormalizeSuffix(string id) => (id ?? string.Empty).Replace("_", string.Empty).ToLowerInvariant();
        public static string GetEquipmentItemName(string equipmentId) => EquipmentItemPrefix + NormalizeSuffix(equipmentId);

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
                "watertank" => "water_tank",
                "nutrienttank" => "nutrient_tank",
                "ledgrowlight" => "led_grow_light",
                "climatecontrol" => "climate_control",
                "orchardplanter" => "orchard_planter",
                "irrigationsystem" => "irrigation_system",
                "chickenpen" => "chicken_pen",
                "dairycowpen" => "dairy_cow_pen",
                "livestockpen" => "livestock_pen",
                "feedtrough" => "feed_trough",
                "watertrough" => "water_trough",
                "milkingmachine" => "milking_machine",
                "ventilationunit" => "ventilation_unit",
                "washingsortingstation" => "washing_sorting_station",
                "juicermachine" => "juicer_machine",
                "pasteurizermachine" => "pasteurizer_machine",
                "packagingmachine" => "packaging_machine",
                "butcherystation" => "butchery_station",
                "compostbin" => "compost_bin",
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
                if (!string.IsNullOrEmpty(customEquipmentId) && prefab != null)
                {
                    var customGo = FarmCustomModelBuilder.CreateCustomEquipmentPrefab(customEquipmentId!, prefab);
                    prefab = customGo;
                    var customCtrl = customGo.GetComponent<ItemController>();
                    if (customCtrl != null)
                        controller = customCtrl;
                }

                if (PrefabCacheField?.GetValue(null) is Dictionary<string, UnityEngine.Object> prefabCache)
                {
                    var matchingEntries = prefabCache
                        .Where(kv => !string.IsNullOrEmpty(templateKey) && kv.Key.IndexOf(templateKey, StringComparison.OrdinalIgnoreCase) >= 0)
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
                        if (!prefabCache.ContainsKey(newKey)) prefabCache[newKey] = fallbackVal;
                        if (!prefabCache.ContainsKey(newItemName)) prefabCache[newItemName] = fallbackVal;
                        if (!prefabCache.ContainsKey("Prefabs/Items/" + newKey)) prefabCache["Prefabs/Items/" + newKey] = fallbackVal;
                        if (!prefabCache.ContainsKey("Items/" + newKey)) prefabCache["Items/" + newKey] = fallbackVal;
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
            var storageTemplate = allItems.FirstOrDefault(i =>
                                      i.isFurniture &&
                                      (i.type & ItemType.StorageShelf) != 0 &&
                                      i.cargoCapacity > 0 &&
                                      i.itemName.IndexOf("pallet", StringComparison.OrdinalIgnoreCase) < 0)
                                  ?? tableTemplate;

            if (tableTemplate == null)
                return;

            int count = 0;
            foreach (var eq in config.Equipment)
            {
                string itemName = GetEquipmentItemName(eq.EquipmentId);
                if (ItemsGetter.GetByName(itemName, suppressError: true) != null)
                    continue;

                var template = eq.IsStorageShelf ? (storageTemplate ?? tableTemplate) : tableTemplate;
                string? customVisual = eq.IsStorageShelf ? null : eq.EquipmentId;

                try
                {
                    var item = UnityEngine.Object.Instantiate(template);
                    item.name = itemName;
                    item.itemName = itemName;
                    item.isFurniture = true;
                    item.wholesalePrice = Math.Max(50f, eq.PurchasePrice);
                    DefaultMarketPriceField?.SetValue(item, Math.Max(50f, eq.PurchasePrice));
                    item.isADemandedProduct = false;
                    item.isSpecialRivalOnly = false;
                    item.isSeasonalForSale = false;
                    item.buildingHeightRequirement = 0f;
                    item.furnitureRequirements = new List<FurnitureRequirement>();
                    item.type &= ~ItemType.FactoryMachine;

                    ItemsGetter.RegisterModItem(item);
                    _registeredItemNames.Add(itemName);
                    _prefabMappings.Add((itemName, template.itemName, customVisual));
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

            ModLogger.Info($"Early-registered {count} physical farm equipment item(s) into ItemsGetter.");
            _itemsRegistered = true;
        }

        public void RegisterCitySupplyAndPrefabs(FarmConfigDatabase config)
        {
            if (!_itemsRegistered)
                RegisterItemsEarly(config);

            foreach (var (itemName, templateItemName, customVisualId) in _prefabMappings)
            {
                MapPrefabToTemplate(itemName, templateItemName, customVisualId);
            }

            if (_cityHooked || _registeredItemNames.Count == 0)
                return;

            RegisterSupplierContact(_registeredItemNames);
            AddToFurnitureStores(_registeredItemNames);
            AddToImporters(_registeredItemNames);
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

            foreach (var (settings, itemName) in _addedImporterEntries)
            {
                try { settings.itemsAvailable?.Remove(itemName); } catch { }
            }
            _addedImporterEntries.Clear();
            _cityHooked = false;
        }

        public void UnregisterAll()
        {
            ResetCityHooks();
            FarmCustomModelBuilder.CleanupAll();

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

                ModLogger.Info($"Registered AgriFarm Supply Co. Phone Contact ({allItemNames.Count} equipment items).");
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

        private void AddToImporters(List<string> itemNames)
        {
            try
            {
                var importers = BuildingHelper.GetImportExportBuildingRegistrations();
                if (importers == null)
                    return;

                foreach (var reg in importers)
                {
                    var building = BuildingHelper.GetBuilding(reg.Address);
                    if (building?.SpecialService?.settings is ImportExportSettings settings && settings.itemsAvailable != null)
                    {
                        foreach (var itemName in itemNames)
                        {
                            if (!settings.itemsAvailable.Contains(itemName))
                            {
                                settings.itemsAvailable.Add(itemName);
                                _addedImporterEntries.Add((settings, itemName));
                            }
                        }
                    }
                }
            }
            catch { }
        }
    }
}
