#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AgricultureExpansion.Utilities;
using BigAmbitions.Items;
using BigAmbitions.SaveSystem;
using Helpers;
using UnityEngine;

namespace AgricultureExpansion.Integration
{
    /// <summary>
    /// Handles two visual bridges between Agriculture Expansion mod items and native Big Ambitions systems:
    /// 1. UI Item Icons: populates ItemHelper.ItemIconsCache and AddressableResolver.CachedAddressLookups
    ///    so Importer, Delivery, Logistics, BizMan, and Interior Designer UIs show real product/equipment icons
    ///    instead of falling back to ba:itemname_closedcardboardbox.
    /// 2. Showcase Shelf / Bin / Fridge 3D Visuals: clones template visual containers inside
    ///    ShelfController.itemsVisualsContainer on live scene shelves (with optional per-product color tinting)
    ///    instead of calling ShelfController.RegisterItemToShow (which destroys containers when no Unity
    ///    AssetBundle .prefab exists).
    /// </summary>
    public static class GameItemVisualHelper
    {
        private sealed class ShowcaseVisualSpec
        {
            public string ProductId { get; }
            public string ProductKey { get; }
            public string[] TemplateKeys { get; }
            public Color? TintColor { get; }

            public ShowcaseVisualSpec(string productId, string[] templateIds, Color? tintColor)
            {
                ProductId = productId;
                ProductKey = ExtractIdWithoutType(productId);
                TemplateKeys = templateIds
                    .Where(t => !string.IsNullOrWhiteSpace(t))
                    .Select(ExtractIdWithoutType)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                TintColor = tintColor;
            }
        }

        private static readonly FieldInfo? ItemIconsCacheField =
            typeof(ItemHelper).GetField("ItemIconsCache", BindingFlags.NonPublic | BindingFlags.Static);

        private static readonly FieldInfo? CachedAddressLookupsField =
            typeof(AddressableResolver).GetField("CachedAddressLookups", BindingFlags.NonPublic | BindingFlags.Static);

