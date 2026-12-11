#nullable enable
using System;
using System.Reflection;
using AgricultureExpansion.Utilities;
using TMPro;
using UI;
using UI.Smartphone;
using UnityEngine;
using UnityEngine.UI;

namespace AgricultureExpansion.UI.RloClone
{
    /// <summary>
    /// Exact phone & top-bar app registration ported from Real Life Overhaul (Core/GameUi/PhoneApps.cs).
    /// Clones appButtonTemplate onto BOTH SmartphoneUI (HUD phone) and FullMenu (Topbar/AppButtons)
    /// using the exact same Id on both buttons and the appsContainer panel, calls AppButton.SetIcon(),
    /// and opens/closes identically to RLO's PhoneApp.Select().
    /// </summary>
    public sealed class RloPhoneApp
    {
        private static readonly FieldInfo? HudTemplateField =
            typeof(SmartphoneUI).GetField("appButtonTemplate", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo? MenuTemplateField =
            typeof(FullMenu).GetField("appButtonTemplate", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        private readonly string _id;
        private string _title;
        private readonly Sprite? _icon;
        private readonly Func<FullMenu, Transform, GameObject?> _buildPanel;
        private readonly Action? _onOpened;
        private readonly Action? _onClosed;

        private SmartphoneUI? _phone;
        private FullMenu? _menu;
        private SmartphoneAppButton? _hudButton;
        private FullMenuAppButton? _menuButton;
        private Transform? _dormant;
        private int _badge;

        public GameObject? Root { get; private set; }
        public bool Installed => _menu != null && _hudButton != null && _menuButton != null;
        public bool Showing => Root != null && Root.activeInHierarchy;

        public RloPhoneApp(
            string id,
            string title,
            Sprite? icon,
            Func<FullMenu, Transform, GameObject?> buildPanel,
            Action? onOpened = null,
            Action? onClosed = null)
        {
            _id = id;
            _title = title;
            _icon = icon;
            _buildPanel = buildPanel;
            _onOpened = onOpened;
            _onClosed = onClosed;
        }

        public static bool IsPhoneReady(out SmartphoneUI? phone, out FullMenu? menu)
        {
            phone = null;
            menu = null;
            var uis = InstanceBehavior<UIs>.Instance;
            if (uis == null || uis.smartphoneUI == null || uis.fullMenu == null || uis.fullMenu.appsContainer == null)
                return false;

            phone = uis.smartphoneUI;
            menu = uis.fullMenu;
            if (phone.appButtons == null || phone.appButtons.Count == 0)
                return false;

            // Ensure FullMenu.Start() has populated Topbar/AppButtons
            Transform? menuTemplate = FindTemplate(menu, MenuTemplateField, menu.transform, typeof(FullMenuAppButton));
            if (menuTemplate == null || menuTemplate.parent == null)
                return false;

            Transform row = menuTemplate.parent;
            for (int i = 0; i < row.childCount; i++)
            {
                Transform child = row.GetChild(i);
                if (child != menuTemplate && child.gameObject.activeSelf &&
                    Enum.TryParse(child.name, out AppName _) &&
                    child.GetComponent<FullMenuAppButton>() != null)
                {
                    return true;
                }
            }
            return false;
        }

        public bool TryInstall()
        {
            if (Installed) return true;
            if (!IsPhoneReady(out var phone, out var menu) || phone == null || menu == null)
                return false;

            try
            {
                Transform? hudTemplate = FindTemplate(phone, HudTemplateField, phone.transform, typeof(SmartphoneAppButton));
                Transform? menuTemplate = FindTemplate(menu, MenuTemplateField, menu.transform, typeof(FullMenuAppButton));
                if (hudTemplate == null || menuTemplate == null || hudTemplate.parent == null || menuTemplate.parent == null)
                    return false;

                // Clean up any stale buttons with the same ID
                var existingHud = hudTemplate.parent.Find(_id);
                if (existingHud != null) UnityEngine.Object.DestroyImmediate(existingHud.gameObject);
                var existingMenu = menuTemplate.parent.Find(_id);
                if (existingMenu != null) UnityEngine.Object.DestroyImmediate(existingMenu.gameObject);
                var existingPanel = menu.appsContainer.Find(_id);
                if (existingPanel != null) UnityEngine.Object.DestroyImmediate(existingPanel.gameObject);

                _phone = phone;
                _menu = menu;
                _dormant = RloUiClone.Dormant(menu.canvasGroup != null ? menu.canvasGroup.transform : menu.transform, "AgriDormant_" + _id);

                // Clone HUD Smartphone button
                Transform hud = UnityEngine.Object.Instantiate(hudTemplate, hudTemplate.parent, false);
                hud.name = _id;
                hud.gameObject.tag = "Untagged";
                _hudButton = hud.GetComponent<SmartphoneAppButton>();

                // Clone FullMenu Top App Bar button (Topbar/AppButtons)
                Transform inMenu = UnityEngine.Object.Instantiate(menuTemplate, menuTemplate.parent, false);
                inMenu.name = _id;
                inMenu.gameObject.tag = "Untagged";
                _menuButton = inMenu.GetComponent<FullMenuAppButton>();

                if (_hudButton == null || _menuButton == null)
                {
                    UnityEngine.Object.Destroy(hud.gameObject);
                    UnityEngine.Object.Destroy(inMenu.gameObject);
                    return false;
                }

                DressButton(hud, _hudButton, _title, _icon, Open);
                DressButton(inMenu, _menuButton, _title, _icon, Open);

                _hudButton.HideOutline();
                _hudButton.UpdateBadgeCount(_badge);
                _menuButton.HideSelectedIcon();

                hud.gameObject.SetActive(true);
                inMenu.gameObject.SetActive(true);

                // Force layout rebuild on top bar & notify RLO PhoneGridPager if present
                if (menuTemplate.parent is RectTransform rt)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
                NotifyRloPagers(hudTemplate.parent, menuTemplate.parent);

                ModLogger.Info($"RloPhoneApp: Installed '{_id}' ({_title}) on HUD Phone & FullMenu Top App Bar.");
                return true;
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"RloPhoneApp.TryInstall('{_id}') failed: {ex.Message}");
                return false;
            }
        }

        public void SetTitle(string title)
        {
            _title = title;
            if (_hudButton != null)
            {
                var comp = FindTitleComponent(_hudButton.transform);
                if (comp != null) RloUiClone.Words(comp, title);
            }
            if (_menuButton != null)
            {
                var comp = FindTitleComponent(_menuButton.transform);
                if (comp != null) RloUiClone.Words(comp, title);
            }
            if (Showing && _menu != null && _menu.appNameLabel != null)
            {
                RloUiClone.Words(_menu.appNameLabel, title);
            }
        }

        public void SetBadge(int count)
        {
            if (count == _badge) return;
            _badge = count;
            if (_hudButton != null)
            {
                try { _hudButton.UpdateBadgeCount(count); } catch { }
            }
        }

        public void Open()
        {
            if (!Installed && !TryInstall()) return;
            if (_menu == null || _menu.appsContainer == null) return;

            if (Root == null)
            {
                if (_dormant == null) return;
                GameObject? built = _buildPanel(_menu, _dormant);
                if (built == null) return;

                built.SetActive(false);
                built.name = _id;
                built.transform.SetParent(_menu.appsContainer, false);
                if (built.GetComponent<CanvasGroup>() == null)
                    built.AddComponent<CanvasGroup>();
                built.AddComponent<RloPhoneAppRoot>().App = this;
                Root = built;
            }

            try
            {
                try { _phone?.StopOutliningCurrentApp(); } catch { }
                try
                {
                    var uis = InstanceBehavior<UIs>.Instance;
                    uis?.buildingResume?.Close();
                }
                catch { }

                bool wasOpen = FullMenu.IsOpen;
                Transform container = _menu.appsContainer;
                for (int i = 0; i < container.childCount; i++)
                {
                    GameObject child = container.GetChild(i).gameObject;
                    bool mine = child == Root;
                    if (child.activeSelf != mine)
                        child.SetActive(mine);
                }

                var rootComp = Root.GetComponent<RloPhoneAppRoot>();
                rootComp?.FadeIn(wasOpen ? _menu.transitionDuration : 0f);

                if (!wasOpen)
                    _menu.Toggle(true);
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"RloPhoneApp.Open('{_id}') failed: {ex.Message}");
            }
        }

