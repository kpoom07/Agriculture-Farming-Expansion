#nullable enable
using System;
using System.Collections.Generic;
using AgricultureExpansion.Utilities;
using Localizor.LanguageChangeEvent;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AgricultureExpansion.UI.RloClone
{
    /// <summary>
    /// Exact runtime cloning helpers ported from Real Life Overhaul (Core/GameUi/UiClone.cs).
    /// Clones Big Ambitions' live UI objects while asleep, strips game-specific MonoBehaviours,
    /// and rewires buttons and text safely.
    /// </summary>
    public static class RloUiClone
    {
        public static Transform Dormant(Transform parent, string name)
        {
            var holder = new GameObject(name, typeof(RectTransform));
            holder.SetActive(false);
            holder.transform.SetParent(parent, false);
            return holder.transform;
        }

        public static GameObject? Asleep(GameObject? original, Transform? dormant, string name)
        {
            if (original == null || dormant == null)
            {
                ModLogger.Warn($"RloClone: nothing to copy for '{name}'");
                return null;
            }
            GameObject copy = UnityEngine.Object.Instantiate(original, dormant, false);
            copy.name = name;
            if (!copy.CompareTag("Untagged"))
            {
                copy.tag = "Untagged";
            }
            return copy;
        }

        public static void StripGameScripts(GameObject? copy, Func<MonoBehaviour, bool>? keep)
        {
            if (copy == null) return;
            var all = new List<MonoBehaviour>(64);
            copy.GetComponentsInChildren(true, all);
            var gameAssembly = typeof(SmartphoneUI).Assembly;
            all.RemoveAll(m => m == null || m.GetType().Assembly != gameAssembly || (keep != null && keep(m)));
            for (int pass = 0; pass < 4 && all.Count > 0; pass++)
            {
                for (int i = all.Count - 1; i >= 0; i--)
                {
                    MonoBehaviour script = all[i];
                    if (script == null)
                    {
                        all.RemoveAt(i);
                    }
                    else if (pass == 3 || !Needed(script, all))
                    {
                        UnityEngine.Object.DestroyImmediate(script);
                        all.RemoveAt(i);
                    }
                }
            }
        }

        private static bool Needed(MonoBehaviour script, List<MonoBehaviour> others)
        {
            Type type = script.GetType();
            for (int i = 0; i < others.Count; i++)
            {
                MonoBehaviour other = others[i];
                if (other == null || other == script || other.gameObject != script.gameObject)
                    continue;
                object[] needs = other.GetType().GetCustomAttributes(typeof(RequireComponent), true);
                for (int n = 0; n < needs.Length; n++)
                {
                    var need = (RequireComponent)needs[n];
                    if (Is(need.m_Type0, type) || Is(need.m_Type1, type) || Is(need.m_Type2, type))
                        return true;
                }
            }
            return false;
        }

        private static bool Is(Type? wanted, Type actual) => wanted != null && wanted.IsAssignableFrom(actual);

        public static void KeepOnly(Transform? parent, params string[] names)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (Array.IndexOf(names, child.name) < 0)
                {
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                }
            }
        }

        public static Transform? Need(Transform? root, string path, string what)
        {
            Transform? found = root != null ? root.Find(path) : null;
            if (found == null)
            {
                ModLogger.Warn($"RloClone: {what}: '{path}' is not in the game's interface");
            }
            return found;
        }

        public static Button? Rewire(Component? under, Action? click)
        {
            Button? button = under != null ? under.GetComponent<Button>() : null;
            if (button == null) return null;
            button.onClick = new Button.ButtonClickedEvent();
            if (click != null)
            {
                button.onClick.AddListener(() => Safe(click));
            }
            return button;
        }

        public static void Safe(Action? action)
        {
            if (action == null) return;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"RloClone click handler error: {ex.Message}");
            }
        }

        public static void Words(Component? text, string? words)
        {
            if (text == null) return;
            string safe = words ?? string.Empty;
            var localised = text.GetComponent<TextLocalizationComponent>();
            if (localised != null)
            {
                localised.Arguments = null;
                localised.Prefix = string.Empty;
                localised.Suffix = string.Empty;
                localised.SetValue(safe, true); // clears Key without disabling component (safe for shared FullMenu.appNameLabel)
            }
            var plain = text.GetComponent<TMP_Text>();
            if (plain != null)
            {
                plain.text = safe;
            }
        }

        public static void Visible(CanvasGroup? group)
        {
            if (group == null) return;
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
        }
    }
}
