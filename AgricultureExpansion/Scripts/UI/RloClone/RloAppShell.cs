#nullable enable
using System;
using System.Reflection;
using AgricultureExpansion.Utilities;
using EnhancedUI.EnhancedScroller;
using TMPro;
using UI.Smartphone;
using UnityEngine;
using UnityEngine.UI;

namespace AgricultureExpansion.UI.RloClone
{
    /// <summary>
    /// Exact app frame cloned asleep from Big Ambitions' MyEmployees app,
    /// ported directly from Real Life Overhaul (Core/GameUi/AppShell.cs).
    /// </summary>
    public sealed class RloAppShell
    {
        private static readonly string[] Harmless =
        {
            "ButtonEffects", "ToggleClickSound", "Badge", "HoverEffect", "ScrollBarDraggingComponent", "ScrollBarHandleSizeLimiter"
        };

        public string Name { get; private set; } = string.Empty;
        public GameObject Root { get; private set; } = null!;
        public Component Header { get; private set; } = null!;
        public RloInfoBox Box { get; private set; } = null!;
        public Button[] Tabs { get; private set; } = Array.Empty<Button>();
        public TMP_Text[] TabLabels { get; private set; } = Array.Empty<TMP_Text>();
        public Transform List { get; private set; } = null!;
        public Transform Headers { get; private set; } = null!;
        public EnhancedScroller Scroller { get; private set; } = null!;
        public GameObject RowPrefab { get; private set; } = null!;
        public Color RowSelected { get; private set; } = new(0.741f, 0.78f, 0.812f, 1f);
        public GameObject? FilterTemplate { get; private set; }
        public bool CanSort { get; private set; }
        public Action<int>? HeaderClicked;

        private readonly Transform?[] _headCells = new Transform?[RloTableSpec.MaxColumns];
        private readonly Button?[] _headButtons = new Button?[RloTableSpec.MaxColumns];
        private readonly Transform?[] _headTitles = new Transform?[RloTableSpec.MaxColumns];
        private readonly GameObject?[] _arrowsUp = new GameObject?[RloTableSpec.MaxColumns];
        private readonly GameObject?[] _arrowsDown = new GameObject?[RloTableSpec.MaxColumns];
        private int _headCount;
        private RloTableSpec? _columnsOf;

        public static RloAppShell? Make(FullMenu? menu, Transform? dormant, string name, int accentRgb)
        {
            try
            {
                if (menu == null || menu.myEmployees == null || dormant == null)
                {
                    ModLogger.Warn($"RloAppShell: MyEmployees not found to clone '{name}'");
                    return null;
                }

                var shell = new RloAppShell();
                GameObject source = menu.myEmployees.gameObject;
                GameObject? rowSource = RowOf(source);
                GameObject? root = RloUiClone.Asleep(source, dormant, name);
                if (root == null) return null;
                shell.Root = root;

                Transform? filter = root.transform.Find("Layout 30-70/Right/MassActionDropdown");
                RloUiClone.StripGameScripts(root, script =>
                    Array.IndexOf(Harmless, script.GetType().Name) >= 0 ||
                    (filter != null && script.transform.IsChildOf(filter)));

                Transform? layout = RloUiClone.Need(root.transform, "Layout 30-70", name);
                Transform? left = RloUiClone.Need(layout, "Left", name);
                Transform? right = RloUiClone.Need(layout, "Right", name);
                Transform? header = RloUiClone.Need(layout, "Header", name);
                Transform? whiteBox = RloUiClone.Need(left, "WhiteBox", name);
                Transform? tabs = RloUiClone.Need(right, "TableTabs", name);
                Transform? list = RloUiClone.Need(right, "EmployeesList", name);
                Transform? headers = RloUiClone.Need(list, "Headers", name);

                if (layout == null || left == null || right == null || header == null ||
                    whiteBox == null || tabs == null || list == null || headers == null || rowSource == null)
                {
                    if (rowSource == null) ModLogger.Warn($"RloAppShell ({name}): MyEmployees row prefab not found");
                    UnityEngine.Object.DestroyImmediate(root);
                    return null;
                }

                shell.Scroller = list.GetComponentInChildren<EnhancedScroller>(true);
                ScrollRect? style = shell.Scroller != null ? shell.Scroller.GetComponent<ScrollRect>() : null;
                Transform templates = RloUiClone.Dormant(root.transform, "Templates");
                var box = RloInfoBox.From(whiteBox, templates, style);
                if (shell.Scroller == null || box == null)
                {
                    UnityEngine.Object.DestroyImmediate(root);
                    return null;
                }
                shell.Box = box;
                shell.Name = name;
                shell.Box.SetAccent(accentRgb);
                shell.TakeFilter(filter, templates);

                shell.Header = header;
                var headline = header.GetComponent<TMP_Text>();
                if (headline != null)
                {
                    var rect = (RectTransform)header;
                    rect.sizeDelta = new Vector2(1060f, rect.sizeDelta.y);
                    headline.textWrappingMode = TextWrappingModes.NoWrap;
                    headline.overflowMode = TextOverflowModes.Ellipsis;
                }

                RloUiClone.KeepOnly(right, "TableTabs", "EmployeesList");
                RloUiClone.KeepOnly(left, "WhiteBox");
                left.gameObject.SetActive(true);
                whiteBox.gameObject.SetActive(true);
                list.gameObject.SetActive(true);
                tabs.gameObject.SetActive(true);
                layout.gameObject.SetActive(true);

                for (int i = root.transform.childCount - 1; i >= 0; i--)
                {
                    Transform child = root.transform.GetChild(i);
                    if (child != layout && child.name != "Templates")
                        UnityEngine.Object.DestroyImmediate(child.gameObject);
                }

                shell.Tabs = new Button[2];
                shell.TabLabels = new TMP_Text[2];
                for (int i = 0; i < tabs.childCount && i < 2; i++)
                {
                    Transform tab = tabs.GetChild(i);
                    shell.Tabs[i] = RloUiClone.Rewire(tab, null)!;
                    Transform? label = tab.Find("Label");
                    shell.TabLabels[i] = label != null ? label.GetComponent<TMP_Text>() : null!;
                    var badge = tab.GetComponentInChildren<global::UI.Elements.Badge>(true);
                    if (badge != null) badge.gameObject.SetActive(false);
                }
                for (int i = tabs.childCount - 1; i >= 2; i--)
                    UnityEngine.Object.DestroyImmediate(tabs.GetChild(i).gameObject);

                if (shell.Tabs[0] == null || shell.Tabs[1] == null || shell.TabLabels[0] == null || shell.TabLabels[1] == null)
                {
                    UnityEngine.Object.DestroyImmediate(root);
                    return null;
                }

                shell.List = list;
                shell.Headers = headers;
                shell.ReadHeaders();
                RloUiClone.KeepOnly(list, "Headers", "ListBackground", shell.Scroller.name);
                shell.Scroller.padding = new RectOffset(0, 30, 0, 0);

                shell.RowPrefab = RloUiClone.Asleep(rowSource, dormant, name + " Row")!;
                shell.ReadRowColours();
                RloUiClone.StripGameScripts(shell.RowPrefab, script => Array.IndexOf(Harmless, script.GetType().Name) >= 0);
                return shell;
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"RloAppShell.Make failed for '{name}': {ex.Message}");
                return null;
            }
        }

