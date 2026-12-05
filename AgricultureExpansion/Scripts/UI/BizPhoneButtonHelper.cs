#nullable enable
using System;
using System.Linq;
using AgricultureExpansion.Utilities;
using Localizor.LanguageChangeEvent;
using TMPro;
using UI.Smartphone;
using UnityEngine;
using UnityEngine.UI;

namespace AgricultureExpansion.UI
{
    /// <summary>
    /// Attaches a mod app icon button to BOTH:
    /// 1. SmartphoneUI (HUD BizPhone grid) via SmartphoneAppButton
    /// 2. FullMenu (Top App Bar when BizPhone is open full-screen) via FullMenuAppButton
    /// Works identically in Vanilla and alongside RLO without modifying RLO private state.
    /// </summary>
    public static class BizPhoneButtonHelper
    {
        public static bool TryAttachHudPhoneButton(
            string objectName,
            string labelText,
            Sprite? iconSprite,
            Action onClick,
            out GameObject? createdGo,
            out SmartphoneAppButton? appButton,
            out TMP_Text? labelComp)
        {
            createdGo = null;
            appButton = null;
            labelComp = null;

            try
            {
                var smartphone = UnityEngine.Object.FindObjectOfType<SmartphoneUI>(true);
                if (smartphone == null || smartphone.appButtons == null || smartphone.appButtons.Count == 0)
                    return false;

                if (!smartphone.appButtons.TryGetValue(AppName.BizMan, out var templateBtn) || templateBtn == null)
                    templateBtn = smartphone.appButtons.Values.FirstOrDefault(b => b != null);

                if (templateBtn == null || templateBtn.transform.parent == null)
                    return false;

                var existing = templateBtn.transform.parent.Find(objectName);
                if (existing != null)
                    UnityEngine.Object.Destroy(existing.gameObject);

                var cloned = UnityEngine.Object.Instantiate(templateBtn.gameObject, templateBtn.transform.parent, false);
                cloned.name = objectName;
                cloned.SetActive(true);

                ConfigureClonedButton(cloned, labelText, iconSprite, onClick, out labelComp);

                createdGo = cloned;
                appButton = cloned.GetComponent<SmartphoneAppButton>();
                return true;
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Failed to attach HUD BizPhone button '{objectName}': {ex.Message}");
                return false;
            }
        }

        public static bool TryAttachFullMenuTopBarButton(
            string objectName,
            string labelText,
            Sprite? iconSprite,
            Action onClick,
            out GameObject? createdGo,
            out FullMenuAppButton? menuAppButton,
            out TMP_Text? labelComp,
            bool closeFullMenuOnClick = true)
        {
            createdGo = null;
            menuAppButton = null;
            labelComp = null;

            try
            {
                var fullMenu = UnityEngine.Object.FindObjectOfType<FullMenu>(true);
                if (fullMenu == null)
                    return false;

                var buttons = fullMenu.GetComponentsInChildren<FullMenuAppButton>(true);
                var templateBtn = buttons.FirstOrDefault(b =>
                    b != null &&
                    b.gameObject.activeSelf &&
                    b.transform.parent != null &&
                    Enum.TryParse(b.gameObject.name, out AppName _))
                    ?? buttons.FirstOrDefault(b => b != null && b.gameObject.activeSelf && b.transform.parent != null);

                if (templateBtn == null || templateBtn.transform.parent == null)
                    return false;

                Transform parentRow = templateBtn.transform.parent;
                var existing = parentRow.Find(objectName);
                if (existing != null)
                    UnityEngine.Object.Destroy(existing.gameObject);

                var cloned = UnityEngine.Object.Instantiate(templateBtn.gameObject, parentRow, false);
                cloned.name = objectName;
                cloned.SetActive(true);

                menuAppButton = cloned.GetComponent<FullMenuAppButton>();
                try { menuAppButton?.HideSelectedIcon(); } catch { }

                ConfigureClonedButton(cloned, labelText, iconSprite, () =>
                {
                    if (closeFullMenuOnClick)
                    {
                        try
                        {
                            if (FullMenu.IsOpen)
                                fullMenu.Toggle(false);
                        }
                        catch { }
                    }
                    onClick();
                }, out labelComp);

                if (parentRow is RectTransform rt)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rt);

                createdGo = cloned;
                ModLogger.Info($"Attached '{labelText}' ({objectName}) to FullMenu top app bar.");
                return true;
            }
            catch (Exception ex)
            {
                ModLogger.Warn($"Failed to attach FullMenu top bar button '{objectName}': {ex.Message}");
                return false;
            }
        }

        private static void ConfigureClonedButton(
            GameObject cloned,
            string labelText,
            Sprite? iconSprite,
            Action onClick,
            out TMP_Text? labelComp)
        {
            foreach (var loc in cloned.GetComponentsInChildren<TextLocalizationComponent>(true))
                loc.enabled = false;

            labelComp = cloned.GetComponentInChildren<TMP_Text>(true);
            if (labelComp != null)
                labelComp.text = labelText;

            var btn = cloned.GetComponent<Button>() ?? cloned.GetComponentInChildren<Button>(true);
            if (btn != null)
            {
                btn.onClick = new Button.ButtonClickedEvent();
                btn.onClick.AddListener(() => onClick());
            }

            if (iconSprite != null)
            {
                // Avoid overwriting SelectedIcon (white active dot), Outline, or Badge images!
                static bool IsAuxImage(Image img)
                {
                    string n = img.gameObject.name;
                    return n.IndexOf("selected", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           n.IndexOf("badge", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           n.IndexOf("outline", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           n.IndexOf("dot", StringComparison.OrdinalIgnoreCase) >= 0;
                }

                Image? targetImg = btn != null ? btn.targetGraphic as Image : null;
                if (targetImg == null || IsAuxImage(targetImg))
                {
                    targetImg = cloned.GetComponentsInChildren<Image>(true)
                        .Where(img => img != null && !IsAuxImage(img))
                        .OrderByDescending(img => img.rectTransform != null ? img.rectTransform.rect.width * img.rectTransform.rect.height : 0f)
                        .FirstOrDefault();
                }

                if (targetImg != null)
                {
                    targetImg.sprite = iconSprite;
                    targetImg.type = Image.Type.Simple;
                    targetImg.preserveAspect = true;
                    targetImg.color = Color.white;
                }
            }
        }
    }
}
