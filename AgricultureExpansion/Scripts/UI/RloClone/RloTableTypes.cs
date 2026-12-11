#nullable enable
using System;
using System.Collections.Generic;

namespace AgricultureExpansion.UI.RloClone
{
    public enum RloCellTone : byte
    {
        Plain = 0,
        Yellow = 1,
        Red = 2,
        Green = 3
    }

    public enum RloTableSort
    {
        None,
        Text,
        Number,
        Money,
        Date,
        Custom
    }

    public sealed class RloTableColumn
    {
        public string Title = string.Empty;
        public float Width;
        public bool Flexible;
        public RloTableSort Sort;
        public bool Sums;
        public bool Right;
    }

    public sealed class RloTableFilter
    {
        public string AllLabel = string.Empty;
        public string[]? KindLabels;
        public readonly List<string> Names = new(16);
        public int Chosen = -1;
        public string? ChosenName;

        public bool OwnNames => KindLabels == null;
        public int Kinds => KindLabels != null ? KindLabels.Length : Names.Count;
    }

    public sealed class RloTableSpec
    {
        public const int MaxColumns = 9;
        public const int MaxFilters = 2;

        public readonly string App, Tab;
        public readonly RloTableColumn[] Columns = new RloTableColumn[MaxColumns];
        public readonly RloTableFilter[] Filters = new RloTableFilter[MaxFilters];
        public int Count, FilterCount;
        public int FirstColumn = -1;
        public bool FirstAscending = true;
        public string? EmptyText;

        public int SortColumn = -1;
        public bool Ascending = true;
        public bool Touched;

        public RloTableSpec(string app, string tab)
        {
            App = app;
            Tab = tab;
        }

        public RloTableSpec Column(string title, float width, RloTableSort sort = RloTableSort.None, bool flexible = false, bool sums = false, bool right = false)
        {
            if (Count < MaxColumns)
            {
                Columns[Count++] = new RloTableColumn { Title = title, Width = width, Sort = sort, Flexible = flexible, Sums = sums, Right = right };
            }
            return this;
        }

        public RloTableSpec Filter(string allLabel, string[]? kindLabels = null)
        {
            if (FilterCount < MaxFilters)
            {
                Filters[FilterCount++] = new RloTableFilter { AllLabel = allLabel, KindLabels = kindLabels };
            }
            return this;
        }

        public RloTableSpec Order(int column, bool ascending)
        {
            FirstColumn = column;
            FirstAscending = ascending;
            return this;
        }

        public RloTableSpec Empty(string emptyText)
        {
            EmptyText = emptyText;
            return this;
        }

