#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using AgricultureExpansion.Integration;
using AgricultureExpansion.Utilities;
using BigAmbitions.Items;
using Helpers;
using UI.Smartphone.Apps.BizMan;
using UnityEngine;

namespace AgricultureExpansion.UI
{
    /// <summary>
    /// Populates BizMan's "Inventory &amp; Pricing" table (BizManInventoryPricing) when viewing a
    /// Farm &amp; Livestock building so players can see all items physically stored in the farm
    /// (pallet shelves, storage shelves, cold storage, and boxes) without modifying
    /// BuildingRegistration.cachedAvailableProducts or interfering with retail stores.
    /// </summary>
    public sealed class BizManFarmInventoryBridge : MonoBehaviour
    {
        private static readonly FieldInfo? BizManBusinessField =
            typeof(BizManInventoryPricing).GetField("_bizManBusiness", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);

        private static readonly FieldInfo? ScrollerControllerField =
            typeof(BizManInventoryPricing).GetField("inventoryProductsScrollerController", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);

        private BizManInventoryPricing? _panel;
        private float _nextLookupTime;
        private float _nextRefreshTime;
        private string? _lastAddressKey;
        private string? _lastSignature;
        private int _lastItemCount;
        private readonly Dictionary<string, int> _rawCountsBuffer = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<(string ItemId, Item Item, string DisplayName, int StockCount)> _resultsBuffer = new(32);

        public static BizManFarmInventoryBridge Create()
        {
            var go = new GameObject("AgriFarm_BizManInventoryBridge");
            return go.AddComponent<BizManFarmInventoryBridge>();
        }

        private void LateUpdate()
        {
            try
            {
                if (_panel == null)
                {
                    if (Time.unscaledTime < _nextLookupTime)
                        return;

                    // Back off to 4.0s when panel hasn't been instantiated yet to avoid frequent
                    // full-scene FindObjectOfType(includeInactive: true) scans.
                    _nextLookupTime = Time.unscaledTime + 4.0f;
                    _panel = FindObjectOfType<BizManInventoryPricing>(includeInactive: true);
                    if (_panel == null)
                        return;
                }

                if (!_panel.isActiveAndEnabled)
                {
                    ResetTracking();
                    return;
                }

                var bizManBusiness = BizManBusinessField?.GetValue(_panel) as BizManBusiness;
                var scrollerController = ScrollerControllerField?.GetValue(_panel) as InventoryProductsScrollerController;
                if (bizManBusiness == null || scrollerController == null || scrollerController.data == null || scrollerController.scroller == null)
                    return;

                var reg = bizManBusiness.buildingRegistration;
                if (reg == null || !GameBusinessTypeRegistrar.TryMapBusinessTypeToKind(reg.businessTypeName, out _))
                {
                    ResetTracking();
                    return;
                }

                string addressKey = reg.Address.ToString();
                bool addressChanged = !string.Equals(addressKey, _lastAddressKey, StringComparison.OrdinalIgnoreCase);
                bool tableWasCleared = scrollerController.data.Count == 0 && _lastItemCount > 0;
                bool periodicRefresh = Time.unscaledTime >= _nextRefreshTime;

                if (!addressChanged && !tableWasCleared && !periodicRefresh)
                    return;

                _nextRefreshTime = Time.unscaledTime + 1.0f;

                var stockEntries = CollectFarmStockEntries(reg);
                string signature = BuildSignature(addressKey, stockEntries);

                if (!addressChanged && !tableWasCleared && string.Equals(signature, _lastSignature, StringComparison.Ordinal))
                    return;

                ApplyToScroller(reg, scrollerController, stockEntries);
                _lastAddressKey = addressKey;
                _lastSignature = signature;
                _lastItemCount = scrollerController.data.Count;
            }
            catch (Exception ex)
            {
                ModLogger.DebugLog($"BizManFarmInventoryBridge.LateUpdate warning: {ex.Message}");
            }
        }

        private void ResetTracking()
        {
            _lastAddressKey = null;
            _lastSignature = null;
            _lastItemCount = 0;
        }

