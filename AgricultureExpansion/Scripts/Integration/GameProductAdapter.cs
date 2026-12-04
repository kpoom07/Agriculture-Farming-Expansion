#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AgricultureExpansion.Utilities;
using BigAmbitions.Items;
using Buildings;
using Helpers;

namespace AgricultureExpansion.Integration
{
    /// <summary>
    /// Registers new farm seeds, supplies, fresh produce, animal products, and processed foods
    /// into Big Ambitions' ItemsGetter, ShowcaseShelves, Supermarket/FruitStore/FastFood catalogs,
    /// Importers (for farm inputs), and ProductMarketHelper.
    /// Existing vanilla items (ba:itemname_*) are NEVER duplicated.
    /// </summary>
    public sealed class GameProductAdapter : IFarmProductAdapter
    {
        private sealed class ModProductSpec
        {
            public string ItemId { get; }
            public string TemplateItemId { get; }
            public float WholesalePrice { get; }
            public float RetailPrice { get; }
            public bool IsRetailSalable { get; }
            public bool IsImporterInput { get; }

            public ModProductSpec(string id, string template, float wholesale, float retail, bool retailSalable, bool importerInput)
            {
                ItemId = id;
                TemplateItemId = template;
                WholesalePrice = wholesale;
                RetailPrice = retail;
                IsRetailSalable = retailSalable;
                IsImporterInput = importerInput;
            }
        }