        private static readonly FieldInfo? ShelfItemsVisualsContainerField =
            typeof(ShelfController).GetField("itemsVisualsContainer", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? ShelfSelectedContainerField =
            typeof(ShelfController).GetField("_selectedItemVisualsContainer", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo? ShelfSelectedItemNameField =
            typeof(ShelfController).GetField("_selectedItemVisualsItemNameId", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly HashSet<string> _registeredIconItemIds = new(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> _registeredAddressKeys = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Sprite> _createdSprites = new(StringComparer.OrdinalIgnoreCase);
        private static readonly List<Texture2D> _createdTextures = new();
        private static readonly Dictionary<string, ShowcaseVisualSpec> _showcaseSpecs = new(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<int> _patchedShelfInstanceIds = new();
        private static readonly Dictionary<(int MatId, int ColorKey), Material> _tintedMaterialCache = new();
        private static readonly List<ShelfController> _cachedBuildingShelves = new();
        private static readonly Dictionary<int, string?> _lastRefreshedStockByShelfId = new();
        private static int _lastScannedBuildingItemCount = -1;
        private static bool _buildingShelvesScanned;

        private static string? _modRootPath;

        public static void SetModRootPath(string? modRootPath)
        {
            if (!string.IsNullOrWhiteSpace(modRootPath))
                _modRootPath = modRootPath;
        }

        public static string ExtractIdWithoutType(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
                return string.Empty;

            int idx = itemId.IndexOf('_');
            return idx >= 0 && idx + 1 < itemId.Length
                ? itemId.Substring(idx + 1)
                : itemId;
        }

        /// <summary>
        /// Registers a UI icon for a mod item into ItemHelper.ItemIconsCache and AddressableResolver.CachedAddressLookups.
        /// If a custom PNG exists at &lt;ModRootPath&gt;/Icons/&lt;idWithoutType&gt;.png it is used;
        /// otherwise the vanilla template icon is reused (with optional subtle color tint).
        /// </summary>
        public static bool RegisterItemIcon(
            string itemId,
            string templateItemId,
            Color? tintColor = null,
            string? fallbackTemplateItemId = "ba:itemname_freshfood")
        {
            if (string.IsNullOrWhiteSpace(itemId))
                return false;

            try
            {
                Sprite? sprite = null;
                if (_createdSprites.TryGetValue(itemId, out var cached) && cached != null)
                {
                    sprite = cached;
                }
                else
                {
                    sprite = TryLoadCustomPngSprite(itemId);
                    if (sprite == null)
                    {
                        var baseSprite = TryGetVanillaIcon(templateItemId)
                                         ?? (string.IsNullOrWhiteSpace(fallbackTemplateItemId) ? null : TryGetVanillaIcon(fallbackTemplateItemId!));

                        if (baseSprite != null)
                        {
                            sprite = tintColor.HasValue
                                ? TryCreateTintedSprite(baseSprite, tintColor.Value, itemId) ?? baseSprite
                                : baseSprite;
                        }
                    }

                    if (sprite != null)
                        _createdSprites[itemId] = sprite;
                }

                if (sprite == null)
                    return false;

                if (ItemIconsCacheField?.GetValue(null) is Dictionary<string, Sprite> iconsCache)
                {
                    iconsCache[itemId] = sprite;
                    _registeredIconItemIds.Add(itemId);
                }

                string iconPath = PlayerHelper.GetItemNameIconPath(itemId);
                if (!string.IsNullOrWhiteSpace(iconPath) &&
                    CachedAddressLookupsField?.GetValue(null) is Dictionary<string, string> addrLookups)
                {
                    string lowerKey = iconPath.ToLowerInvariant();
                    if (!addrLookups.ContainsKey(lowerKey))
                    {
                        addrLookups[lowerKey] = iconPath;
                        _registeredAddressKeys.Add(lowerKey);
                    }
                }

                try
                {
                    var item = ItemsGetter.GetByName(itemId, suppressError: true);
                    if (item != null)
                        item.icon = sprite;
                }
                catch { }

                return true;
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Could not register UI icon for '{itemId}': {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Records a showcase visual cloning specification for a mod product so any live
        /// ShelfController (produce bin, fridge, freezer, display shelf) clones the template's
        /// 3D visual container under itemsVisualsContainer.
        /// </summary>
        public static void RegisterShowcaseVisualSpec(string productId, string[] templateItemIds, Color? tintColor = null)
        {
            if (string.IsNullOrWhiteSpace(productId) || templateItemIds == null || templateItemIds.Length == 0)
                return;

            _showcaseSpecs[productId] = new ShowcaseVisualSpec(productId, templateItemIds, tintColor);
        }

        /// <summary>
        /// Clears the per-scene patched shelf instance cache (call on building enter/exit or city load).
        /// </summary>
        public static void ClearSceneShelfCache()
        {
            _patchedShelfInstanceIds.Clear();
            _cachedBuildingShelves.Clear();
            _lastRefreshedStockByShelfId.Clear();
            _lastScannedBuildingItemCount = -1;
            _buildingShelvesScanned = false;
        }

        /// <summary>
        /// Fast, zero-scene-scan shelf refresh for the active building interior.
        /// Uses BuildingManager.Instance.allItemControllers instead of FindObjectsOfType&lt;ShelfController&gt;(true),
        /// caches shelf references for the current building, and skips buildings with zero showcase shelves
        /// (such as R&amp;D Labs, offices, or apartments) in O(1) time with 0 B allocation.
        /// </summary>
        public static int RefreshBuildingShelvesFast(bool forceRescan = false)
        {
            if (_showcaseSpecs.Count == 0)
                return 0;

            var bm = BuildingManager.Instance;
            if (bm == null || bm.allItemControllers == null)
                return forceRescan ? PatchAllSceneShelves() : 0;

            int patchedCount = 0;
            try
            {
                var controllers = bm.allItemControllers;
                int count = controllers.Count;

                if (forceRescan || !_buildingShelvesScanned || count != _lastScannedBuildingItemCount)
                {
                    _cachedBuildingShelves.Clear();
                    _lastScannedBuildingItemCount = count;
                    _buildingShelvesScanned = true;

                    for (int i = 0; i < count; i++)
                    {
                        var ic = controllers[i];
                        if (ic is ShelfController sc && !string.IsNullOrWhiteSpace(sc.itemName))
                        {
                            _cachedBuildingShelves.Add(sc);
                        }
                    }
                }

                if (_cachedBuildingShelves.Count == 0)
                    return 0;

                for (int i = _cachedBuildingShelves.Count - 1; i >= 0; i--)
                {
                    var sc = _cachedBuildingShelves[i];
                    if (sc == null)
                    {
                        _cachedBuildingShelves.RemoveAt(i);
                        continue;
                    }

                    int instId = sc.GetInstanceID();
                    if (!_patchedShelfInstanceIds.Contains(instId))
                    {
                        if (PatchSingleShelfController(sc))
                            patchedCount++;
                        _patchedShelfInstanceIds.Add(instId);
                    }

                    RefreshShelfIfHoldingModProduct(sc, instId);
                }
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Error refreshing building showcase shelves: {ex.Message}");
            }

            return patchedCount;
        }

        /// <summary>
        /// Scans ShelfController instances in the current building (or scene if BuildingManager is unavailable)
        /// and ensures every shelf that can showcase mod products has cloned 3D visual containers under
        /// itemsVisualsContainer, then refreshes any shelf currently holding a mod product.
        /// </summary>
        public static int PatchAllSceneShelves()
        {
            if (_showcaseSpecs.Count == 0)
                return 0;

            if (BuildingManager.Instance != null && BuildingManager.Instance.allItemControllers != null)
                return RefreshBuildingShelvesFast(forceRescan: true);

            int patchedCount = 0;
            try
            {
                var shelves = UnityEngine.Object.FindObjectsOfType<ShelfController>(true);
                if (shelves == null || shelves.Length == 0)
                    return 0;

                for (int i = 0; i < shelves.Length; i++)
                {
                    var sc = shelves[i];
                    if (sc == null || string.IsNullOrWhiteSpace(sc.itemName))
                        continue;

                    int instId = sc.GetInstanceID();
                    bool alreadyPatched = _patchedShelfInstanceIds.Contains(instId);

                    if (!alreadyPatched)
                    {
                        if (PatchSingleShelfController(sc))
                            patchedCount++;
                        _patchedShelfInstanceIds.Add(instId);
                    }

                    RefreshShelfIfHoldingModProduct(sc, instId);
                }
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Error patching scene showcase shelves: {ex.Message}");
            }

            return patchedCount;
        }

        private static bool PatchSingleShelfController(ShelfController sc)
        {
            var container = ShelfItemsVisualsContainerField?.GetValue(sc) as Transform;
            if (container == null)
                return false;

            var shelfItem = ItemsGetter.GetByName(sc.itemName, suppressError: true);
            if (shelfItem == null || shelfItem.itemsThatCanShowcase == null || shelfItem.itemsThatCanShowcase.Length == 0)
                return false;

            // Index existing child visual containers on this shelf by name (case-insensitive)
            var existingChildren = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
            for (int c = 0; c < container.childCount; c++)
            {
                var child = container.GetChild(c);
                if (child != null && !existingChildren.ContainsKey(child.name))
                    existingChildren[child.name] = child;
            }

            bool addedAny = false;
            foreach (var productId in shelfItem.itemsThatCanShowcase)
            {
                if (string.IsNullOrWhiteSpace(productId))
                    continue;
                if (!_showcaseSpecs.TryGetValue(productId, out var spec))
                    continue;
                if (existingChildren.ContainsKey(spec.ProductKey))
                    continue;

                Transform? templateChild = null;
                for (int t = 0; t < spec.TemplateKeys.Length; t++)
                {
                    if (existingChildren.TryGetValue(spec.TemplateKeys[t], out var found) && found != null)
                    {
                        templateChild = found;
                        break;
                    }
                }

                // Fallback to freshfood if this shelf supports freshfood visuals
                if (templateChild == null && existingChildren.TryGetValue("freshfood", out var ff) && ff != null)
                    templateChild = ff;

                if (templateChild == null)
                    continue;

                var clonedGo = UnityEngine.Object.Instantiate(templateChild.gameObject, container);
                clonedGo.name = spec.ProductKey;
                clonedGo.transform.localPosition = templateChild.localPosition;
                clonedGo.transform.localRotation = templateChild.localRotation;
                clonedGo.transform.localScale = templateChild.localScale;
                clonedGo.SetActive(false);

                if (spec.TintColor.HasValue)
                    ApplyTintToClonedVisual(clonedGo, spec.TintColor.Value);

                existingChildren[spec.ProductKey] = clonedGo.transform;
                addedAny = true;
            }

            return addedAny;
        }

        private static void RefreshShelfIfHoldingModProduct(ShelfController sc, int instId)
        {
            try
            {
                var itemInstance = sc.ItemInstance;
                if (itemInstance == null)
                    return;

                var stock = ItemHelper.GetStockInstance(itemInstance);
                string? stockItemName = stock?.itemName;

                if (string.IsNullOrWhiteSpace(stockItemName))
                {
                    _lastRefreshedStockByShelfId[instId] = null;
                    return;
                }

                if (!_showcaseSpecs.TryGetValue(stockItemName!, out var spec))
                {
                    _lastRefreshedStockByShelfId[instId] = stockItemName;
                    return;
                }

                // Fast path: if this shelf already had this exact mod product applied, skip reflection entirely
                if (_lastRefreshedStockByShelfId.TryGetValue(instId, out var prevStock) &&
                    string.Equals(prevStock, stockItemName, StringComparison.Ordinal))
                {
                    return;
                }

                var selectedContainer = ShelfSelectedContainerField?.GetValue(sc) as Transform;
                var selectedName = ShelfSelectedItemNameField?.GetValue(sc) as string;

                if (selectedContainer == null ||
                    !string.Equals(selectedContainer.name, spec.ProductKey, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(selectedName, stockItemName, StringComparison.OrdinalIgnoreCase))
                {
                    // Clear stale selection so ShowItemVisuals does not early-exit
                    ShelfSelectedContainerField?.SetValue(sc, null);
                    ShelfSelectedItemNameField?.SetValue(sc, null);
                    sc.ShowItemVisuals(stockItemName, false);
                    sc.UpdateVisuals();
                }

                _lastRefreshedStockByShelfId[instId] = stockItemName;
            }
            catch { }
        }

        private static Sprite? TryLoadCustomPngSprite(string itemId)
        {
            if (string.IsNullOrWhiteSpace(_modRootPath))
                return null;

            string key = ExtractIdWithoutType(itemId);
            if (string.IsNullOrWhiteSpace(key))
                return null;

            string iconsDir = Path.Combine(_modRootPath!, "Icons");
            if (!Directory.Exists(iconsDir))
                return null;

            string pngPath = Path.Combine(iconsDir, key + ".png");
            if (!File.Exists(pngPath))
                return null;

            try
            {
                byte[] bytes = File.ReadAllBytes(pngPath);
                if (bytes == null || bytes.Length == 0)
                    return null;

                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "AGRI_Icon_" + key
                };
                if (!ImageConversion.LoadImage(tex, bytes, markNonReadable: true))
                {
                    UnityEngine.Object.Destroy(tex);
                    return null;
                }

                _createdTextures.Add(tex);
                return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            catch
            {
                return null;
            }
        }

        private static Sprite? TryGetVanillaIcon(string vanillaItemId)
        {
            if (string.IsNullOrWhiteSpace(vanillaItemId))
                return null;

            try
            {
                string path = PlayerHelper.GetItemNameIconPath(vanillaItemId);
                if (!AddressableResolver.IsValidAddressableKey(path))
                    return null;

                return ItemHelper.GetIcon(vanillaItemId);
            }
            catch
            {
                return null;
            }
        }

        private static Sprite? TryCreateTintedSprite(Sprite source, Color tint, string itemId)
        {
            try
            {
                var srcTex = source.texture;
                if (srcTex == null)
                    return null;

                Rect r = source.rect;
                int w = Mathf.Max(1, Mathf.RoundToInt(r.width));
                int h = Mathf.Max(1, Mathf.RoundToInt(r.height));

                var rt = RenderTexture.GetTemporary(srcTex.width, srcTex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var prevRt = RenderTexture.active;
                try
                {
                    Graphics.Blit(srcTex, rt);
                    RenderTexture.active = rt;

                    var readable = new Texture2D(w, h, TextureFormat.RGBA32, false)
                    {
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp,
                        name = "AGRI_Tinted_" + ExtractIdWithoutType(itemId)
                    };
                    // ReadPixels uses bottom-left origin matching Sprite.rect
                    readable.ReadPixels(new Rect(r.x, r.y, w, h), 0, 0);

                    var pixels = readable.GetPixels();
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        Color p = pixels[i];
                        if (p.a <= 0.01f)
                            continue;

                        // Gentle tint blend preserving shading & highlights
                        Color tinted = new Color(
                            Mathf.Clamp01(p.r * tint.r),
                            Mathf.Clamp01(p.g * tint.g),
                            Mathf.Clamp01(p.b * tint.b),
                            p.a);
                        pixels[i] = Color.Lerp(p, tinted, 0.52f);
                    }

                    readable.SetPixels(pixels);
                    readable.Apply(false, true);
                    _createdTextures.Add(readable);

                    Vector2 pivot = new Vector2(
                        r.width > 0f ? source.pivot.x / r.width : 0.5f,
                        r.height > 0f ? source.pivot.y / r.height : 0.5f);
                    return Sprite.Create(readable, new Rect(0, 0, w, h), pivot, source.pixelsPerUnit);
                }
                finally
                {
                    RenderTexture.active = prevRt;
                    RenderTexture.ReleaseTemporary(rt);
                }
            }
            catch
            {
                return null;
            }
        }

        private static void ApplyTintToClonedVisual(GameObject clonedRoot, Color tint)
        {
            try
            {
                int colorKey =
                    ((int)(tint.r * 255f) << 16) |
                    ((int)(tint.g * 255f) << 8) |
                    (int)(tint.b * 255f);

                var renderers = clonedRoot.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    var rend = renderers[i];
                    if (rend == null)
                        continue;

                    var mats = rend.sharedMaterials;
                    if (mats == null || mats.Length == 0)
                        continue;

                    bool changed = false;
                    var newMats = new Material[mats.Length];
                    for (int m = 0; m < mats.Length; m++)
                    {
                        var srcMat = mats[m];
                        if (srcMat == null)
                            continue;

                        var cacheKey = (srcMat.GetInstanceID(), colorKey);
                        if (!_tintedMaterialCache.TryGetValue(cacheKey, out var tintedMat) || tintedMat == null)
                        {
                            tintedMat = new Material(srcMat);
                            if (tintedMat.HasProperty("_BaseColor"))
                            {
                                Color orig = tintedMat.GetColor("_BaseColor");
                                tintedMat.SetColor("_BaseColor", Color.Lerp(orig, orig * tint, 0.55f));
                            }
                            if (tintedMat.HasProperty("_Color"))
                            {
                                Color orig = tintedMat.GetColor("_Color");
                                tintedMat.SetColor("_Color", Color.Lerp(orig, orig * tint, 0.55f));
                            }
                            _tintedMaterialCache[cacheKey] = tintedMat;
                        }

                        newMats[m] = tintedMat;
                        changed = true;
                    }

                    if (changed)
                        rend.sharedMaterials = newMats;
                }
            }
            catch { }
        }

        public static void UnregisterAll()
        {
            try
            {
                if (ItemIconsCacheField?.GetValue(null) is Dictionary<string, Sprite> iconsCache)
                {
                    foreach (var id in _registeredIconItemIds)
                        iconsCache.Remove(id);
                }
            }
            catch { }
            _registeredIconItemIds.Clear();

            try
            {
                if (CachedAddressLookupsField?.GetValue(null) is Dictionary<string, string> addrLookups)
                {
                    foreach (var key in _registeredAddressKeys)
                        addrLookups.Remove(key);
                }
            }
            catch { }
            _registeredAddressKeys.Clear();

            foreach (var tex in _createdTextures)
            {
                try { if (tex != null) UnityEngine.Object.Destroy(tex); } catch { }
            }
            _createdTextures.Clear();
            _createdSprites.Clear();

            foreach (var mat in _tintedMaterialCache.Values)
            {
                try { if (mat != null) UnityEngine.Object.Destroy(mat); } catch { }
            }
            _tintedMaterialCache.Clear();

            _showcaseSpecs.Clear();
            _patchedShelfInstanceIds.Clear();
        }
    }
}