        private static GameObject? RowOf(GameObject myEmployees)
        {
            var gameAsm = typeof(SmartphoneUI).Assembly;
            Type? tableType = gameAsm.GetType("UI.Smartphone.Apps.MyEmployees.EmployeeScrollerController");
            FieldInfo? prefabField = tableType?.GetField("prefab", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (tableType == null || prefabField == null) return null;

            foreach (MonoBehaviour s in myEmployees.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (s != null && s.GetType() == tableType)
                {
                    var prefab = prefabField.GetValue(s) as Component;
                    return prefab != null ? prefab.gameObject : null;
                }
            }
            return null;
        }

        private void ReadRowColours()
        {
            foreach (MonoBehaviour s in RowPrefab.GetComponents<MonoBehaviour>())
            {
                if (s == null) continue;
                FieldInfo? field = s.GetType().GetField("selectedBackgroundColor", BindingFlags.Instance | BindingFlags.Public);
                if (field != null && field.FieldType == typeof(Color))
                {
                    RowSelected = (Color)field.GetValue(s);
                    return;
                }
            }
        }

        private void TakeFilter(Transform? filter, Transform templates)
        {
            if (filter == null || !RloFilterDrop.Is(filter.gameObject))
            {
                if (filter != null) UnityEngine.Object.DestroyImmediate(filter.gameObject);
                return;
            }
            filter.SetParent(templates, false);
            filter.name = "Filter";
            FilterTemplate = filter.gameObject;
        }

        private void ReadHeaders()
        {
            _headCount = 0;
            bool whole = true;
            for (int i = 0; i < Headers.childCount && _headCount < RloTableSpec.MaxColumns; i++)
            {
                Transform cell = Headers.GetChild(i);
                var element = cell.GetComponent<LayoutElement>();
                if (element != null && element.ignoreLayout) continue;

                int column = _headCount++;
                Transform? up = cell.Find("ArrowUp"), down = cell.Find("ArrowDown");
                _headCells[column] = cell;
                _headTitles[column] = cell.Find("Title");
                _arrowsUp[column] = up != null ? up.gameObject : null;
                _arrowsDown[column] = down != null ? down.gameObject : null;
                _headButtons[column] = RloUiClone.Rewire(cell, () => HeaderClicked?.Invoke(column));
                whole &= _headButtons[column] != null && up != null && down != null;
                cell.name = "Column" + column;
            }
            CanSort = whole && _headCount > 0;
        }

        public bool SetColumns(RloTableSpec spec)
        {
            var layout = Headers.GetComponent<HorizontalLayoutGroup>();
            if (layout == null) return false;
            if (ReferenceEquals(spec, _columnsOf)) return true;
            _columnsOf = spec;
            RowLayout(layout);

            for (int i = 0; i < _headCount; i++)
            {
                Transform? cell = _headCells[i];
                if (cell == null) continue;
                bool used = i < spec.Count;
                if (cell.gameObject.activeSelf != used) cell.gameObject.SetActive(used);
                if (!used) continue;

                RloTableColumn column = spec.Columns[i];
                if (_headTitles[i] != null) RloUiClone.Words(_headTitles[i], column.Title);
                Width(cell, column.Width, column.Flexible);
                var group = cell.GetComponent<HorizontalLayoutGroup>();
                if (group != null) group.childAlignment = column.Right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
                if (_headButtons[i] != null) _headButtons[i]!.interactable = CanSort && column.Sort != RloTableSort.None;
            }
            return _headCount >= spec.Count;
        }

        public void ShowSort(int column, bool ascending)
        {
            for (int i = 0; i < _headCount; i++)
            {
                if (_arrowsUp[i] != null) _arrowsUp[i]!.SetActive(CanSort && i == column && ascending);
                if (_arrowsDown[i] != null) _arrowsDown[i]!.SetActive(CanSort && i == column && !ascending);
            }
        }

        public static bool PrepareRow(GameObject row, int cells, string app)
        {
            Transform t = row.transform;
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            Transform? first = t.Find("EmployeeName");
            if (layout == null || first == null || first.GetComponent<TMP_Text>() == null)
            {
                ModLogger.Warn($"RloAppShell ({app}): MyEmployees row structure mismatch");
                return false;
            }
            RloUiClone.KeepOnly(t, "Background", "RaycastTarget", "EmployeeName");
            first.name = "Cell0";
            for (int i = 1; i < cells; i++)
            {
                GameObject copy = UnityEngine.Object.Instantiate(first.gameObject, t, false);
                copy.name = "Cell" + i;
            }
            RowLayout(layout);
            for (int i = 0; i < cells; i++)
            {
                Transform? cell = t.Find("Cell" + i);
                if (cell == null) continue;
                Width(cell, 200f, i == 0);
                var txt = cell.GetComponent<TMP_Text>();
                if (txt != null)
                {
                    txt.textWrappingMode = TextWrappingModes.NoWrap;
                    txt.overflowMode = TextOverflowModes.Ellipsis;
                }
            }
            return true;
        }

        public static void RowLayout(HorizontalLayoutGroup layout)
        {
            layout.padding = new RectOffset(40, 30, layout.padding.top, layout.padding.bottom);
            layout.spacing = 20f;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = false;
        }

        public static void Width(Transform cell, float width, bool flexible)
        {
            LayoutElement element = cell.GetComponent<LayoutElement>() ?? cell.gameObject.AddComponent<LayoutElement>();
            element.ignoreLayout = false;
            element.minWidth = flexible ? 120f : width;
            element.preferredWidth = width;
            element.flexibleWidth = flexible ? 1f : 0f;
        }

        public bool SetTabCount(int count)
        {
            if (count <= 2 || Tabs.Length != 2) return count == 2;
            Transform bar = Tabs[0].transform.parent;
            var tabs = new Button[count];
            var labels = new TMP_Text[count];
            tabs[0] = Tabs[0];
            labels[0] = TabLabels[0];
            tabs[count - 1] = Tabs[1];
            labels[count - 1] = TabLabels[1];

            for (int i = 1; i < count - 1; i++)
            {
                GameObject copy = UnityEngine.Object.Instantiate(Tabs[0].gameObject, bar, false);
                copy.name = "Tab" + i;
                copy.transform.SetSiblingIndex(i);
                var picture = copy.GetComponent<Image>();
                if (picture != null) picture.sprite = null;
                tabs[i] = RloUiClone.Rewire(copy.transform, null)!;
                Transform? label = copy.transform.Find("Label");
                labels[i] = label != null ? label.GetComponent<TMP_Text>() : null!;
                if (tabs[i] == null || labels[i] == null) return false;
            }
            Tabs = tabs;
            TabLabels = labels;
            return true;
        }

        public void ShowTab(int index)
        {
            var references = InstanceBehavior<GlobalReferences>.Instance;
            for (int i = 0; i < Tabs.Length; i++)
            {
                Tabs[i].interactable = i != index;
                if (references != null && TabLabels[i] != null)
                {
                    TabLabels[i].color = i == index ? references.colors.black : references.colors.darkGrey;
                }
            }
        }
    }
}