        private static readonly FieldInfo? DefaultMarketPriceField =
            typeof(Item).GetField("defaultMarketPrice", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly ModProductSpec[] AllModProducts =
        {
            // Seeds & Saplings (Inputs available via Importers)
            new("agrifarm:itemname_spinachseeds", "ba:itemname_lettuceseeds", 6f, 10f, false, true),
            new("agrifarm:itemname_cucumberseeds", "ba:itemname_tomatoseeds", 7f, 12f, false, true),
            new("agrifarm:itemname_strawberryseeds", "ba:itemname_tomatoseeds", 12f, 18f, false, true),
            new("agrifarm:itemname_pepperseeds", "ba:itemname_tomatoseeds", 8f, 13f, false, true),
            new("agrifarm:itemname_basilseeds", "ba:itemname_lettuceseeds", 6f, 10f, false, true),
            new("agrifarm:itemname_mushroomspores", "ba:itemname_lettuceseeds", 9f, 15f, false, true),
            new("agrifarm:itemname_orangeseeds", "ba:itemname_appleseeds", 16f, 24f, false, true),
            new("agrifarm:itemname_grapeseeds", "ba:itemname_appleseeds", 18f, 28f, false, true),
            new("agrifarm:itemname_lemonseeds", "ba:itemname_appleseeds", 15f, 22f, false, true),
            new("agrifarm:itemname_mangoseeds", "ba:itemname_bananaseeds", 24f, 36f, false, true),

            // Farm Supplies (Inputs available via Importers)
            new("agrifarm:itemname_nutrientsolution", "ba:itemname_water", 8f, 14f, false, true),
            new("agrifarm:itemname_fertilizer", "ba:itemname_lettuceseeds", 9f, 15f, false, true),
            new("agrifarm:itemname_poultryfeed", "ba:itemname_cornkernels", 5f, 9f, false, true),
            new("agrifarm:itemname_livestockfeed", "ba:itemname_cornkernels", 7f, 12f, false, true),
            new("agrifarm:itemname_pigfeed", "ba:itemname_cornkernels", 6f, 11f, false, true),
            new("agrifarm:itemname_pestcontrol", "ba:itemname_water", 18f, 28f, false, true),
            new("agrifarm:itemname_emptybottle", "ba:itemname_glass", 2f, 4f, false, true),
            new("agrifarm:itemname_eggcartonempty", "ba:itemname_paperbag", 1.5f, 3f, false, true),

            // Fresh Produce (Retail salable in Supermarket & Fruit/Veg Stores)
            new("agrifarm:itemname_spinach", "ba:itemname_lettuce", 5f, 12.5f, true, false),
            new("agrifarm:itemname_cucumber", "ba:itemname_tomato", 6f, 14f, true, false),
            new("agrifarm:itemname_strawberry", "ba:itemname_apple", 9.5f, 22f, true, false),
            new("agrifarm:itemname_basil", "ba:itemname_lettuce", 6f, 14.5f, true, false),
            new("agrifarm:itemname_mushroom", "ba:itemname_tomato", 8f, 19f, true, false),
            new("agrifarm:itemname_orange", "ba:itemname_apple", 6f, 14.5f, true, false),
            new("agrifarm:itemname_lemon", "ba:itemname_apple", 6.5f, 15.5f, true, false),
            new("agrifarm:itemname_mango", "ba:itemname_banana", 11f, 26f, true, false),

            // Animal Products & By-products
            new("agrifarm:itemname_eggs", "ba:itemname_freshfood", 5.5f, 13f, true, false),
            new("agrifarm:itemname_goatmilk", "ba:itemname_milk", 7f, 16f, true, false),
            new("agrifarm:itemname_pork", "ba:itemname_groundbeef", 9f, 21f, true, false),
            new("agrifarm:itemname_wool", "ba:itemname_freshfood", 10f, 22f, false, false),
            new("agrifarm:itemname_manure", "ba:itemname_lettuceseeds", 1.5f, 3f, false, false),
            new("agrifarm:itemname_compost", "ba:itemname_lettuceseeds", 3f, 6f, false, false),

            // Processed Finished Goods (Retail salable)
            new("agrifarm:itemname_bottledmilk", "ba:itemname_milk", 8.5f, 19f, true, false),
            new("agrifarm:itemname_yogurt", "ba:itemname_freshfood", 9f, 20f, true, false),
            new("agrifarm:itemname_fruitjuice", "ba:itemname_limejuice", 9.5f, 21f, true, false),
            new("agrifarm:itemname_packedfruit", "ba:itemname_apple", 9f, 20f, true, false),
            new("agrifarm:itemname_packedveg", "ba:itemname_lettuce", 8f, 18f, true, false),
            new("agrifarm:itemname_eggcarton", "ba:itemname_freshfood", 10f, 23f, true, false),
            new("agrifarm:itemname_packedmeat", "ba:itemname_groundbeef", 14f, 31f, true, false),
            new("agrifarm:itemname_yarn", "ba:itemname_expensivegift", 15f, 34f, true, false)
        };

        private readonly HashSet<string> _registeredIds = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<Item, string[]> _originalShelfShowcase = new();
        private readonly Dictionary<BusinessType, BusinessProduct[]> _originalBusinessProducts = new();
        private readonly List<(ImportExportSettings Settings, string ItemName)> _addedImporterEntries = new();

        public void RegisterAllModProducts()
        {
            if (ItemsGetter.AllItems == null)
                return;

            var fallbackRetail = ItemsGetter.GetByName("ba:itemname_freshfood", suppressError: true)
                                 ?? ItemsGetter.AllItems.FirstOrDefault(i => i != null && (i.type & ItemType.RetailProduct) != 0);
            if (fallbackRetail == null)
                return;

            int regCount = 0;
            foreach (var spec in AllModProducts)
            {
                try
                {
                    var template = ItemsGetter.GetByName(spec.TemplateItemId, suppressError: true) ?? fallbackRetail;
                    var item = ItemsGetter.GetByName(spec.ItemId, suppressError: true);

                    if (item == null)
                    {
                        item = UnityEngine.Object.Instantiate(template);
                        item.name = spec.ItemId;
                        item.itemName = spec.ItemId;
                        item.type = ItemType.RetailProduct;
                        item.wholesalePrice = Math.Max(1f, spec.WholesalePrice);
                        DefaultMarketPriceField?.SetValue(item, Math.Max(2f, spec.RetailPrice));
                        item.isADemandedProduct = spec.IsRetailSalable;
                        item.showBoxAsHandItem = true;
                        item.isSpecialRivalOnly = false;
                        item.isSeasonalForSale = false;

                        ItemsGetter.RegisterModItem(item);
                        GameEquipmentRegistrar.MapPrefabToTemplate(spec.ItemId, template.itemName);
                        _registeredIds.Add(spec.ItemId);
                        regCount++;
                    }

                    if (spec.IsRetailSalable)
                    {
                        AttachToRetailStores(spec.ItemId, template.itemName);
                        PatchShowcaseShelves(spec.ItemId, template.itemName);
                        if (SaveGameManager.Current != null)
                        {
                            try { ProductMarketHelper.UpdateMarketDemand(spec.ItemId, item, SaveGameManager.Current); }
                            catch { }
                        }
                    }

                    if (spec.IsImporterInput)
                    {
                        AddToImporters(spec.ItemId);
                    }
                }
                catch (Exception ex)
                {
                    ModLogger.Warn($"Failed to register farm product '{spec.ItemId}': {ex.Message}");
                }
            }

            if (regCount > 0)
                ModLogger.Info($"Registered {regCount} new agricultural product(s) into ItemsGetter & market catalogs.");
        }

        private void AttachToRetailStores(string productId, string templateItemName)
        {
            var targetStoreIds = new[]
            {
                "ba:businesstype_supermarket",
                "ba:businesstype_fruitandvegetablestore"
            };

            foreach (var storeId in targetStoreIds)
            {
                var bt = BusinessTypeHelper.GetData(storeId);
                if (bt == null || bt.businessProducts == null)
                    continue;

                if (bt.businessProducts.Any(bp => bp != null && string.Equals(bp.itemName, productId, StringComparison.OrdinalIgnoreCase)))
                    continue;

                if (!_originalBusinessProducts.ContainsKey(bt))
                    _originalBusinessProducts[bt] = bt.businessProducts.ToArray();

                bt.businessProducts = bt.businessProducts
                    .Concat(new[] { new BusinessProduct { itemName = productId, impact = 0.50f } })
                    .ToArray();
            }
        }

        private void PatchShowcaseShelves(string productId, string templateItemName)
        {
            foreach (var shelf in ItemsGetter.AllItems)
            {
                if (shelf == null || shelf.itemsThatCanShowcase == null)
                    continue;
                if ((shelf.type & ItemType.ShowcaseShelf) == 0)
                    continue;
                if (!shelf.itemsThatCanShowcase.Contains(templateItemName))
                    continue;
                if (shelf.itemsThatCanShowcase.Contains(productId))
                    continue;

                try { ShelfController.RegisterItemToShow(productId, shelf.itemName, templateItemName); }
                catch { }

                if (!_originalShelfShowcase.ContainsKey(shelf))
                    _originalShelfShowcase[shelf] = shelf.itemsThatCanShowcase.ToArray();

                shelf.itemsThatCanShowcase = shelf.itemsThatCanShowcase.Concat(new[] { productId }).ToArray();
            }
        }

        private void AddToImporters(string itemId)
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
                        if (!settings.itemsAvailable.Contains(itemId))
                        {
                            settings.itemsAvailable.Add(itemId);
                            _addedImporterEntries.Add((settings, itemId));
                        }
                    }
                }
            }
            catch { }
        }

        public void UnregisterAll()
        {
            foreach (var kv in _originalShelfShowcase)
            {
                if (kv.Key != null)
                    kv.Key.itemsThatCanShowcase = kv.Value;
            }
            _originalShelfShowcase.Clear();

            foreach (var kv in _originalBusinessProducts)
            {
                if (kv.Key != null)
                    kv.Key.businessProducts = kv.Value;
            }
            _originalBusinessProducts.Clear();

            foreach (var (settings, itemName) in _addedImporterEntries)
            {
                try { settings.itemsAvailable?.Remove(itemName); } catch { }
            }
            _addedImporterEntries.Clear();

            foreach (var id in _registeredIds)
            {
                try { ShelfController.UnregisterItemToShow(id); } catch { }
                try { ItemsGetter.UnregisterModItem(id); } catch { }
            }
            _registeredIds.Clear();
        }
    }
}
