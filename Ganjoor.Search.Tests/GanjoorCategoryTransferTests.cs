using GanjooRazor.Areas.Admin.Pages;
using RMuseum.Models.Ganjoor;
using RMuseum.Models.Ganjoor.ViewModels;
using RMuseum.Utils;
using Xunit;

namespace Ganjoor.Search.Tests;

public class GanjoorCategoryTransferTests
{
    [Theory]
    [InlineData("12345", 12345)]
    [InlineData("۱۲۳۴۵", 12345)]
    [InlineData("١٢٣٤٥", 12345)]
    [InlineData(" https://ganjoor.net/?p=12345#comment-1 ", 12345)]
    [InlineData("/?p=۱۲۳۴۵", 12345)]
    public void Destination_accepts_numeric_ids_and_short_links(
        string input, int expected)
    {
        Assert.True(GanjoorCategoryTransferPolicy.TryParseTarget(
            input, out var id, out var path));
        Assert.Equal(expected, id);
        Assert.Null(path);
    }

    [Theory]
    [InlineData("/hafez/ghazal/sh1", "/hafez/ghazal/sh1")]
    [InlineData("https://ganjoor.net/hafez/ghazal/sh1#b2",
        "/hafez/ghazal/sh1")]
    [InlineData("https://www.ganjoor.net/hafez/ghazal/sh1/?x=1",
        "/hafez/ghazal/sh1")]
    [InlineData("ganjoor.net/hafez/ghazal/sh1",
        "/hafez/ghazal/sh1")]
    public void Destination_accepts_local_poem_paths(
        string input, string expected)
    {
        Assert.True(GanjoorCategoryTransferPolicy.TryParseTarget(
            input, out var id, out var path));
        Assert.Null(id);
        Assert.Equal(expected, path);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-4")]
    [InlineData("https://ganjoor.net/")]
    [InlineData("https://ganjoor.net/?p=1&p=2")]
    [InlineData("https://ganjoor.net.evil.example/hafez/")]
    [InlineData("//evil.example/hafez/")]
    [InlineData("https://ganjoor.net:1234/hafez/")]
    [InlineData("https://someone@ganjoor.net/hafez/")]
    [InlineData("javascript:alert(1)")]
    public void Invalid_or_external_destinations_are_rejected(string input)
    {
        Assert.False(GanjoorCategoryTransferPolicy.TryParseTarget(
            input, out _, out _));
    }

    [Fact]
    public void Complete_one_to_one_plan_is_valid()
    {
        Assert.Null(Validate(Map(1, 21), Map(2, 22)));
    }

    [Fact]
    public void Missing_source_destination_is_rejected()
    {
        Assert.NotNull(Validate(Map(1, 21)));
        Assert.NotNull(Validate(Map(1, 21), Map(2, null)));
    }

    [Fact]
    public void Foreign_destination_category_is_rejected()
    {
        Assert.NotNull(Validate(Map(1, 21), Map(2, 99)));
    }

    [Fact]
    public void Repeated_source_or_destination_is_rejected()
    {
        Assert.NotNull(Validate(Map(1, 21), Map(1, 22)));
        Assert.NotNull(Validate(Map(1, 21), Map(2, 21)));
    }

    [Fact]
    public void Stale_source_or_wrong_source_category_is_rejected()
    {
        Assert.NotNull(Validate(Map(1, 21), Map(3, 22)));
        Assert.NotNull(Validate(Map(1, 21), new GanjoorDuplicate
        {
            SrcCatId = 999, SrcPoemId = 2, DestPoemId = 22
        }));
    }

    [Fact]
    public void Same_source_and_destination_category_is_rejected()
    {
        Assert.NotNull(GanjoorCategoryTransferPolicy.ValidatePlan(
            10, 10, new[] { 1, 2 }, new[] { 21, 22 },
            new[] { Map(1, 21), Map(2, 22) }));
        Assert.NotNull(GanjoorCategoryTransferPolicy.ValidatePlan(
            10, 10, Array.Empty<int>(), Array.Empty<int>(),
            Array.Empty<GanjoorDuplicate>()));
    }

    [Fact]
    public void Empty_source_needs_no_poem_mappings()
    {
        Assert.Null(GanjoorCategoryTransferPolicy.ValidatePlan(
            10, 20, Array.Empty<int>(), new[] { 21, 22 },
            Array.Empty<GanjoorDuplicate>()));
        Assert.Null(GanjoorCategoryTransferPolicy.ValidatePlan(
            10, 20, Array.Empty<int>(), Array.Empty<int>(),
            Array.Empty<GanjoorDuplicate>()));
    }

    [Fact]
    public void Empty_source_with_stale_mappings_is_rejected()
    {
        Assert.NotNull(GanjoorCategoryTransferPolicy.ValidatePlan(
            10, 20, Array.Empty<int>(), new[] { 21, 22 },
            new[] { Map(1, 21) }));
    }

    [Fact]
    public void Empty_source_can_be_finalized_only_after_loading_destination()
    {
        var model = new CatTransModel();
        Assert.False(model.CanFinalize);

        model.DestinationCat = new GanjoorCatViewModel { Id = 20 };
        Assert.False(model.CanFinalize);

        model.Loaded = true;
        Assert.True(model.CanFinalize);

        model.TotalCount = 1;
        model.MissingCount = 1;
        Assert.False(model.CanFinalize);

        model.MissingCount = 0;
        model.ProblemCount = 1;
        Assert.False(model.CanFinalize);

        model.ProblemCount = 0;
        Assert.True(model.CanFinalize);
    }

    private static GanjoorDuplicate Map(int src, int? dest)
    {
        return new GanjoorDuplicate
        {
            SrcCatId = 10,
            SrcPoemId = src,
            DestPoemId = dest
        };
    }

    private static string Validate(params GanjoorDuplicate[] mappings)
    {
        return GanjoorCategoryTransferPolicy.ValidatePlan(
            10, 20, new[] { 1, 2 }, new[] { 21, 22, 23 }, mappings);
    }
}
