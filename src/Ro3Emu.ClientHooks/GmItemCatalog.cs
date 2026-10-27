#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Ro3Emu.ClientHooks
{
    /// <summary>Local GM browsing policy (inferred): filter before paging, stable ID order, no stale selection.</summary>
    internal sealed class GmItemCatalog
    {
        internal const int PageSize = 10;
        private readonly List<GmItemEntry> _items = [];
        private List<GmItemEntry> _filtered = [];

        internal IReadOnlyList<GmItemEntry> Items => _items;
        internal IReadOnlyList<GmItemEntry> Filtered => _filtered;
        internal int Page { get; private set; }
        internal int PageCount => Math.Max(1, (_filtered.Count + PageSize - 1) / PageSize);
        internal GmItemEntry? Selected { get; private set; }

        internal void Add(GmItemEntry item) => _items.Add(item);

        internal void Filter(string? query, int? type, int? quality)
        {
            string[] words = (query ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            _filtered = [.. _items.Where(item => (!type.HasValue || item.Type == type.Value)
                && (!quality.HasValue || item.Quality == quality.Value) && words.All(item.Matches))
                .OrderBy(item => item.Id)];
            Page = 0;
            Selected = null;
        }

        internal void MovePage(int offset)
        {
            Page = Math.Max(0, Math.Min(PageCount - 1, Page + offset));
            Selected = null;
        }

        internal void Select(int row)
        {
            int index = Page * PageSize + row;
            Selected = row >= 0 && row < PageSize && index < _filtered.Count ? _filtered[index] : null;
        }

        internal bool TryBuildRequest(string quantity, out string request)
        {
            request = "";
            if (Selected == null || !int.TryParse(quantity, NumberStyles.None, CultureInfo.InvariantCulture, out int count)
                || count <= 0) return false;
            request = Selected.Id.ToString(CultureInfo.InvariantCulture) + "," + count.ToString(CultureInfo.InvariantCulture);
            return true;
        }
    }

    /// <summary>Display values resolved from the player's ItemConfig and TypeConfig; no client content is embedded.</summary>
    internal sealed class GmItemEntry(int id, string name, string originalName, int type, string typeName, int quality, string qualityName)
    {
        internal int Id { get; } = id;
        internal string Name { get; } = name;
        internal int Type { get; } = type;
        internal string TypeName { get; } = typeName;
        internal int Quality { get; } = quality;
        internal string QualityName { get; } = qualityName;
        private readonly string _search = string.Join(" ", id.ToString(CultureInfo.InvariantCulture), name, originalName, typeName, qualityName);

        internal bool Matches(string word) => _search.Contains(word, StringComparison.OrdinalIgnoreCase);
    }
}
