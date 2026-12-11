#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace AgricultureExpansion.UI.RloClone
{
    /// <summary>
    /// Exact filter dropdown cloned from MyEmployees' MassActionDropdown (RLO Core/GameUi/FilterDrop.cs).
    /// </summary>
    public sealed class RloFilterDrop
    {
        private const float Width = 640f, Height = 80f, Gap = 20f;
        private static readonly Vector2 First = new(-127.5f, -134f);

        private readonly global::UI.Elements.Dropdown _dropdown;
        private readonly List<string> _given = new(16);
        private Action<int>? _picked;

        public GameObject? Object => _dropdown != null ? _dropdown.gameObject : null;

        private RloFilterDrop(global::UI.Elements.Dropdown dropdown)
        {
            _dropdown = dropdown;
            dropdown.onOptionSelected.AddListener(option => RloUiClone.Safe(() => _picked?.Invoke(option)));
        }

        public static bool Is(GameObject? candidate) =>
            candidate != null && candidate.GetComponent<global::UI.Elements.Dropdown>() != null;

        public static RloFilterDrop? Make(GameObject? template, Transform? parent, int place, string name)
        {
            if (template == null || parent == null) return null;
            GameObject copy = UnityEngine.Object.Instantiate(template, parent, false);
            copy.name = name;
            var dropdown = copy.GetComponent<global::UI.Elements.Dropdown>();
            if (dropdown == null)
            {
                UnityEngine.Object.Destroy(copy);
                return null;
            }
            var rect = (RectTransform)copy.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.sizeDelta = new Vector2(Width, Height);
            rect.anchoredPosition = new Vector2(First.x - place * (Width + Gap), First.y);
            RloUiClone.Visible(copy.GetComponent<CanvasGroup>());
            copy.SetActive(true);
            return new RloFilterDrop(dropdown);
        }

        public void Set(List<string> options, int chosen, Action<int> picked)
        {
            _picked = picked;
            bool same = options.Count == _given.Count && _dropdown.SelectedOptionIndex == chosen;
            for (int i = 0; same && i < options.Count; i++)
                same = options[i] == _given[i];
            if (same) return;

            _given.Clear();
            _given.AddRange(options);
            _dropdown.SetOptions(_given, false, chosen);
        }

        public void Show(bool shown)
        {
            GameObject o = _dropdown.gameObject;
            if (o.activeSelf == shown) return;
            if (!shown && global::UI.Elements.Dropdown.currentDropdown == _dropdown)
                _dropdown.HideOptions();
            o.SetActive(shown);
        }
    }
}
