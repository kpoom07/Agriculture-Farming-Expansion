#nullable enable
using System;
using System.Collections.Generic;
using AgricultureExpansion.Utilities;
using BaTable;
using EnhancedUI.EnhancedScroller;
using Extensions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AgricultureExpansion.UI.RloClone
{
    public sealed class RloTableView
    {
        public readonly RloTableModel Model = new();
        public Action<bool>? Changed;

        private readonly RloAppShell _shell;
        private readonly RloFilterDrop?[] _drops = new RloFilterDrop?[RloTableSpec.MaxFilters];
        private readonly List<string>[] _options = new List<string>[RloTableSpec.MaxFilters];
        private readonly List<int>[] _optionKinds = new List<int>[RloTableSpec.MaxFilters];
        private readonly Action<int>[] _pickers = new Action<int>[RloTableSpec.MaxFilters];
        private bool _filtersOff;

        public RloTableView(RloAppShell shell)
        {
            _shell = shell;
            shell.HeaderClicked = HeaderClicked;
            for (int g = 0; g < RloTableSpec.MaxFilters; g++)
            {
                int filter = g;
                _options[g] = new List<string>(16);
                _optionKinds[g] = new List<int>(16);
                _pickers[g] = option => Picked(filter, option);
            }
        }

        public bool CanFilter => !_filtersOff && _shell.FilterTemplate != null;

        public void Begin(RloTableSpec spec, List<RloTableRow> rows)
        {
            _shell.SetColumns(spec);
            Model.Begin(spec, rows);
        }

        public void Apply()
        {
            Model.Apply();
            Shown();
        }

        private void Shown()
        {
            RloTableSpec? spec = Model.Spec;
            if (spec == null) return;
            int column = spec.OrderColumn;
            _shell.ShowSort(column >= 0 && column < spec.Count && spec.Columns[column].Sort != RloTableSort.None ? column : -1, spec.OrderAscending);

            for (int g = 0; g < RloTableSpec.MaxFilters; g++)
            {
                bool wanted = g < spec.FilterCount && CanFilter && Model.KindsHeld(g) >= 2;
                if (!wanted && _drops[g] == null) continue;
                try
                {
                    if (wanted) Offer(spec, g);
                    else _drops[g]?.Show(false);
                }
                catch (Exception ex)
                {
                    FiltersFailed(ex);
                }
            }
        }

        private void Offer(RloTableSpec spec, int g)
        {
            if (_drops[g] == null)
            {
                _drops[g] = RloFilterDrop.Make(_shell.FilterTemplate, _shell.List != null ? _shell.List.parent : null, g, "Filter" + g);
                if (_drops[g] == null) throw new InvalidOperationException("FilterDrop clone failed");
            }
            RloTableFilter filter = spec.Filters[g];
            List<string> options = _options[g];
            List<int> kinds = _optionKinds[g];
            options.Clear();
            kinds.Clear();
            options.Add(filter.AllLabel);
            kinds.Add(-1);
            int chosen = 0;
            for (int k = 0; k < filter.Kinds; k++)
            {
                if (Model.KindCount(g, k) == 0) continue;
                if (k == filter.Chosen) chosen = options.Count;
                options.Add(filter.OwnNames ? filter.Names[k] : filter.KindLabels![k]);
                kinds.Add(k);
            }
            _drops[g]!.Set(options, chosen, _pickers[g]);
            _drops[g]!.Show(true);
        }

        private void FiltersFailed(Exception ex)
        {
            if (_filtersOff) return;
            _filtersOff = true;
            ModLogger.Warn($"RloFilterDrop failed: {ex.Message}");
            for (int g = 0; g < RloTableSpec.MaxFilters; g++)
            {
                try { if (_drops[g]?.Object != null) _drops[g]!.Object!.SetActive(false); } catch { }
            }
        }

        private void HeaderClicked(int column)
        {
            if (Model.Spec == null) return;
            if (!Model.SortBy(column)) return;
            Shown();
            Changed?.Invoke(false);
        }

        private void Picked(int filter, int option)
        {
            RloTableSpec? spec = Model.Spec;
            if (spec == null || filter >= spec.FilterCount || option < 0 || option >= _optionKinds[filter].Count) return;
            int kind = _optionKinds[filter][option];
            if (kind == spec.Filters[filter].Chosen) return;
            Model.Choose(filter, kind);
            Shown();
            Changed?.Invoke(true);
        }
    }

    /// <summary>
    /// Exact BaTable over EnhancedScroller cloned from Big Ambitions' MyEmployees table (RLO Core/GameUi/DataTable.cs).
    /// </summary>
    public sealed class RloDataTable : BaTable<RloDataCellView, RloTableRow>
    {
        public Func<double, string> Money = amount => $"${amount:N0}";
        public Action? SelectionLost;
        public Action? Filtered;

        private readonly List<RloTableRow> _shown = new(48);
        private readonly RloTableRow _total = new(), _empty = new();
        private List<RloTableRow>? _source;
        private RloTableView? _view;
        private bool _started, _jump;
        private int _layout;

        public RloTableSpec? Spec => _view != null ? _view.Model.Spec : null;
        public int Layout => _layout;
        public Color RowSelected { get; private set; }

        public static RloDataTable? On(RloAppShell? shell, string app)
        {
            if (shell == null || shell.List == null || shell.Scroller == null || shell.RowPrefab == null)
                return null;
            if (!RloAppShell.PrepareRow(shell.RowPrefab, RloTableSpec.MaxColumns, app))
                return null;

            var table = shell.List.gameObject.AddComponent<RloDataTable>();
            table.scroller = shell.Scroller;
            table.prefab = shell.RowPrefab.AddComponent<RloDataCellView>();
            table.allowRowSelection = true;
            table.RowSelected = shell.RowSelected;
            table._view = new RloTableView(shell);
            table._view.Changed = filter => RloUiClone.Safe(() => table.Reshow(filter));
            table.data = table._shown;
            return table;
        }

        public override void Start()
        {
            base.Start();
            _started = true;
            if (scroller != null) scroller.ReloadData();
        }

        public override float GetCellViewSize(EnhancedScroller scroller, int dataIndex) => 100f;

        protected override string GetDataId(RloTableRow model) => model != null ? model.Id : string.Empty;

        public void Show(RloTableSpec spec, List<RloTableRow> rows, string? selectedId)
        {
            if (_view == null) return;
            bool same = ReferenceEquals(spec, Spec) && ReferenceEquals(rows, _source);
            if (!same) _layout++;
            _source = rows;
            _view.Begin(spec, rows);
            _view.Apply();
            Fill();
            SelectRow(null!, selectedId!);
            int jump = _jump ? Place(selectedId) : -1;
            _jump = false;
            Reload(jump, same);
        }

        public void ClearSelection() => SelectRow(null!, null!);

        private void Fill()
        {
            if (_view == null || _source == null) return;
            RloTableModel model = _view.Model;
            RloTableSpec? spec = model.Spec;
            if (spec == null) return;
            _shown.Clear();
            for (int i = 0; i < model.Count; i++)
                _shown.Add(_source[model.RowAt(i)]);

            int rows = model.Count - model.Pinned;
            if (rows == 0)
            {
                if (!string.IsNullOrEmpty(spec.EmptyText) && (model.Pinned == 0 || model.Rows > model.Pinned))
                {
                    _empty.Reset("table:empty");
                    _empty.Info = true;
                    _empty.Text[0] = spec.EmptyText;
                    _shown.Add(_empty);
                }
                return;
            }
            if (!spec.HasTotals) return;

            _total.Reset("table:total");
            int label = 0;
            while (label < spec.Count - 1 && spec.Columns[label].Sums) label++;
            _total.Text[label] = "<b>รวม</b>";
            for (int c = 0; c < spec.Count; c++)
            {
                if (spec.Columns[c].Sums)
                    _total.Text[c] = "<b>" + Money(model.Total(c)) + "</b>";
            }
            _shown.Add(_total);
        }

        private int Place(string? id)
        {
            for (int i = 0; id != null && i < _shown.Count; i++)
                if (_shown[i].Id == id) return i;
            return -1;
        }

        private void Reload(int jumpTo, bool keepPlace)
        {
            if (!_started || scroller == null) return;
            float at = keepPlace ? scroller.ScrollPosition : 0f;
            scroller.ReloadData();
            if (jumpTo >= 0) scroller.JumpToDataIndex(jumpTo, 0.5f, 0.5f);
            else if (keepPlace) scroller.SetScrollPositionImmediately(at);
        }

        private void Reshow(bool filter)
        {
            if (_source == null || _view == null) return;
            string? was = GetSelectedRowDataId();
            int selected = -1;
            for (int r = 0; was != null && r < _source.Count; r++)
            {
                if (_source[r].Id == was) { selected = r; break; }
            }
            Fill();
            int keep = _view.Model.Keep(selected);
            if (keep == selected)
            {
                Reload(Place(was), false);
                if (filter) Filtered?.Invoke();
                return;
            }
            SelectRow(null!, null!);
            Reload(-1, false);
            if (keep >= 0 && _source[keep].Pick)
            {
                _jump = true;
                onRowSelected.Invoke(_source[keep]);
                _jump = false;
            }
            else
            {
                SelectionLost?.Invoke();
            }
        }
    }

    public sealed class RloDataCellView : BaTableCellView<RloTableRow>
    {
        private readonly TMP_Text?[] _cells = new TMP_Text?[RloTableSpec.MaxColumns];
        private readonly LayoutElement?[] _widths = new LayoutElement?[RloTableSpec.MaxColumns];
        private int _count;
        private RloDataTable? _table;
        private RloTableRow? _row;
        private bool _bound;
        private int _laidOut = -1;

        protected override void Awake()
        {
            Bind();
            base.Awake();
        }

        private void Bind()
        {
            if (_bound) return;
            _bound = true;
            Transform? background = transform.Find("Background");
            backgroundImage = background != null ? background.GetComponent<Image>() : null;
            for (_count = 0; _count < RloTableSpec.MaxColumns; _count++)
            {
                Transform? cell = transform.Find("Cell" + _count);
                if (cell == null) break;
                _cells[_count] = cell.GetComponent<TMP_Text>();
                _widths[_count] = cell.GetComponent<LayoutElement>();
            }
        }

        public override void SetData(RloTableRow row)
        {
            try
            {
                if (!gameObject.activeSelf) gameObject.SetActive(true);
                Bind();
                if (_table == null)
                {
                    _table = GetComponentInParent<RloDataTable>();
                    if (_table != null) selectedBackgroundColor = _table.RowSelected;
                }
                _row = row;
                RloTableSpec? spec = _table != null ? _table.Spec : null;
                int shown = row.Info || spec == null ? 1 : Mathf.Min(spec.Count, _count);
                int stamp = (_table != null ? _table.Layout : 0) * 2 + (row.Info ? 1 : 0);
                if (stamp != _laidOut)
                {
                    _laidOut = stamp;
                    LayOut(spec, shown, row.Info);
                }
                for (int i = 0; i < shown; i++)
                {
                    if (_cells[i] != null) _cells[i]!.text = row.TextAt(i) ?? string.Empty;
                }
                Look(false);
            }
            catch { }
        }

        private void LayOut(RloTableSpec? spec, int shown, bool info)
        {
            for (int i = 0; i < _count; i++)
            {
                bool used = i < shown;
                GameObject? cell = _cells[i] != null ? _cells[i]!.gameObject : null;
                if (cell == null) continue;
                if (cell.activeSelf != used) cell.SetActive(used);
                if (!used || _widths[i] == null) continue;
                RloTableColumn? column = info || spec == null ? null : spec.Columns[i];
                bool flexible = column == null || column.Flexible;
                float width = column != null ? column.Width : 400f;
                _widths[i]!.minWidth = flexible ? 120f : width;
                _widths[i]!.preferredWidth = width;
                _widths[i]!.flexibleWidth = flexible ? 1f : 0f;
                _cells[i]!.alignment = column != null && column.Right ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
            }
        }

        public override void ResetVisuals() => Look(false);

        public override void VisualizeSelected(bool selected)
        {
            try
            {
                if (_row == null || !_row.Pick || backgroundImage == null)
                {
                    Look(false);
                    return;
                }
                base.VisualizeSelected(selected);
                Look(selected);
            }
            catch { }
        }

        private void Look(bool selected)
        {
            if (_row == null) return;
            if (backgroundImage != null && _row.Info)
            {
                Color clear = defaultBackgroundColor;
                clear.a = 0f;
                backgroundImage.color = clear;
            }
            else if (backgroundImage != null && !selected)
            {
                backgroundImage.color = defaultBackgroundColor;
            }
            var references = InstanceBehavior<GlobalReferences>.Instance;
            if (references == null) return;

            Color plain = selected ? (Color)references.colors.midnight : (Color)references.colors.white;
            for (int i = 0; i < _count; i++)
            {
                if (_cells[i] == null) continue;
                switch ((RloCellTone)_row.ToneAt(i))
                {
                    case RloCellTone.Red: _cells[i]!.color = references.colors.red; break;
                    case RloCellTone.Yellow: _cells[i]!.color = selected ? references.colors.orange : references.colors.yellow; break;
                    case RloCellTone.Green: _cells[i]!.color = references.colors.green; break;
                    default: _cells[i]!.color = plain; break;
                }
            }
        }
    }
}
