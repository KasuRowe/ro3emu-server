using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ro3Emu.ClientHooks
{
    /// <summary>Unity UI controls for the local GM picker, using the open panel's font and canvas layer.</summary>
    internal static class GmItemControls
    {
        internal static RectTransform Rect(Transform parent, string name)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.layer = parent.gameObject.layer;
            var rect = (RectTransform)obj.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            return rect;
        }

        private static RectTransform At(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = Rect(parent, name);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        internal static TMP_Text Label(Transform parent, TMP_FontAsset font, string text, float x, float y, float width, float height, float size)
        {
            var rect = At(parent, "Label", x, y, width, height);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = size;
            label.color = new Color(0.18f, 0.20f, 0.26f);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.richText = false;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        internal static Button Button(Transform parent, TMP_FontAsset font, string text, float x, float y, float width, float height, UnityEngine.Events.UnityAction action)
        {
            var rect = At(parent, "Button", x, y, width, height);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(0.77f, 0.82f, 0.92f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(action);
            var label = Label(rect, font, text, 6, 0, width - 12, height, 17);
            label.alignment = TextAlignmentOptions.Center;
            return button;
        }

        internal static TMP_InputField Input(Transform parent, TMP_FontAsset font, string placeholder, float x, float y, float width, float height)
        {
            var rect = At(parent, "Input", x, y, width, height);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = Color.white;
            var viewport = At(rect, "Viewport", 8, 2, width - 16, height - 4);
            viewport.gameObject.AddComponent<RectMask2D>();
            var text = Label(viewport, font, "", 0, 0, width - 16, height - 4, 18);
            var hint = Label(viewport, font, placeholder, 0, 0, width - 16, height - 4, 18);
            hint.color = new Color(0.48f, 0.50f, 0.54f);
            var input = rect.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = image;
            input.textViewport = viewport;
            input.textComponent = (TextMeshProUGUI)text;
            input.placeholder = hint;
            input.characterLimit = 120;
            return input;
        }

        internal static TMP_Dropdown Dropdown(Transform parent, TMP_FontAsset font, float x, float y, float width, string title)
        {
            var rect = At(parent, "Filter", x, y, width, 36);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = Color.white;
            var caption = Label(rect, font, title, 8, 0, width - 30, 36, 17);
            Label(rect, font, "v", width - 24, 0, 20, 36, 17);
            var dropdown = rect.gameObject.AddComponent<TMP_Dropdown>();
            dropdown.targetGraphic = image;
            dropdown.captionText = caption;
            BuildDropdownTemplate(dropdown, font, width);
            dropdown.AddOptions([title]);
            return dropdown;
        }

        private static void BuildDropdownTemplate(TMP_Dropdown dropdown, TMP_FontAsset font, float width)
        {
            var template = At(dropdown.transform, "Template", 0, 36, width, 224);
            template.gameObject.AddComponent<Image>().color = new Color(0.96f, 0.97f, 0.99f);
            var viewport = At(template, "Viewport", 0, 0, width, 224);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = At(viewport, "Content", 0, 0, width, 32);
            var item = At(content, "Item", 0, 0, width, 32);
            var image = item.gameObject.AddComponent<Image>();
            image.color = Color.white;
            var highlight = At(item, "Selected", 0, 0, width, 32).gameObject.AddComponent<Image>();
            highlight.color = new Color(0.74f, 0.81f, 0.93f);
            highlight.raycastTarget = false;
            var toggle = item.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = image;
            toggle.graphic = highlight;
            var label = Label(item, font, "", 8, 0, width - 16, 32, 17);
            var scroll = template.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            dropdown.template = template;
            dropdown.itemText = label;
            template.gameObject.SetActive(false);
        }
    }
}
