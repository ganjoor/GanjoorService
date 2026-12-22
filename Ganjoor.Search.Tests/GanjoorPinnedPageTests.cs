#nullable enable

using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RMuseum.Controllers;
using RMuseum.DbContext;
using RMuseum.Models.Ganjoor;
using RMuseum.Models.Ganjoor.ViewModels;
using RMuseum.Services;
using RMuseum.Utils;
using RSecurityBackend.Models.Generic;
using Xunit;

namespace Ganjoor.Search.Tests;

public class GanjoorPinnedPageTests
{
    [Fact]
    public void Eligible_pages_include_poets_books_sections_and_poems()
    {
        var poet = new GanjoorPoet { Published = true };
        var book = new GanjoorCat
        {
            Published = true,
            CatType = GanjoorCatType.Book
        };
        var section = new GanjoorCat
        {
            Published = true,
            CatType = GanjoorCatType.BookPart
        };
        var poem = new GanjoorPoem { Published = true, Cat = section };

        var pages = new[]
        {
            Page(1, GanjoorPageType.PoetPage, poet),
            Page(2, GanjoorPageType.CatPage, poet, book),
            Page(3, GanjoorPageType.CatPage, poet, section),
            Page(4, GanjoorPageType.PoemPage, poet, section, poem),
            Page(5, GanjoorPageType.ProsodySimilars, poet),
            Page(6, GanjoorPageType.AllComments, poet),
            Page(7, GanjoorPageType.None, poet)
        };

        // SQLite import creates pages with Published=false even when
        // their poet, category and poem are published.
        Assert.All(pages, p => Assert.False(p.Published));
        Assert.Equal(new[] { 1, 2, 3, 4 },
            GanjoorPinnedPagePolicy.EligiblePages(pages.AsQueryable())
                .Select(p => p.Id).ToArray());
    }

    [Fact]
    public void Unpublished_or_missing_content_is_not_eligible()
    {
        var poet = new GanjoorPoet { Published = true };
        var hiddenPoet = new GanjoorPoet { Published = false };
        var cat = new GanjoorCat { Published = true };
        var hiddenCat = new GanjoorCat { Published = false };

        var pages = new[]
        {
            Page(1, GanjoorPageType.PoetPage, hiddenPoet),
            Page(2, GanjoorPageType.CatPage, hiddenPoet, cat),
            Page(3, GanjoorPageType.CatPage, poet, hiddenCat),
            Page(4, GanjoorPageType.CatPage, poet),
            Page(5, GanjoorPageType.PoemPage, poet, cat,
                new GanjoorPoem { Published = false, Cat = cat }),
            Page(6, GanjoorPageType.PoemPage, poet, hiddenCat,
                new GanjoorPoem { Published = true, Cat = hiddenCat }),
            Page(7, GanjoorPageType.PoemPage, poet, cat, null),
            Page(8, GanjoorPageType.PoetPage, null)
        };
        Assert.Empty(GanjoorPinnedPagePolicy.EligiblePages(
            pages.AsQueryable()));
    }

    [Fact]
    public void Reorder_accepts_mixed_pages_and_preserves_unavailable_slots()
    {
        var pins = Pins(10, 20, 30, 40);
        var originalDates = pins.ToDictionary(p => p.PageId, p => p.DateTime);

        Assert.True(GanjoorPinnedPagePolicy.TryReorder(
            pins, new[] { 10, 30, 40 }, new[] { 40, 10, 30 }));

        Assert.Equal(new[] { 40, 20, 10, 30 },
            pins.Select(p => p.PageId));
        Assert.Equal(new[] { 0, 1, 2, 3 },
            pins.Select(p => p.DisplayOrder));
        Assert.All(pins,
            p => Assert.Equal(originalDates[p.PageId], p.DateTime));
    }

    [Theory]
    [InlineData(new int[] { 10, 10, 30 })] // duplicate
    [InlineData(new int[] { 10, 30 })] // missing
    [InlineData(new int[] { 10, 20, 99 })] // foreign or stale
    [InlineData(new int[] { 10, 20, 30, 99 })] // extra
    public void Invalid_order_does_not_change_any_pin(int[] requestedOrder)
    {
        var pins = Pins(10, 20, 30);
        Assert.False(GanjoorPinnedPagePolicy.TryReorder(
            pins, new[] { 10, 20, 30 }, requestedOrder));
        Assert.Equal(new[] { 10, 20, 30 }, pins.Select(p => p.PageId));
        Assert.Equal(new[] { 0, 1, 2 }, pins.Select(p => p.DisplayOrder));
    }

