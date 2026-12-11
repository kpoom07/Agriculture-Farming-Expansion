#nullable enable
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AgricultureExpansion.UI.RloClone
{
    /// <summary>Exact button flow layout ported from Real Life Overhaul (Core/GameUi/ButtonFlow.cs).</summary>
    public sealed class RloButtonFlow : LayoutGroup
    {
        private const string CopyMark = " (more)";

        private struct Shown
        {
            public RectTransform Button;
            public int Kind;
            public string Key;
        }

        private readonly List<Shown> _shown = new(4);
        private readonly List<GameObject> _copies = new(2);
        private readonly List<RectTransform> _order = new(4);
        private float[] _needs = new float[4], _x = new float[4], _w = new float[4];
        private int[] _line = new int[4];
        private int _originals, _lines;

        public void Begin()
        {
            for (int i = 0; i < _copies.Count; i++)
            {
                GameObject copy = _copies[i];
                if (copy != null && copy.transform.parent == transform)
                {
                    copy.SetActive(false);
                    copy.transform.SetParent(null, false);
                    Destroy(copy);
                }
            }
            _copies.Clear();
            _shown.Clear();
            _originals = transform.childCount;
            for (int i = 0; i < _originals; i++)
            {
                transform.GetChild(i).gameObject.SetActive(false);
            }
            SetDirty();
        }

        public Transform? Take(int kind, string key)
        {
            for (int i = 0; i < _shown.Count; i++)
            {
                if (_shown[i].Kind == kind && _shown[i].Key == key && _shown[i].Button != null)
                    return _shown[i].Button;
            }
            int originals = _originals > 0 && _originals <= transform.childCount ? _originals : transform.childCount - _copies.Count;
            if (originals <= 0) return null;

            var own = (RectTransform)transform.GetChild(Mathf.Clamp(kind, 0, originals - 1));
            bool used = false;
            for (int i = 0; i < _shown.Count && !used; i++)
            {
                used = _shown[i].Button == own;
            }
            RectTransform button = own;
            if (used)
            {
                GameObject copy = Instantiate(own.gameObject, transform, false);
                copy.name = own.name + CopyMark;
                for (int i = 0; i < copy.transform.childCount; i++)
                    copy.transform.GetChild(i).localScale = Vector3.one;
                _copies.Add(copy);
                button = (RectTransform)copy.transform;
            }
            _shown.Add(new Shown { Button = button, Kind = kind, Key = key });
            SetDirty();
            return button;
        }

        public override void CalculateLayoutInputHorizontal()
        {
            try
            {
                base.CalculateLayoutInputHorizontal();
                Order();
                SetLayoutInputForAxis(0f, 0f, 1f, 0);
            }
            catch { }
        }

        public override void CalculateLayoutInputVertical()
        {
            try
            {
                Place();
                float height = RloButtonRules.RowHeight(_lines);
                SetLayoutInputForAxis(height, height, -1f, 1);
            }
            catch { }
        }

        public override void SetLayoutHorizontal()
        {
            try
            {
                Place();
                for (int i = 0; i < _order.Count; i++)
                    SetChildAlongAxis(_order[i], 0, _x[i], _w[i]);
            }
            catch { }
        }

        public override void SetLayoutVertical()
        {
            try
            {
                float height = rectTransform.rect.height;
                for (int i = 0; i < _order.Count; i++)
                    SetChildAlongAxis(_order[i], 1, RloButtonRules.Top(height, _lines, _line[i]), RloButtonRules.Height);
            }
            catch { }
        }

        private void Order()
        {
            _order.Clear();
            for (int i = 0; i < _shown.Count; i++)
            {
                RectTransform button = _shown[i].Button;
                if (button != null && rectChildren.Contains(button) && !_order.Contains(button))
                    _order.Add(button);
            }
            for (int i = 0; i < rectChildren.Count; i++)
            {
                if (!_order.Contains(rectChildren[i]))
                    _order.Add(rectChildren[i]);
            }
            if (_needs.Length < _order.Count)
            {
                int size = _order.Count * 2;
                _needs = new float[size];
                _x = new float[size];
                _w = new float[size];
                _line = new int[size];
            }
            for (int i = 0; i < _order.Count; i++)
            {
                var words = _order[i].GetComponentInChildren<TMP_Text>(true);
                _needs[i] = RloButtonRules.Need(words != null && !string.IsNullOrEmpty(words.text) ? words.preferredWidth : 0f);
            }
        }

        private void Place()
        {
            _lines = RloButtonRules.Place(rectTransform.rect.width - padding.horizontal, _needs, _order.Count, _line, _x, _w);
            for (int i = 0; i < _order.Count; i++)
                _x[i] += padding.left;
        }
    }
}
