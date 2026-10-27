using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ro3Emu.ClientHooks
{
    public sealed partial class GmItemBrowser
    {
        private RectTransform _overlay, _layout;
        private TMP_Text _status, _pages, _selection;
        private TMP_InputField _search, _quantity;
        private TMP_Dropdown _type, _quality;
        private Button _previous, _next, _add;
        private readonly List<Button> _rows = [];
        private readonly List<TMP_Text[]> _cells = [];
        private List<int> _types = [], _qualities = [];
        private TMP_FontAsset _font;
        private readonly Vector3[] _corners = new Vector3[4];

        private void Build(Transform host)
        {
            _font = host.GetComponentsInChildren<TMP_Text>(true).First(t => t.font != null).font;
            _rows.Clear();
            _cells.Clear();
            _overlay = GmItemControls.Rect(host, "Ro3Emu_GmItems");
            _overlay.gameObject.AddComponent<Image>().color = new Color(0.91f, 0.92f, 0.94f, 1f);
            _overlay.gameObject.AddComponent<RectMask2D>();
            _layout = GmItemControls.Rect(_overlay, "Layout");
            _layout.sizeDelta = new Vector2(900, 580);
            Label(_layout, "Item catalogue", 18, 12, 550, 32, 25);
            MakeButton("Back to commands", 682, 12, 200, 32, () => { _dismissed = true; _overlay.gameObject.SetActive(false); });
            _search = GmItemControls.Input(_layout, _font, "Search by name or ID...", 18, 58, 416, 36);
            _search.onValueChanged.AddListener(_ => ApplyFilters());
            _type = GmItemControls.Dropdown(_layout, _font, 444, 58, 248, "All types");
            _quality = GmItemControls.Dropdown(_layout, _font, 702, 58, 180, "All qualities");
            _type.onValueChanged.AddListener(_ => ApplyFilters());
            _quality.onValueChanged.AddListener(_ => ApplyFilters());
            BuildRows();
            BuildFooter();
            if (_loaded) { PopulateFilters(); ApplyFilters(); }
            else { Render(); _status.text = "Loading items..."; }
        }

        private void BuildRows()
        {
            string[] headings = ["Item ID", "Item name", "Type", "Quality"];
            float[] starts = [10, 128, 540, 730], widths = [110, 400, 180, 120];
            for (int column = 0; column < headings.Length; column++)
                Label(_layout, headings[column], 18 + starts[column], 104, widths[column], 30, 18);
            for (int row = 0; row < GmItemCatalog.PageSize; row++)
            {
                int index = row;
                var button = MakeButton("", 18, 138 + row * 32, 864, 30, () => { _catalog.Select(index); Render(); });
                var cells = new TMP_Text[headings.Length];
                for (int column = 0; column < cells.Length; column++)
                    cells[column] = Label(button.transform, "", starts[column], 0, widths[column], 30, 17);
                _rows.Add(button);
                _cells.Add(cells);
            }
        }

        private void BuildFooter()
        {
            _previous = MakeButton("< Previous", 18, 468, 120, 32, () => { _catalog.MovePage(-1); Render(); });
            _pages = Label(_layout, "", 150, 468, 580, 32, 17);
            _pages.alignment = TextAlignmentOptions.Center;
            _next = MakeButton("Next >", 762, 468, 120, 32, () => { _catalog.MovePage(1); Render(); });
            _status = Label(_layout, "", 18, 503, 864, 28, 16);
            _selection = Label(_layout, "Select an item", 18, 538, 430, 34, 17);
            Label(_layout, "Quantity", 454, 538, 80, 34, 17);
            _quantity = GmItemControls.Input(_layout, _font, "1", 536, 536, 110, 36);
            _quantity.contentType = TMP_InputField.ContentType.IntegerNumber;
            _quantity.characterLimit = 10;
            _quantity.text = "1";
            _quantity.onValueChanged.AddListener(_ => RefreshAddButton());
            _add = MakeButton("Add selected item", 660, 536, 222, 36, AddSelected);
            _add.interactable = false;
        }

        private void PopulateFilters()
        {
            _types = _catalog.Items.Select(item => item.Type).Distinct().OrderBy(id => id).ToList();
            _qualities = _catalog.Items.Select(item => item.Quality).Distinct().OrderBy(id => id).ToList();
            _type.ClearOptions();
            _quality.ClearOptions();
            _type.AddOptions(new[] { "All types" }.Concat(_types.Select(id => _catalog.Items.First(i => i.Type == id).TypeName)).ToList());
            _quality.AddOptions(new[] { "All qualities" }.Concat(_qualities.Select(id => _catalog.Items.First(i => i.Quality == id).QualityName)).ToList());
        }

        private void ApplyFilters()
        {
            if (!_loaded || _type == null || _quality == null) return;
            _catalog.Filter(_search.text, _type.value > 0 ? _types[_type.value - 1] : (int?)null,
                _quality.value > 0 ? _qualities[_quality.value - 1] : (int?)null);
            Render();
        }

        private void ResetFilters()
        {
            _search.SetTextWithoutNotify("");
            _type.SetValueWithoutNotify(0);
            _quality.SetValueWithoutNotify(0);
            _quantity.text = "1";
            ApplyFilters();
        }

        private void Render()
        {
            for (int row = 0; row < _rows.Count; row++)
            {
                int index = _catalog.Page * GmItemCatalog.PageSize + row;
                bool exists = index < _catalog.Filtered.Count;
                _rows[row].gameObject.SetActive(exists);
                if (!exists) continue;
                var item = _catalog.Filtered[index];
                _cells[row][0].text = item.Id.ToString(CultureInfo.InvariantCulture);
                _cells[row][1].text = item.Name;
                _cells[row][2].text = item.TypeName;
                _cells[row][3].text = item.QualityName;
                _rows[row].GetComponent<Image>().color = ReferenceEquals(item, _catalog.Selected)
                    ? new Color(0.68f, 0.78f, 0.95f) : row % 2 == 0 ? Color.white : new Color(0.85f, 0.87f, 0.90f);
            }
            int total = _catalog.Filtered.Count;
            int first = total == 0 ? 0 : _catalog.Page * GmItemCatalog.PageSize + 1;
            int last = Math.Min(total, first + GmItemCatalog.PageSize - 1);
            _pages.text = string.Format(CultureInfo.InvariantCulture, "{0}-{1} of {2} items   |   Page {3} / {4}", first, last, total, _catalog.Page + 1, _catalog.PageCount);
            _previous.interactable = _catalog.Page > 0;
            _next.interactable = _catalog.Page + 1 < _catalog.PageCount;
            _selection.text = _catalog.Selected == null ? "Select an item" : _catalog.Selected.Name + " (" + _catalog.Selected.Id.ToString(CultureInfo.InvariantCulture) + ")";
            _status.text = total == 0 ? "No matching items. Clear the search or change the filters." : "Select a row, set the quantity, then add the item.";
            RefreshAddButton();
        }

        private void RefreshAddButton()
        {
            if (_add != null) _add.interactable = _catalog.TryBuildRequest(_quantity.text, out _);
        }

        private void Position(Transform host)
        {
            var list = TransformOf(_controller.Obf_LuA<object>("View.m_kLOOPGRID_GMButtonList")) as RectTransform;
            var content = TransformOf(_controller.Obf_LuA<object>("View.m_kRTRANSFORM_GMContent")) as RectTransform;
            var enter = TransformOf(_controller.Obf_LuA<object>("View.m_kBTN_Enter")) as RectTransform;
            if (list == null || content == null || enter == null) throw new InvalidOperationException("GM panel layout unavailable.");
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            // LoopGrid.GetTransform returns scrolling content, whose height grows with the command count. Only the
            // fixed viewports describe the visible menu; centring in content put the grid below the panel (inferred UI).
            Include(ViewportOf(list, host), host, ref min, ref max);
            Include(ViewportOf(content, host), host, ref min, ref max);
            Include(enter, host, ref min, ref max);
            var hostRect = host as RectTransform;
            if (hostRect == null) throw new InvalidOperationException("GM panel has no visible bounds.");
            min = Vector2.Max(min, hostRect.rect.min);
            max = Vector2.Min(max, hostRect.rect.max);
            if (max.x <= min.x || max.y <= min.y) throw new InvalidOperationException("GM panel has no visible area.");
            _overlay.anchorMin = _overlay.anchorMax = new Vector2(0, 1);
            _overlay.pivot = new Vector2(0, 1);
            _overlay.anchoredPosition = new Vector2(min.x - hostRect.rect.xMin, max.y - hostRect.rect.yMax);
            _overlay.sizeDelta = max - min;
            float scale = Math.Min(_overlay.rect.width / 900f, _overlay.rect.height / 580f);
            _layout.localScale = new Vector3(scale, scale, 1);
            _layout.anchoredPosition = Vector2.zero;
            _overlay.SetAsLastSibling();
        }

        private static RectTransform ViewportOf(RectTransform content, Transform host)
        {
            // The client can use either ScrollRect.viewport or a mask on a custom loop-grid's parent. Walk the
            // ancestors rather than measuring a content rect, including when ScrollRect.viewport is not assigned.
            for (var current = content; current != null && current != host; current = current.parent as RectTransform)
            {
                var scroll = current.GetComponent<ScrollRect>();
                if (scroll != null && scroll.viewport != null && scroll.viewport != content) return scroll.viewport;
                if (current != content && (scroll != null || current.GetComponent<RectMask2D>() != null
                    || current.GetComponent<Mask>() != null)) return current;
            }
            return content.parent as RectTransform ?? content;
        }

        private void Include(RectTransform rect, Transform host, ref Vector2 min, ref Vector2 max)
        {
            rect.GetWorldCorners(_corners);
            foreach (var corner in _corners)
            {
                Vector2 point = host.InverseTransformPoint(corner);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
        }

        private TMP_Text Label(Transform parent, string text, float x, float y, float width, float height, float size) =>
            GmItemControls.Label(parent, _font, text, x, y, width, height, size);

        private Button MakeButton(string text, float x, float y, float width, float height, UnityEngine.Events.UnityAction action) =>
            GmItemControls.Button(_layout, _font, text, x, y, width, height, action);
    }
}