    [Fact]
    public void Empty_order_is_valid_only_if_no_visible_pins_exist()
    {
        var pins = Pins(10);
        Assert.False(GanjoorPinnedPagePolicy.TryReorder(
            pins, new[] { 10 }, Array.Empty<int>()));
        Assert.True(GanjoorPinnedPagePolicy.TryReorder(
            pins, Array.Empty<int>(), Array.Empty<int>()));
        Assert.Equal(10, Assert.Single(pins).PageId);
    }

    [Fact]
    public void Renumber_supports_insert_at_front_and_removal()
    {
        var pins = Pins(10, 20, 30);
        pins.Insert(0, new GanjoorUserPinnedPage { PageId = 40 });
        pins.RemoveAt(2);
        GanjoorPinnedPagePolicy.Renumber(pins);

        Assert.Equal(new[] { 40, 10, 30 }, pins.Select(p => p.PageId));
        Assert.Equal(new[] { 0, 1, 2 }, pins.Select(p => p.DisplayOrder));
    }

    [Fact]
    public void Ef_model_has_unique_user_page_key_and_cascade_cleanup()
    {
        // Model and SQL translation only: no database is opened.
        // Fail before constructing a context if the runner has picked up
        // a real application's configuration instead of the test settings.
        using var settings = System.Text.Json.JsonDocument.Parse(
            File.ReadAllText("appsettings.json"));
        Assert.Equal("false", settings.RootElement
            .GetProperty("DatabaseMigrate").GetString());

        var options = new DbContextOptionsBuilder<RMuseumDbContext>()
            .UseSqlServer("Server=localhost;Database=GanjoorPinModelTest;" +
                          "Integrated Security=true;TrustServerCertificate=true")
            .Options;
        using var context = new RMuseumDbContext(options);
        var entity = context.Model.FindEntityType(
            typeof(GanjoorUserPinnedPage));
        Assert.NotNull(entity);
        Assert.Equal("GanjoorUserPinnedPages", entity.GetTableName());

        var indexes = entity.GetIndexes().ToArray();
        Assert.Contains(indexes, i => i.IsUnique &&
            i.Properties.Select(p => p.Name)
                .SequenceEqual(new[] { "UserId", "PageId" }));
        Assert.Contains(indexes, i =>
            i.Properties.Select(p => p.Name)
                .SequenceEqual(new[] { "UserId", "DisplayOrder" }));
        var foreignKeys = entity.GetForeignKeys().ToArray();
        Assert.Contains(foreignKeys, fk =>
            fk.Properties.Single().Name == "PageId" &&
            fk.DeleteBehavior == DeleteBehavior.Cascade);
        Assert.Contains(foreignKeys, fk =>
            fk.Properties.Single().Name == "UserId" &&
            fk.DeleteBehavior == DeleteBehavior.Cascade);

        var sql = GanjoorPinnedPagePolicy.EligiblePages(context.GanjoorPages)
            .Select(p => p.Id).ToQueryString();
        Assert.Contains("GanjoorPages", sql);
        Assert.Contains("GanjoorPoets", sql);
        Assert.Contains("GanjoorPoems", sql);
        Assert.Contains("GanjoorCategories", sql);
    }