        public void Close()
        {
            if (Root != null && Root.activeSelf)
                Root.SetActive(false);
            if (_menuButton != null)
            {
                try { _menuButton.HideSelectedIcon(); } catch { }
            }
        }

        internal void Shown()
        {
            try
            {
                if (_menu != null && _menu.appNameLabel != null)
                {
                    RloUiClone.Words(_menu.appNameLabel, _title);
                }
                if (_menuButton != null && _menuButton.transform.parent != null)
                {
                    var all = _menuButton.transform.parent.GetComponentsInChildren<FullMenuAppButton>(false);
                    for (int i = 0; i < all.Length; i++)
                        all[i].HideSelectedIcon();
                    _menuButton.ShowSelectedIcon();

                    // If RLO's PhoneGridPager is paging Topbar/AppButtons, turn to our button's page
                    ShowPageInRloStrip(_menuButton.transform.parent, _menuButton.transform);
                }
                _onOpened?.Invoke();
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"RloPhoneApp.Shown('{_id}') error: {ex.Message}");
            }
        }

        internal void Hidden()
        {
            try
            {
                if (_menuButton != null)
                    _menuButton.HideSelectedIcon();
                _onClosed?.Invoke();
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"RloPhoneApp.Hidden('{_id}') error: {ex.Message}");
            }
        }

        public void Remove()
        {
            Retire(_hudButton != null ? _hudButton.gameObject : null);
            Retire(_menuButton != null ? _menuButton.gameObject : null);
            Retire(Root);
            Retire(_dormant != null ? _dormant.gameObject : null);
            _hudButton = null;
            _menuButton = null;
            Root = null;
            _dormant = null;
            _menu = null;
            _phone = null;
        }

        private static void Retire(GameObject? go)
        {
            if (go == null) return;
            go.SetActive(false);
            go.transform.SetParent(null, false);
            UnityEngine.Object.Destroy(go);
        }

        private static Transform? FindTemplate(object owner, FieldInfo? field, Transform under, Type buttonType)
        {
            try
            {
                if (field != null && field.GetValue(owner) is Transform t && t.GetComponent(buttonType) != null)
                    return t;
            }
            catch { }

            Component[] all = under.GetComponentsInChildren(buttonType, true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == "AppButtonTemplate")
                    return all[i].transform;
            }
            return all.Length > 0 ? all[0].transform : null;
        }

        private static void DressButton(Transform button, AppButton script, string title, Sprite? icon, Action click)
        {
            var titleComp = FindTitleComponent(button);
            if (titleComp != null) RloUiClone.Words(titleComp, title);
            if (icon != null)
            {
                try { script.SetIcon(icon); } catch { }
            }
            RloUiClone.Rewire(button, click);
        }

        private static Component? FindTitleComponent(Transform button)
        {
            // Match RLO PhoneApps.cs: prefer TextLocalizationComponent (Badge never has one), then "Title" child,
            // then any TMP_Text not inside a "Badge" hierarchy.
            var loc = button.GetComponentInChildren<Localizor.LanguageChangeEvent.TextLocalizationComponent>(true);
            if (loc != null) return loc;

            var named = button.Find("Title");
            if (named != null)
            {
                var t = named.GetComponent<TMP_Text>();
                if (t != null) return t;
            }

            foreach (var txt in button.GetComponentsInChildren<TMP_Text>(true))
            {
                if (txt == null) continue;
                bool isBadge = false;
                for (Transform? p = txt.transform; p != null && p != button; p = p.parent)
                {
                    if (p.name.IndexOf("Badge", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        isBadge = true;
                        break;
                    }
                }
                if (!isBadge) return txt;
            }
            return null;
        }

        private static void NotifyRloPagers(Transform hudGrid, Transform topBar)
        {
            InvokePagerMethod(hudGrid, "Refresh");
            InvokePagerMethod(topBar, "Refresh");
        }

        private static void ShowPageInRloStrip(Transform topBar, Transform button)
        {
            try
            {
                foreach (MonoBehaviour mb in topBar.GetComponents<MonoBehaviour>())
                {
                    if (mb != null && mb.GetType().Name == "PhoneGridPager")
                    {
                        var m = mb.GetType().GetMethod("ShowPageOf", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        m?.Invoke(mb, new object[] { button });
                        break;
                    }
                }
            }
            catch { }
        }

        private static void InvokePagerMethod(Transform container, string methodName)
        {
            try
            {
                foreach (MonoBehaviour mb in container.GetComponents<MonoBehaviour>())
                {
                    if (mb != null && mb.GetType().Name == "PhoneGridPager")
                    {
                        var m = mb.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                        m?.Invoke(mb, null);
                        break;
                    }
                }
            }
            catch { }
        }
    }

    public sealed class RloPhoneAppRoot : MonoBehaviour
    {
        internal RloPhoneApp? App;

        private void OnEnable() => App?.Shown();

        private void OnDisable()
        {
            var group = GetComponent<CanvasGroup>();
            if (group != null) group.alpha = 1f;
            App?.Hidden();
        }

        internal void FadeIn(float seconds)
        {
            var group = GetComponent<CanvasGroup>();
            if (group == null) return;
            if (seconds <= 0f) { group.alpha = 1f; return; }
            var fade = GetComponent<RloPanelFade>() ?? gameObject.AddComponent<RloPanelFade>();
            fade.Begin(group, seconds);
        }
    }

    public sealed class RloPanelFade : MonoBehaviour
    {
        private CanvasGroup? _group;
        private float _from, _for;

        internal void Begin(CanvasGroup group, float seconds)
        {
            _group = group;
            _from = Time.unscaledTime;
            _for = seconds;
            group.alpha = 0f;
            enabled = true;
        }

        private void Update()
        {
            float t = _group != null && _for > 0f ? (Time.unscaledTime - _from) / _for : 1f;
            if (_group != null) _group.alpha = Mathf.Clamp01(t);
            if (t >= 1f) enabled = false;
        }

        private void OnDisable()
        {
            if (_group != null) _group.alpha = 1f;
            enabled = false;
        }
    }
}
