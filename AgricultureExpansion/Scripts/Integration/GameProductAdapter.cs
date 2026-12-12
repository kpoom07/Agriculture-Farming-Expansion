#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AgricultureExpansion.Utilities;
using BigAmbitions.Items;
using BigAmbitions.Tags;
using Buildings;
using Helpers;
using UnityEngine;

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
            public string IconTemplateItemId { get; }
            public string[] ShowcaseTemplateItemIds { get; }
            public float WholesalePrice { get; }
            public float RetailPrice { get; }
            public bool IsRetailSalable { get; }
            public bool IsImporterInput { get; }
            public Color? TintColor { get; }

            public ModProductSpec(
                string id,
                string template,
                float wholesale,
                float retail,
                bool retailSalable,
                bool importerInput,
                Color? tintColor = null,
                string? iconTemplate = null,
                params string[] showcaseTemplates)
            {
                ItemId = id;
                TemplateItemId = template;
                IconTemplateItemId = string.IsNullOrWhiteSpace(iconTemplate) ? template : iconTemplate!;
                ShowcaseTemplateItemIds = showcaseTemplates != null && showcaseTemplates.Length > 0
                    ? showcaseTemplates
                    : new[] { template };
                WholesalePrice = wholesale;
                RetailPrice = retail;
                IsRetailSalable = retailSalable;
                IsImporterInput = importerInput;
                TintColor = tintColor;
            }
        }

        private static readonly FieldInfo? DefaultMarketPriceField =
            typeof(Item).GetField("defaultMarketPrice", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? BtCachedPrimaryProductsField =
            typeof(BusinessType).GetField("_cachedPrimaryProducts", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? BtCachedAllProductsField =
            typeof(BusinessType).GetField("_cachedAllProducts", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? BtCachedPrimaryRetailProductsField =
            typeof(BusinessType).GetField("_cachedPrimaryRetailProducts", BindingFlags.NonPublic | BindingFlags.Instance);

        private static void InvalidateBusinessTypeProductCaches(BusinessType? bt)
        {
            if (bt == null)
                return;
            try { BtCachedPrimaryProductsField?.SetValue(bt, null); } catch { }
            try { BtCachedAllProductsField?.SetValue(bt, null); } catch { }
            try { BtCachedPrimaryRetailProductsField?.SetValue(bt, null); } catch { }
        }

        private static readonly ModProductSpec[] AllModProducts =
        {
            // Seeds & Saplings (Inputs available via Importers)
            new("agrifarm:itemname_spinachseeds", "ba:itemname_lettuceseeds", 6f, 10f, false, true, new Color(0.55f, 0.90f, 0.55f)),
            new("agrifarm:itemname_cucumberseeds", "ba:itemname_tomatoseeds", 7f, 12f, false, true, new Color(0.58f, 0.95f, 0.62f)),
            new("agrifarm:itemname_strawberryseeds", "ba:itemname_tomatoseeds", 12f, 18f, false, true, new Color(1.00f, 0.52f, 0.60f)),
            new("agrifarm:itemname_pepperseeds", "ba:itemname_tomatoseeds", 8f, 13f, false, true, new Color(1.00f, 0.78f, 0.42f)),
            new("agrifarm:itemname_basilseeds", "ba:itemname_lettuceseeds", 6f, 10f, false, true, new Color(0.65f, 0.98f, 0.50f)),
            new("agrifarm:itemname_mushroomspores", "ba:itemname_lettuceseeds", 9f, 15f, false, true, new Color(0.92f, 0.84f, 0.72f)),
            new("agrifarm:itemname_orangeseeds", "ba:itemname_appleseeds", 16f, 24f, false, true, new Color(1.00f, 0.72f, 0.35f)),
            new("agrifarm:itemname_grapeseeds", "ba:itemname_appleseeds", 18f, 28f, false, true, new Color(0.76f, 0.55f, 0.96f)),
            new("agrifarm:itemname_lemonseeds", "ba:itemname_appleseeds", 15f, 22f, false, true, new Color(1.00f, 0.96f, 0.45f)),
            new("agrifarm:itemname_mangoseeds", "ba:itemname_bananaseeds", 24f, 36f, false, true, new Color(1.00f, 0.76f, 0.38f)),

            // Farm Supplies (Inputs available via Importers)
            new("agrifarm:itemname_nutrientsolution", "ba:itemname_water", 8f, 14f, false, true, new Color(0.45f, 0.92f, 0.78f)),
            new("agrifarm:itemname_fertilizer", "ba:itemname_lettuceseeds", 9f, 15f, false, true, new Color(0.76f, 0.62f, 0.46f), "ba:itemname_carrotseeds"),
            new("agrifarm:itemname_poultryfeed", "ba:itemname_cornkernels", 5f, 9f, false, true, new Color(1.00f, 0.92f, 0.58f)),
            new("agrifarm:itemname_livestockfeed", "ba:itemname_cornkernels", 7f, 12f, false, true, new Color(0.86f, 0.80f, 0.50f)),
            new("agrifarm:itemname_pigfeed", "ba:itemname_cornkernels", 6f, 11f, false, true, new Color(0.95f, 0.76f, 0.66f)),
            new("agrifarm:itemname_pestcontrol", "ba:itemname_water", 18f, 28f, false, true, new Color(0.68f, 0.88f, 1.00f)),
            new("agrifarm:itemname_emptybottle", "ba:itemname_glass", 2f, 4f, false, true),
            new("agrifarm:itemname_eggcartonempty", "ba:itemname_glass", 1.5f, 3f, false, true, new Color(0.92f, 0.84f, 0.68f), "ba:itemname_paperbag"),

            // Fresh Produce (Retail salable in Supermarket & Fruit/Veg Stores)
            new("agrifarm:itemname_spinach", "ba:itemname_lettuce", 5f, 12.5f, true, false, new Color(0.42f, 0.80f, 0.44f)),
            new("agrifarm:itemname_cucumber", "ba:itemname_tomato", 6f, 14f, true, false, new Color(0.46f, 0.88f, 0.48f), "ba:itemname_pepper", "ba:itemname_pepper", "ba:itemname_lettuce", "ba:itemname_tomato"),
            new("agrifarm:itemname_strawberry", "ba:itemname_apple", 9.5f, 22f, true, false, new Color(1.00f, 0.36f, 0.44f)),
            new("agrifarm:itemname_basil", "ba:itemname_lettuce", 6f, 14.5f, true, false, new Color(0.56f, 0.95f, 0.42f)),
            new("agrifarm:itemname_mushroom", "ba:itemname_tomato", 8f, 19f, true, false, new Color(0.90f, 0.82f, 0.68f)),
            new("agrifarm:itemname_orange", "ba:itemname_apple", 6f, 14.5f, true, false, new Color(1.00f, 0.64f, 0.18f)),
            new("agrifarm:itemname_lemon", "ba:itemname_apple", 6.5f, 15.5f, true, false, new Color(1.00f, 0.96f, 0.30f)),
            new("agrifarm:itemname_mango", "ba:itemname_banana", 11f, 26f, true, false, new Color(1.00f, 0.72f, 0.28f)),

            // Animal Products & By-products
            new("agrifarm:itemname_eggs", "ba:itemname_freshfood", 5.5f, 13f, true, false, new Color(1.00f, 0.94f, 0.78f)),
            new("agrifarm:itemname_goatmilk", "ba:itemname_milk", 7f, 16f, true, false, new Color(0.92f, 0.97f, 1.00f), "ba:itemname_milk", "ba:itemname_milk", "ba:itemname_water", "ba:itemname_sodacan", "ba:itemname_energydrink", "ba:itemname_freshfood"),
            new("agrifarm:itemname_pork", "ba:itemname_groundbeef", 9f, 21f, true, false, new Color(1.00f, 0.76f, 0.78f), "ba:itemname_groundbeef", "ba:itemname_freshfood", "ba:itemname_frozenfood"),
            new("agrifarm:itemname_wool", "ba:itemname_freshfood", 10f, 22f, false, false, new Color(0.98f, 0.96f, 0.90f), "ba:itemname_fabriccheap"),
            new("agrifarm:itemname_manure", "ba:itemname_lettuceseeds", 1.5f, 3f, false, false, new Color(0.62f, 0.48f, 0.34f), "ba:itemname_carrotseeds"),
            new("agrifarm:itemname_compost", "ba:itemname_lettuceseeds", 3f, 6f, false, false, new Color(0.56f, 0.46f, 0.32f), "ba:itemname_carrotseeds"),

            // Intermediate Production-Line Goods (passed inline between connected machines or buffered on native shelves)
            new("agrifarm:itemname_washedproduce", "ba:itemname_lettuce", 6f, 12f, false, false, new Color(0.68f, 0.98f, 0.72f)),
            new("agrifarm:itemname_pasteurizedmilk", "ba:itemname_milk", 7.5f, 15f, false, false, new Color(0.95f, 0.98f, 1.00f)),
            new("agrifarm:itemname_pressedjuice", "ba:itemname_limejuice", 8f, 16f, false, false, new Color(1.00f, 0.78f, 0.32f)),
            new("agrifarm:itemname_gradedeggs", "ba:itemname_freshfood", 6.5f, 14f, false, false, new Color(1.00f, 0.92f, 0.72f)),

            // Processed Finished Goods (Retail salable)
            new("agrifarm:itemname_bottledmilk", "ba:itemname_milk", 8.5f, 19f, true, false, new Color(0.96f, 0.98f, 1.00f), "ba:itemname_milk", "ba:itemname_milk", "ba:itemname_water", "ba:itemname_sodacan", "ba:itemname_energydrink", "ba:itemname_freshfood"),
            new("agrifarm:itemname_yogurt", "ba:itemname_freshfood", 9f, 20f, true, false, new Color(0.88f, 0.95f, 1.00f), "ba:itemname_milk", "ba:itemname_freshfood", "ba:itemname_milk", "ba:itemname_water", "ba:itemname_sodacan", "ba:itemname_energydrink"),
            new("agrifarm:itemname_fruitjuice", "ba:itemname_limejuice", 9.5f, 21f, true, false, new Color(1.00f, 0.74f, 0.28f), "ba:itemname_limejuice", "ba:itemname_limejuice", "ba:itemname_water", "ba:itemname_sodacan", "ba:itemname_energydrink", "ba:itemname_freshfood"),
            new("agrifarm:itemname_packedfruit", "ba:itemname_apple", 9f, 20f, true, false, new Color(1.00f, 0.78f, 0.48f), "ba:itemname_fruitbowl", "ba:itemname_apple", "ba:itemname_freshfood"),
            new("agrifarm:itemname_packedveg", "ba:itemname_lettuce", 8f, 18f, true, false, new Color(0.62f, 0.92f, 0.56f), "ba:itemname_lettuce", "ba:itemname_lettuce", "ba:itemname_freshfood"),
            new("agrifarm:itemname_eggcarton", "ba:itemname_freshfood", 10f, 23f, true, false, new Color(0.98f, 0.90f, 0.68f)),
            new("agrifarm:itemname_packedmeat", "ba:itemname_groundbeef", 14f, 31f, true, false, new Color(0.96f, 0.68f, 0.68f), "ba:itemname_groundbeef", "ba:itemname_freshfood", "ba:itemname_frozenfood"),
            new("agrifarm:itemname_yarn", "ba:itemname_expensivegift", 15f, 34f, true, false, new Color(0.96f, 0.86f, 0.72f), "ba:itemname_fabricexpensive", "ba:itemname_expensivegift")
        };

        private static readonly (string ItemId, string[] ShowcaseTemplates)[] VanillaRetailShowcasePatches =
        {
            // Meat Cow produces vanilla ground beef; allow selling it in supermarket coolers & freezers too
            ("ba:itemname_groundbeef", new[] { "ba:itemname_freshfood", "ba:itemname_frozenfood" }),
            // Dairy Cow produces vanilla milk & orchards/juicers relate to lime juice; allow selling in Drinks Fridges too
            ("ba:itemname_milk", new[] { "ba:itemname_milk", "ba:itemname_water", "ba:itemname_sodacan", "ba:itemname_energydrink", "ba:itemname_freshfood" }),
            ("ba:itemname_limejuice", new[] { "ba:itemname_limejuice", "ba:itemname_water", "ba:itemname_sodacan", "ba:itemname_energydrink", "ba:itemname_freshfood" })
        };

        private readonly HashSet<string> _registeredIds = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _patchedVanillaShowcaseIds = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<Item, (bool IsDemanded, bool CanPutInBasket)> _originalVanillaRetailFlags = new();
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
                        item.type = spec.IsRetailSalable
                            ? (ItemType.RetailProduct | (template.type & ItemType.ForSale))
                            : ItemType.RetailProduct;
                        item.wholesalePrice = Math.Max(1f, spec.WholesalePrice);
                        DefaultMarketPriceField?.SetValue(item, Math.Max(2f, spec.RetailPrice));
                        item.isADemandedProduct = spec.IsRetailSalable;
                        item.showBoxAsHandItem = true;
                        item.isSpecialRivalOnly = false;
                        item.isSeasonalForSale = false;
                        item.isSeasonalItemFromAIBusiness = false;
                        item.isFurniture = false;
                        item.isProducer = false;
                        item.isAccessory = false;
                        item.isReadable = false;
                        item.isSpecialGift = false;
                        item.cargoCapacity = 0;
                        item.itemsWhitelist = Array.Empty<string>();
                        item.canPutInShoppingBasket = spec.IsRetailSalable;
                        if (!spec.IsRetailSalable)
                            item.isConsumable = false;

                        // Never inherit special container/bag/functional tags (e.g. isbag) from cloned templates,
                        // otherwise ItemsGetter.GetRandomBag() can pick mod items at supermarket checkouts!
                        SanitizeClonedTags(item, spec.IsRetailSalable);

                        ItemsGetter.RegisterModItem(item);
                        _registeredIds.Add(spec.ItemId);
                        regCount++;
                    }

                    // Always ensure PrefabCache, ItemControllerCache, and UI ItemIconsCache are mapped on City load
                    // (PrefabHelper.OnGameUnloaded & ItemHelper.ResetStaticData clear caches between scene loads).
                    GameEquipmentRegistrar.MapPrefabToTemplate(spec.ItemId, template.itemName);
                    GameItemVisualHelper.RegisterItemIcon(spec.ItemId, spec.IconTemplateItemId, spec.TintColor, template.itemName);

                    if (spec.IsRetailSalable)
                    {
                        AttachToRetailStores(spec.ItemId, template.itemName);
                        GameItemVisualHelper.RegisterShowcaseVisualSpec(spec.ItemId, spec.ShowcaseTemplateItemIds, spec.TintColor);
                        int patched = PatchShowcaseShelves(spec.ItemId, spec.ShowcaseTemplateItemIds);
                        if (patched == 0)
                        {
                            GameItemVisualHelper.RegisterShowcaseVisualSpec(spec.ItemId, new[] { "ba:itemname_freshfood" }, spec.TintColor);
                            PatchShowcaseShelves(spec.ItemId, "ba:itemname_freshfood");
                        }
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

            foreach (var (vanillaItemId, showcaseTemplates) in VanillaRetailShowcasePatches)
            {
                try
                {
                    var vanillaItem = ItemsGetter.GetByName(vanillaItemId, suppressError: true);
                    if (vanillaItem == null)
                        continue;

                    if (!_originalVanillaRetailFlags.ContainsKey(vanillaItem))
                        _originalVanillaRetailFlags[vanillaItem] = (vanillaItem.isADemandedProduct, vanillaItem.canPutInShoppingBasket);

                    vanillaItem.isADemandedProduct = true;
                    vanillaItem.canPutInShoppingBasket = true;

                    AttachToRetailStores(vanillaItemId, vanillaItemId);
                    GameItemVisualHelper.RegisterShowcaseVisualSpec(vanillaItemId, showcaseTemplates, null);
                    if (PatchShowcaseShelves(vanillaItemId, showcaseTemplates) > 0)
                        _patchedVanillaShowcaseIds.Add(vanillaItemId);

                    if (SaveGameManager.Current != null)
                    {
                        try { ProductMarketHelper.UpdateMarketDemand(vanillaItemId, vanillaItem, SaveGameManager.Current); }
                        catch { }
                    }
                }
                catch (Exception ex)
                {
                    ModLogger.Warn($"Failed to patch vanilla showcase item '{vanillaItemId}': {ex.Message}");
                }
            }

            GameItemVisualHelper.ClearSceneShelfCache();
            GameItemVisualHelper.PatchAllSceneShelves();

            if (regCount > 0)
                ModLogger.Info($"Registered {regCount} new agricultural product(s) into ItemsGetter & market catalogs.");

            if (_originalBusinessProducts.Count > 0)
            {
                var names = _originalBusinessProducts.Keys
                    .Where(bt => bt != null && !string.IsNullOrWhiteSpace(bt.businessTypeName))
                    .Select(bt => bt.businessTypeName)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                ModLogger.Info($"Attached farm retail products to {names.Count} retail BusinessType(s): {string.Join(", ", names)}");
            }
        }

        private static void SanitizeClonedTags(Item item, bool isRetailSalable)
        {
            if (item.tagIndexes == null)
                return;

            if (!isRetailSalable)
            {
                item.tagIndexes.Clear();
                return;
            }

            try
            {
                item.tagIndexes.Remove(TagRef.Itemtag.isbag);
                item.tagIndexes.Remove(TagRef.Itemtag.isbox);
                item.tagIndexes.Remove(TagRef.Itemtag.isshoppingcontainer);
                item.tagIndexes.Remove(TagRef.Itemtag.isshoppingcontainerprovider);
                item.tagIndexes.Remove(TagRef.Itemtag.isstockcontainer);
                item.tagIndexes.Remove(TagRef.Itemtag.issealedcontainer);
                item.tagIndexes.Remove(TagRef.Itemtag.discardcontainerwhenempty);
                item.tagIndexes.Remove(TagRef.Itemtag.isfuelcontainer);
                item.tagIndexes.Remove(TagRef.Itemtag.isticket);
                item.tagIndexes.Remove(TagRef.Itemtag.isumbrella);
                item.tagIndexes.Remove(TagRef.Itemtag.ismop);
                item.tagIndexes.Remove(TagRef.Itemtag.cannotsell);
                item.tagIndexes.Remove(TagRef.Itemtag.cannottakeoutside);
                item.tagIndexes.Remove(TagRef.Itemtag.cannotmoveinresidential);
                item.tagIndexes.Remove(TagRef.Itemtag.seasonal);
            }
            catch
            {
                // Ignore if TagDatabase isn't initialized in test/non-Unity contexts
            }
        }

        private static readonly HashSet<string> GroceryMarkerProductIds = new(StringComparer.OrdinalIgnoreCase)
        {
            "ba:itemname_lettuce",
            "ba:itemname_apple",
            "ba:itemname_tomato",
            "ba:itemname_banana",
            "ba:itemname_carrot",
            "ba:itemname_pear"
        };

        private static bool IsGroceryOrProduceStore(BusinessType? bt)
        {
            if (bt == null || bt.businessProducts == null || !bt.spawnCustomers)
                return false;

            string name = bt.businessTypeName ?? string.Empty;
            if (name.StartsWith("agrifarm:", StringComparison.OrdinalIgnoreCase))
                return false;

            if (name.IndexOf("supermarket", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("grocery", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("fruitandveg", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("minimarket", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            return bt.businessProducts.Any(bp =>
                bp != null &&
                bp.impact >= 1.0f &&
                !string.IsNullOrWhiteSpace(bp.itemName) &&
                GroceryMarkerProductIds.Contains(bp.itemName));
        }

        private void AttachToRetailStores(string productId, string templateItemName)
        {
            var candidateNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "ba:businesstype_supermarket",
                "ba:businesstype_fruitandvegetablestore",
                "ba:businesstype_grocerystore"
            };

            try
            {
                if (BusinessTypeHelper.BusinessTypeNames != null)
                {
                    foreach (var btName in BusinessTypeHelper.BusinessTypeNames)
                    {
                        if (!string.IsNullOrWhiteSpace(btName))
                            candidateNames.Add(btName);
                    }
                }
            }
            catch { }

            foreach (var storeId in candidateNames)
            {
                var bt = BusinessTypeHelper.GetData(storeId);
                if (!IsGroceryOrProduceStore(bt))
                    continue;

                var existing = bt!.businessProducts.FirstOrDefault(bp =>
                    bp != null && string.Equals(bp.itemName, productId, StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                {
                    // BusinessType.GetPrimaryProducts() requires impact >= 1.0f!
                    if (existing.impact < 1.0f)
                        existing.impact = 1.0f;
                    InvalidateBusinessTypeProductCaches(bt);
                    continue;
                }

                if (!_originalBusinessProducts.ContainsKey(bt))
                    _originalBusinessProducts[bt] = bt.businessProducts.ToArray();

                // BusinessType.GetPrimaryProducts() checks bp.impact >= 1.0f (blt.s 1.0f skips < 1.0f),
                // so primary retail products must use impact = 1.0f to appear in Warehouse -> Store
                // Logistics delivery lists and store Primary Products.
                bt.businessProducts = bt.businessProducts
                    .Concat(new[] { new BusinessProduct { itemName = productId, impact = 1.0f } })
                    .ToArray();

                InvalidateBusinessTypeProductCaches(bt);
            }
        }

        private int PatchShowcaseShelves(string productId, params string[] showcaseTemplateItemNames)
        {
            if (showcaseTemplateItemNames == null || showcaseTemplateItemNames.Length == 0)
                return 0;

            int patchedCount = 0;
            foreach (var templateItemName in showcaseTemplateItemNames)
            {
                if (string.IsNullOrWhiteSpace(templateItemName))
                    continue;

                foreach (var shelf in ItemsGetter.AllItems)
                {
                    if (shelf == null || shelf.itemsThatCanShowcase == null)
                        continue;
                    if ((shelf.type & ItemType.ShowcaseShelf) == 0)
                        continue;
                    if (!shelf.itemsThatCanShowcase.Contains(templateItemName))
                        continue;
                    if (shelf.itemsThatCanShowcase.Contains(productId))
                    {
                        patchedCount++;
                        continue;
                    }

                    // Note: Do NOT call ShelfController.RegisterItemToShow here when we have no Unity AssetBundle
                    // .prefab for the mod product — ShelfController.SpawnModShowcaseItems() clears all cloned children
                    // and destroys the container if AssetService.FindAssetInAnyBundleByFileName returns null.
                    // Instead, GameItemVisualHelper clones template visuals directly on live ShelfController instances.

                    if (!_originalShelfShowcase.ContainsKey(shelf))
                        _originalShelfShowcase[shelf] = shelf.itemsThatCanShowcase.ToArray();

                    shelf.itemsThatCanShowcase = shelf.itemsThatCanShowcase.Concat(new[] { productId }).ToArray();
                    patchedCount++;
                }
            }

            return patchedCount;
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
                {
                    kv.Key.businessProducts = kv.Value;
                    InvalidateBusinessTypeProductCaches(kv.Key);
                }
            }
            _originalBusinessProducts.Clear();

            foreach (var (settings, itemName) in _addedImporterEntries)
            {
                try { settings.itemsAvailable?.Remove(itemName); } catch { }
            }
            _addedImporterEntries.Clear();

            foreach (var kv in _originalVanillaRetailFlags)
            {
                if (kv.Key != null)
                {
                    kv.Key.isADemandedProduct = kv.Value.IsDemanded;
                    kv.Key.canPutInShoppingBasket = kv.Value.CanPutInBasket;
                }
            }
            _originalVanillaRetailFlags.Clear();

            foreach (var id in _patchedVanillaShowcaseIds)
            {
                try { ShelfController.UnregisterItemToShow(id); } catch { }
            }
            _patchedVanillaShowcaseIds.Clear();

            foreach (var id in _registeredIds)
            {
                try { ShelfController.UnregisterItemToShow(id); } catch { }
                try { ItemsGetter.UnregisterModItem(id); } catch { }
            }
            _registeredIds.Clear();
            GameItemVisualHelper.UnregisterAll();
        }
    }
}
