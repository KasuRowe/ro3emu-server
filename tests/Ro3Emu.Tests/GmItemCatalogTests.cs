using Ro3Emu.ClientHooks;

namespace Ro3Emu.Tests;

/// <summary>The local GM catalogue uses invented entries, without a client or exported tables.</summary>
public sealed class GmItemCatalogTests
{
    private static GmItemCatalog Catalog()
    {
        var catalog = new GmItemCatalog();
        for (int id = 25; id >= 1; id--)
            catalog.Add(new GmItemEntry(id, id % 2 == 0 ? "Test Potion" : "Test Sword", "Original " + id,
                id % 2, id % 2 == 0 ? "Supplies" : "Equipment", id % 3, "Quality " + id % 3));
        catalog.Filter("", null, null);
        return catalog;
    }

    [Fact]
    public void FiltersBeforePagingAndSortsById()
    {
        var catalog = Catalog();
        catalog.Filter("  TEST  potion  ", 0, 0);
        Assert.Equal([6, 12, 18, 24], catalog.Filtered.Select(item => item.Id));
        Assert.Equal(1, catalog.PageCount);
        catalog.Select(0);
        Assert.Equal("6,3", Request(catalog, "3"));
    }

    [Theory]
    [InlineData("original 25", 25)]
    [InlineData("25", 25)]
    [InlineData("equipment 25", 25)]
    public void SearchesNamesIdsAndTypes(string query, int expected)
    {
        var catalog = Catalog();
        catalog.Filter(query, null, null);
        Assert.Equal(expected, Assert.Single(catalog.Filtered).Id);
    }

    [Fact]
    public void LastPageIsPartialAndPageChangesClearSelection()
    {
        var catalog = Catalog();
        Assert.Equal(3, catalog.PageCount);
        catalog.MovePage(99);
        Assert.Equal(2, catalog.Page);
        catalog.Select(4);
        Assert.Equal("25,1", Request(catalog, "1"));
        catalog.Select(5);
        Assert.Null(catalog.Selected);
        catalog.Select(0);
        catalog.MovePage(-99);
        Assert.Equal(0, catalog.Page);
        Assert.Null(catalog.Selected);
    }

    [Fact]
    public void FilterChangesResetPageAndSelectionIncludingEmptyResults()
    {
        var catalog = Catalog();
        catalog.MovePage(1);
        catalog.Select(0);
        catalog.Filter("not an item", null, null);
        Assert.Empty(catalog.Filtered);
        Assert.Equal(0, catalog.Page);
        Assert.Equal(1, catalog.PageCount);
        Assert.Null(catalog.Selected);
        catalog.Select(0);
        Assert.False(catalog.TryBuildRequest("1", out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("1,2")]
    [InlineData("2147483648")]
    public void InvalidQuantitiesNeverProduceARequest(string quantity)
    {
        var catalog = Catalog();
        catalog.Select(0);
        Assert.False(catalog.TryBuildRequest(quantity, out _));
    }

    private static string Request(GmItemCatalog catalog, string quantity)
    {
        Assert.True(catalog.TryBuildRequest(quantity, out string request));
        return request;
    }
}