    [Fact]
    public async Task Controller_uses_only_the_authenticated_user_id()
    {
        var service = new FakeService();
        var userId = Guid.NewGuid();
        var controller = ControllerFor(service, userId.ToString());

        Assert.IsType<OkObjectResult>(await controller.GetAsync());
        Assert.IsType<OkObjectResult>(await controller.IsPinnedAsync(25));
        Assert.IsType<OkObjectResult>(await controller.PinAsync(25));
        Assert.IsType<OkObjectResult>(await controller.PinByUrlAsync("/hafez"));
        Assert.IsType<OkObjectResult>(await controller.UnpinAsync(25));
        Assert.IsType<OkObjectResult>(
            await controller.ReorderAsync(new[] { 25, 30 }));

        Assert.Equal(6, service.Users.Count);
        Assert.All(service.Users, id => Assert.Equal(userId, id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task Missing_or_invalid_user_claim_rejects_all_operations(
        string? claim)
    {
        var service = new FakeService();
        var controller = ControllerFor(service, claim);

        Assert.IsType<UnauthorizedResult>(await controller.GetAsync());
        Assert.IsType<UnauthorizedResult>(
            await controller.IsPinnedAsync(25));
        Assert.IsType<UnauthorizedResult>(await controller.PinAsync(25));
        Assert.IsType<UnauthorizedResult>(
            await controller.PinByUrlAsync("/hafez"));
        Assert.IsType<UnauthorizedResult>(await controller.UnpinAsync(25));
        Assert.IsType<UnauthorizedResult>(
            await controller.ReorderAsync(new[] { 25 }));

        Assert.Empty(service.Users);
    }

    [Fact]
    public async Task Invalid_id_or_missing_body_does_not_reach_service()
    {
        var service = new FakeService();
        var controller = ControllerFor(service, Guid.NewGuid().ToString());

        Assert.IsType<BadRequestObjectResult>(
            await controller.IsPinnedAsync(0));
        Assert.IsType<BadRequestObjectResult>(await controller.PinAsync(-1));
        Assert.IsType<BadRequestObjectResult>(
            await controller.PinByUrlAsync("//example.com"));
        Assert.IsType<BadRequestObjectResult>(
            await controller.PinByUrlAsync("hafez"));
        Assert.IsType<BadRequestObjectResult>(
            await controller.PinByUrlAsync(null!));
        Assert.IsType<BadRequestObjectResult>(
            await controller.UnpinAsync(0));
        Assert.IsType<BadRequestObjectResult>(
            await controller.ReorderAsync(null!));

        Assert.Empty(service.Users);
    }

    [Fact]
    public void Controller_requires_authorization_and_disables_caching()
    {
        var type = typeof(GanjoorPinnedPageController);
        Assert.NotEmpty(type.GetCustomAttributes(
            typeof(AuthorizeAttribute), true));
        var caching = Assert.IsType<ResponseCacheAttribute>(
            Assert.Single(type.GetCustomAttributes(
                typeof(ResponseCacheAttribute), true)));
        Assert.True(caching.NoStore);
        Assert.Equal(ResponseCacheLocation.None, caching.Location);
    }

    private static GanjoorPage Page(
        int id, GanjoorPageType type, GanjoorPoet? poet,
        GanjoorCat? cat = null, GanjoorPoem? poem = null)
    {
        return new GanjoorPage
        {
            Id = id,
            GanjoorPageType = type,
            Poet = poet,
            Cat = cat,
            Poem = poem,
            Published = false
        };
    }

    private static List<GanjoorUserPinnedPage> Pins(params int[] pageIds)
    {
        return pageIds.Select((id, index) => new GanjoorUserPinnedPage
        {
            PageId = id,
            DisplayOrder = index,
            DateTime = new DateTime(2026, 12, 20).AddMinutes(index)
        }).ToList();
    }

    private static GanjoorPinnedPageController ControllerFor(
        FakeService service, string? userId)
    {
        var claims = new List<Claim>();
        if (userId != null)
            claims.Add(new Claim("UserId", userId));

        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"))
        };
        return new GanjoorPinnedPageController(service)
        {
            ControllerContext = new ControllerContext { HttpContext = http }
        };
    }

    private sealed class FakeService : IGanjoorPinnedPageService
    {
        public List<Guid> Users { get; } = new();

        public Task<RServiceResult<GanjoorUserPinnedPageViewModel[]>>
            GetAsync(Guid userId)
        {
            Users.Add(userId);
            return Task.FromResult(
                new RServiceResult<GanjoorUserPinnedPageViewModel[]>(
                    Array.Empty<GanjoorUserPinnedPageViewModel>()));
        }

        public Task<RServiceResult<bool>> IsPinnedAsync(
            Guid userId, int pageId) => Record(userId);

        public Task<RServiceResult<bool>> PinAsync(
            Guid userId, int pageId) => Record(userId);

        public Task<RServiceResult<bool>> PinByUrlAsync(
            Guid userId, string fullUrl) => Record(userId);

        public Task<RServiceResult<bool>> UnpinAsync(
            Guid userId, int pageId) => Record(userId);

        public Task<RServiceResult<bool>> ReorderAsync(
            Guid userId, int[] pageIds) => Record(userId);

        private Task<RServiceResult<bool>> Record(Guid userId)
        {
            Users.Add(userId);
            return Task.FromResult(new RServiceResult<bool>(true));
        }
    }
}