        private List<(string ItemId, Item Item, string DisplayName, int StockCount)> CollectFarmStockEntries(BuildingRegistration reg)
        {
            _rawCountsBuffer.Clear();
            var rawCounts = _rawCountsBuffer;

            if (reg.itemInstances != null)
            {
                foreach (var inst in reg.itemInstances.Values)
                {
                    if (inst == null)
                        continue;

                    if (inst.cargoInstances != null)
                    {
                        foreach (var ci in inst.cargoInstances)
                        {
                            if (ci == null)
                                continue;

                            if (ci.nestedCargoInstances != null && ci.nestedCargoInstances.Count > 0)
                            {
                                foreach (var nested in ci.nestedCargoInstances)
                                {
                                    if (nested == null || string.IsNullOrWhiteSpace(nested.itemName) || nested.amount <= 0)
                                        continue;

                                    AddCount(rawCounts, nested.itemName, nested.amount);
                                }
                            }
                            else if (!string.IsNullOrWhiteSpace(ci.itemName) && ci.amount > 0)
                            {
                                if (string.Equals(ci.itemName, "ba:itemname_pallet", StringComparison.OrdinalIgnoreCase))
                                    continue;

                                AddCount(rawCounts, ci.itemName, ci.amount);
                            }
                        }
                    }

#pragma warning disable CS0618
                    if (!string.IsNullOrWhiteSpace(inst.packedItemName) && inst.instanceQuantity > 0)
                    {
                        AddCount(rawCounts, inst.packedItemName, inst.instanceQuantity);
                    }
#pragma warning restore CS0618
                }
            }

            _resultsBuffer.Clear();
            var results = _resultsBuffer;
            foreach (var kv in rawCounts)
            {
                string itemId = kv.Key;
                int scannedCount = kv.Value;

                var item = ItemsGetter.GetByName(itemId, suppressError: true);
                if (item == null || item.isFurniture)
                    continue;

                int nativeCount = 0;
                try
                {
                    nativeCount = BuildingHelper.CountTotalResourcesInStock(
                        reg,
                        itemId,
                        includeProducers: false,
                        includePallets: true,
                        includeBoxItemInstances: true);
                }
                catch { }

                int finalCount = Math.Max(scannedCount, nativeCount);
                if (finalCount <= 0)
                    continue;

                string displayName = ModLoc.Get(itemId);
                if (string.IsNullOrWhiteSpace(displayName))
                    displayName = itemId;

                results.Add((itemId, item, displayName, finalCount));
            }

            results.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.CurrentCultureIgnoreCase));
            return results;
        }

        private static void AddCount(Dictionary<string, int> counts, string itemId, int amount)
        {
            if (counts.TryGetValue(itemId, out int existing))
                counts[itemId] = existing + amount;
            else
                counts[itemId] = amount;
        }

        private static string BuildSignature(
            string addressKey,
            List<(string ItemId, Item Item, string DisplayName, int StockCount)> entries)
        {
            var sb = new StringBuilder(64 + entries.Count * 24);
            sb.Append(addressKey).Append('|').Append(entries.Count);
            foreach (var e in entries)
            {
                sb.Append('|').Append(e.ItemId).Append('=').Append(e.StockCount);
            }
            return sb.ToString();
        }

        private static void ApplyToScroller(
            BuildingRegistration reg,
            InventoryProductsScrollerController scrollerController,
            List<(string ItemId, Item Item, string DisplayName, int StockCount)> entries)
        {
            scrollerController.data.Clear();

            string neighborhood = reg.Neighborhood ?? string.Empty;

            foreach (var entry in entries)
            {
                float marketPrice = 0f;
                try
                {
                    marketPrice = ItemHelper.GetLowestMarketPrice(entry.ItemId, neighborhood, false);
                }
                catch { }

                if (marketPrice <= 0f)
                    marketPrice = entry.Item.DefaultMarketPrice > 0f ? entry.Item.DefaultMarketPrice : entry.Item.wholesalePrice;

                var retailPrice = new RetailPrice
                {
                    itemName = entry.ItemId,
                    price = marketPrice
                };
                var storedRetailPrice = new RetailPrice
                {
                    itemName = entry.ItemId,
                    price = marketPrice
                };

                var model = new InventoryProductCellView.InventoryProductModel(
                    entry.DisplayName,
                    retailPrice,
                    storedRetailPrice,
                    entry.Item,
                    0,
                    marketPrice,
                    entry.StockCount,
                    neighborhood,
                    new List<ItemSoldPerPriceEntry>());

                scrollerController.data.Add(model);
            }

            scrollerController.scroller.ReloadData(0f);
        }
    }
}