        public int Sortable
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Count; i++)
                    if (Columns[i].Sort != RloTableSort.None) n++;
                return n;
            }
        }

        public bool HasTotals
        {
            get
            {
                for (int i = 0; i < Count; i++)
                    if (Columns[i].Sums) return true;
                return false;
            }
        }

        public int OrderColumn => Touched ? SortColumn : FirstColumn;
        public bool OrderAscending => Touched ? Ascending : FirstAscending;

        public bool Click(int column)
        {
            if (column < 0 || column >= Count || Columns[column].Sort == RloTableSort.None) return false;
            bool same = OrderColumn == column;
            Ascending = same ? !OrderAscending : true;
            SortColumn = column;
            Touched = true;
            return true;
        }
    }

    public sealed class RloTableRow
    {
        public string Id = string.Empty;
        private string?[]? _text;
        private double[]? _key;
        private byte[]? _tones;
        public int Kind = -1, Kind2 = -1;
        public bool Info;
        public bool Pick;
        public bool Pinned;
        public bool NoTotal;
        public int Index;

        public string?[] Text => _text ??= new string?[RloTableSpec.MaxColumns];

        public double[] Key
        {
            get
            {
                if (_key == null)
                {
                    _key = new double[RloTableSpec.MaxColumns];
                    for (int i = 0; i < _key.Length; i++) _key[i] = double.NaN;
                }
                return _key;
            }
        }

        public byte[] Tones => _tones ??= new byte[RloTableSpec.MaxColumns];

        public string? TextAt(int column) => _text != null ? _text[column] : null;
        public double KeyAt(int column) => _key != null ? _key[column] : double.NaN;
        public byte ToneAt(int column) => _tones != null ? _tones[column] : (byte)RloCellTone.Plain;

        public RloTableRow Reset(string id)
        {
            Id = id;
            for (int i = 0; i < RloTableSpec.MaxColumns; i++)
            {
                if (_text != null) _text[i] = null;
                if (_key != null) _key[i] = double.NaN;
                if (_tones != null) _tones[i] = (byte)RloCellTone.Plain;
            }
            Kind = Kind2 = -1;
            Info = Pick = Pinned = NoTotal = false;
            Index = 0;
            return this;
        }

        public void Set(int column, string? words, RloCellTone tone = RloCellTone.Plain)
        {
            Text[column] = words;
            if (_key != null) _key[column] = double.NaN;
            if (_tones != null || tone != RloCellTone.Plain) Tones[column] = (byte)tone;
        }

        public void Set(int column, string? words, double key, RloCellTone tone = RloCellTone.Plain)
        {
            Text[column] = words;
            Key[column] = key;
            if (_tones != null || tone != RloCellTone.Plain) Tones[column] = (byte)tone;
        }
    }

    public sealed class RloTableModel
    {
        private const int Small = 12;

        private RloTableSpec? _spec;
        private int _rows;
        private readonly double[]?[] _keys = new double[RloTableSpec.MaxColumns][];
        private readonly string?[]?[] _texts = new string?[RloTableSpec.MaxColumns][];
        private readonly int[]?[] _kinds = new int[RloTableSpec.MaxFilters][];
        private readonly int[]?[] _counts = new int[RloTableSpec.MaxFilters][];
        private bool[] _pinned = Array.Empty<bool>(), _left = Array.Empty<bool>();
        private int[] _order = Array.Empty<int>(), _scratch = Array.Empty<int>();
        private readonly double[] _totals = new double[RloTableSpec.MaxColumns];
        private int _shown, _pinnedShown;

        private double[]? _k;
        private string?[]? _t;
        private int _direction;
        private bool _byText;

        public RloTableSpec? Spec => _spec;
        public int Rows => _rows;
        public int Count => _shown;
        public int Pinned => _pinnedShown;
        public int RowAt(int place) => _order[place];
        public double Total(int column) => _totals[column];

        public void Begin(RloTableSpec spec, List<RloTableRow> rows)
        {
            _spec = spec;
            _rows = rows.Count;
            for (int c = 0; c < spec.Count; c++)
            {
                if (spec.Columns[c].Sort == RloTableSort.None && !spec.Columns[c].Sums) continue;
                _keys[c] = Room(_keys[c], _rows);
                _texts[c] = Room(_texts[c], _rows);
                var keys = _keys[c]!;
                var texts = _texts[c]!;
                for (int r = 0; r < _rows; r++)
                {
                    keys[r] = double.NaN;
                    texts[r] = null;
                }
            }
            for (int g = 0; g < spec.FilterCount; g++)
            {
                _kinds[g] = Room(_kinds[g], _rows);
                var kinds = _kinds[g]!;
                for (int r = 0; r < _rows; r++) kinds[r] = -1;
            }
            _pinned = Room(_pinned, _rows);
            _left = Room(_left, _rows);
            for (int r = 0; r < _rows; r++)
            {
                _pinned[r] = false;
                _left[r] = false;
            }
            _order = Room(_order, _rows);
            _scratch = Room(_scratch, _rows);
            _shown = _pinnedShown = 0;

            bool ordered = spec.Sortable > 0 || spec.FilterCount > 0;
            for (int r = 0; r < rows.Count; r++)
            {
                RloTableRow row = rows[r];
                if (ordered && (row.Info || row.Pinned))
                {
                    _pinned[r] = true;
                    continue;
                }
                for (int c = 0; c < spec.Count; c++)
                {
                    if (spec.Columns[c].Sort != RloTableSort.None || spec.Columns[c].Sums)
                    {
                        _keys[c]![r] = row.KeyAt(c);
                        _texts[c]![r] = row.TextAt(c);
                    }
                }
                if (spec.FilterCount > 0) _kinds[0]![r] = row.Kind;
                if (spec.FilterCount > 1) _kinds[1]![r] = row.Kind2;
                if (row.NoTotal) _left[r] = true;
            }
        }

        private static T[] Room<T>(T[]? array, int rows)
        {
            if (array != null && array.Length >= rows) return array;
            return new T[Math.Max(rows, array != null ? array.Length * 2 : 16)];
        }

        public int KindCount(int filter, int kind)
        {
            if (_spec == null || filter < 0 || filter >= _spec.FilterCount) return 0;
            var counts = _counts[filter];
            return counts != null && kind >= 0 && kind < counts.Length ? counts[kind] : 0;
        }

        public int KindsHeld(int filter)
        {
            if (_spec == null || filter < 0 || filter >= _spec.FilterCount) return 0;
            var counts = _counts[filter];
            if (counts == null) return 0;
            int held = 0;
            int kinds = Math.Min(counts.Length, _spec.Filters[filter].Kinds);
            for (int k = 0; k < kinds; k++)
                if (counts[k] > 0) held++;
            return held;
        }

        public void Apply()
        {
            if (_spec == null) return;
            RloTableSpec spec = _spec;
            for (int g = 0; g < spec.FilterCount; g++)
            {
                RloTableFilter filter = spec.Filters[g];
                int kinds = filter.Kinds;
                _counts[g] = Room(_counts[g], kinds);
                var counts = _counts[g]!;
                for (int k = 0; k < counts.Length; k++) counts[k] = 0;
                var of = _kinds[g]!;
                for (int r = 0; r < _rows; r++)
                {
                    if (!_pinned[r] && of[r] >= 0 && of[r] < kinds)
                        counts[of[r]]++;
                }
                if (filter.OwnNames && filter.ChosenName != null)
                {
                    filter.Chosen = filter.Names.IndexOf(filter.ChosenName);
                    if (filter.Chosen < 0) filter.ChosenName = null;
                }
                if (filter.Chosen >= kinds || (filter.Chosen >= 0 && counts[filter.Chosen] == 0) || KindsHeld(g) < 2)
                {
                    filter.Chosen = -1;
                    filter.ChosenName = null;
                }
            }

            int n = 0;
            for (int r = 0; r < _rows; r++)
                if (_pinned[r]) _order[n++] = r;
            _pinnedShown = n;

            for (int r = 0; r < _rows; r++)
            {
                if (_pinned[r]) continue;
                bool passes = true;
                for (int g = 0; g < spec.FilterCount && passes; g++)
                {
                    int chosen = spec.Filters[g].Chosen;
                    passes = chosen < 0 || _kinds[g]![r] == chosen;
                }
                if (passes) _order[n++] = r;
            }
            _shown = n;

            int column = spec.OrderColumn;
            if (column >= 0 && column < spec.Count && spec.Columns[column].Sort != RloTableSort.None && _shown - _pinnedShown > 1)
            {
                _byText = spec.Columns[column].Sort == RloTableSort.Text;
                _k = _keys[column];
                _t = _texts[column];
                _direction = spec.OrderAscending ? 1 : -1;
                Sort(_pinnedShown, _shown);
                _k = null;
                _t = null;
            }

            for (int c = 0; c < spec.Count; c++)
            {
                double sum = 0;
                if (spec.Columns[c].Sums && _keys[c] != null)
                {
                    var keys = _keys[c]!;
                    for (int i = _pinnedShown; i < _shown; i++)
                    {
                        double v = keys[_order[i]];
                        if (!double.IsNaN(v) && !_left[_order[i]]) sum += v;
                    }
                }
                _totals[c] = sum;
            }
        }

        public bool SortBy(int column)
        {
            if (_spec == null || !_spec.Click(column)) return false;
            Apply();
            return true;
        }

        public void Choose(int filter, int kind)
        {
            if (_spec == null || filter < 0 || filter >= _spec.FilterCount) return;
            RloTableFilter f = _spec.Filters[filter];
            f.Chosen = kind >= 0 && kind < f.Kinds ? kind : -1;
            f.ChosenName = f.OwnNames && f.Chosen >= 0 ? f.Names[f.Chosen] : null;
            Apply();
        }

        public int PlaceOf(int row)
        {
            for (int i = 0; i < _shown; i++)
                if (_order[i] == row) return i;
            return -1;
        }

        public int Keep(int selectedRow)
        {
            if (selectedRow < 0) return -1;
            if (PlaceOf(selectedRow) >= 0) return selectedRow;
            return _shown > _pinnedShown ? _order[_pinnedShown] : -1;
        }

        private void Sort(int from, int to)
        {
            int[] a = _order, b = _scratch;
            for (int lo = from; lo < to; lo += Small)
            {
                int hi = Math.Min(lo + Small, to);
                for (int i = lo + 1; i < hi; i++)
                {
                    int row = a[i];
                    int j = i - 1;
                    while (j >= lo && Compare(a[j], row) > 0)
                    {
                        a[j + 1] = a[j];
                        j--;
                    }
                    a[j + 1] = row;
                }
            }
            for (int width = Small; width < to - from; width *= 2)
            {
                for (int lo = from; lo < to; lo += 2 * width)
                {
                    int mid = Math.Min(lo + width, to), hi = Math.Min(lo + 2 * width, to);
                    int i = lo, j = mid, k = lo;
                    while (i < mid && j < hi)
                        b[k++] = Compare(a[j], a[i]) < 0 ? a[j++] : a[i++];
                    while (i < mid) b[k++] = a[i++];
                    while (j < hi) b[k++] = a[j++];
                }
                int[] swap = a; a = b; b = swap;
            }
            if (a != _order) Array.Copy(a, from, _order, from, to - from);
        }

        private int Compare(int x, int y)
        {
            if (!_byText && _k != null)
            {
                double a = _k[x], b = _k[y];
                bool noA = double.IsNaN(a), noB = double.IsNaN(b);
                if (!noA && !noB) return a < b ? -_direction : a > b ? _direction : 0;
                if (noA != noB) return noA ? 1 : -1;
            }
            string? s = _t != null ? _t[x] : null;
            string? t = _t != null ? _t[y] : null;
            bool noS = string.IsNullOrEmpty(s), noT = string.IsNullOrEmpty(t);
            if (noS || noT) return noS == noT ? 0 : noS ? 1 : -1;
            int c = string.Compare(s, t, StringComparison.OrdinalIgnoreCase);
            return c < 0 ? -_direction : c > 0 ? _direction : 0;
        }
    }
}
