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
            Poet = poet,
            Published = false,
            CatType = GanjoorCatType.Book
        };
        var section = new GanjoorCat
        {
            Poet = poet,
            Published = false,
            CatType = GanjoorCatType.BookPart
        };
        var poem = new GanjoorPoem { Published = false, Cat = section };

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

        // The legacy page, category and poem flags do not determine
        // public visibility. Only the actual owner's flag does.
        Assert.All(pages, p => Assert.False(p.Published));
        Assert.Equal(new[] { 1, 2, 3, 4 },
            GanjoorPinnedPagePolicy.EligiblePages(pages.AsQueryable())
                .Select(p => p.Id).ToArray());
    }

    [Fact]
    public void Unpublished_poet_or_missing_content_is_not_eligible()
    {
        var poet = new GanjoorPoet { Published = true };
        var hiddenPoet = new GanjoorPoet { Published = false };
        var cat = new GanjoorCat { Poet = poet, Published = true };
        var hiddenCat = new GanjoorCat
        {
            Poet = hiddenPoet,
            Published = true
        };

        var pages = new[]
        {
            Page(1, GanjoorPageType.PoetPage, hiddenPoet),
            // A stale page-level owner must not bypass the actual owner.
            Page(2, GanjoorPageType.CatPage, poet, hiddenCat),
            Page(3, GanjoorPageType.CatPage, poet),
            Page(4, GanjoorPageType.PoemPage, poet, cat,
                new GanjoorPoem { Published = true, Cat = hiddenCat }),
            Page(5, GanjoorPageType.PoemPage, poet, cat,
                new GanjoorPoem { Published = true }),
            Page(6, GanjoorPageType.PoemPage, poet, cat, null),
            Page(7, GanjoorPageType.PoetPage, null),
            Page(8, GanjoorPageType.CatPage, poet, new GanjoorCat()),
            Page(9, GanjoorPageType.PoemPage, poet, cat,
                new GanjoorPoem { Cat = new GanjoorCat() })
        };
        Assert.Empty(GanjoorPinnedPagePolicy.EligiblePages(
            pages.AsQueryable()));
    }

    [Fact]
    public void Legacy_book_and_poem_can_be_pinned_by_id_or_url()
    {
        var poet = new GanjoorPoet { Published = true };
        var cat = new GanjoorCat { Poet = poet, Published = false };
        var poem = new GanjoorPoem { Cat = cat, Published = false };

        // Older page records need not repeat the content's owner or cat.
        var bookPage = Page(10, GanjoorPageType.CatPage, null, cat);
        bookPage.FullUrl = "/hafez/ghazal";
        var poemPage = Page(20, GanjoorPageType.PoemPage, null, null, poem);
        poemPage.FullUrl = "/hafez/ghazal/sh1";

        var pages = GanjoorPinnedPagePolicy.EligiblePages(
            new[] { bookPage, poemPage }.AsQueryable());
        foreach (var expected in new[] { bookPage, poemPage })
        {
            Assert.Same(expected, pages.Single(p => p.Id == expected.Id));
            Assert.Same(expected,
                pages.Single(p => p.FullUrl == expected.FullUrl));
        }
    }

    [Fact]
    public void Reorder_accepts_mixed_pages_and_preserves_unavailable_slots()
    {
        var pins = Pins(10, 20, 30, 40);
        pins[1].FullUrl = null!;
        pins[1].GanjoorPageType = GanjoorPageType.None;
        pins[2].GanjoorPageType = GanjoorPageType.CatPage;
        pins[3].GanjoorPageType = GanjoorPageType.PoemPage;
        var originalDates = pins.ToDictionary(p => p.PageId, p => p.DateTime);

        Assert.True(GanjoorPinnedPagePolicy.TryReorder(
            pins, new[] { 40, 10, 30 }));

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
            pins, requestedOrder));
        Assert.Equal(new[] { 10, 20, 30 }, pins.Select(p => p.PageId));
        Assert.Equal(new[] { 0, 1, 2 }, pins.Select(p => p.DisplayOrder));
    }

    [Fact]
    public void Empty_order_is_valid_only_if_no_visible_pins_exist()
    {
        var pins = Pins(10);
        Assert.False(GanjoorPinnedPagePolicy.TryReorder(
            pins, Array.Empty<int>()));
        pins[0].FullUrl = null!;
        Assert.True(GanjoorPinnedPagePolicy.TryReorder(
            pins, Array.Empty<int>()));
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
    public void Snapshot_does_not_read_current_navigation_or_content()
    {
        var pin = new GanjoorUserPinnedPage
        {
            PageId = 42,
            GanjoorPageType = GanjoorPageType.CatPage,
            Title = "گلستان",
            FullTitle = "سعدی » گلستان",
            FullUrl = "/saadi/golestan",
            PoetId = 7,
            PoetName = "سعدی",
            PoetImageUrl = "/api/ganjoor/poet/image/saadi.gif",
            CatId = 1665,
            CatType = GanjoorCatType.Book,
            DisplayOrder = 2,
            DateTime = new DateTime(2026, 12, 22)
        };

        // Even if a related page has changed, the cached title and URL
        // are intentionally the values captured when the pin was created.
        pin.Page = new GanjoorPage
        {
            Id = 42,
            Title = "عنوان جدید",
            FullUrl = "/saadi/new",
            Published = false
        };

        var result = GanjoorPinnedPagePolicy.ToViewModel(pin);
        Assert.True(result.IsAvailable);
        Assert.Equal(pin.Title, result.Title);
        Assert.Equal(pin.FullTitle, result.FullTitle);
        Assert.Equal(pin.FullUrl, result.FullUrl);
        Assert.Equal(pin.PoetId, result.PoetId);
        Assert.Equal(pin.PoetName, result.PoetName);
        Assert.Equal(pin.PoetImageUrl, result.PoetImageUrl);
        Assert.Equal(pin.CatId, result.CatId);
        Assert.Equal(pin.CatType, result.CatType);
        Assert.Equal(pin.GanjoorPageType, result.GanjoorPageType);
        Assert.Equal(pin.DisplayOrder, result.DisplayOrder);
        Assert.Equal(DateTimeKind.Utc, result.DateTime.Kind);
    }

    [Theory]
    [InlineData("")]
    [InlineData("//example.com")]
    [InlineData("/\\example.com")]
    [InlineData("/saadi\n/golestan")]
    [InlineData("https://ganjoor.net/saadi")]
    public void Invalid_snapshot_url_is_not_exposed(string url)
    {
        var pin = new GanjoorUserPinnedPage
        {
            PageId = 42,
            GanjoorPageType = GanjoorPageType.PoetPage,
            FullUrl = url
        };

        Assert.False(GanjoorPinnedPagePolicy.HasSnapshot(pin));
        Assert.False(GanjoorPinnedPagePolicy.ToViewModel(pin).IsAvailable);
    }

    [Fact]
    public void Incomplete_legacy_snapshot_only_exposes_record_identity()
    {
        var pin = new GanjoorUserPinnedPage
        {
            PageId = 42,
            Title = "ناقص",
            DisplayOrder = 3
        };
        var result = GanjoorPinnedPagePolicy.ToViewModel(pin);

        Assert.False(result.IsAvailable);
        Assert.Equal(42, result.PageId);
        Assert.Equal(3, result.DisplayOrder);
        Assert.Null(result.Title);
        Assert.Null(result.FullUrl);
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
        Assert.Equal(2, foreignKeys.Length);
        Assert.Contains(foreignKeys, fk =>
            fk.Properties.Single().Name == "PageId" &&
            fk.DeleteBehavior == DeleteBehavior.Cascade);
        Assert.Contains(foreignKeys, fk =>
            fk.Properties.Single().Name == "UserId" &&
            fk.DeleteBehavior == DeleteBehavior.Cascade);

        var snapshotProperties = new[]
        {
            "GanjoorPageType", "Title", "FullTitle", "FullUrl", "PoetId",
            "PoetName", "PoetImageUrl", "CatId", "CatType", "PoemId"
        };
        Assert.All(snapshotProperties, name =>
            Assert.NotNull(entity.FindProperty(name)));
        Assert.Equal(450, entity.FindProperty("FullUrl")!.GetMaxLength());

        // Exactly the query used by GetAsync and all mutations.
        var listSql = GanjoorPinnedPagePolicy.UserPins(
            context.GanjoorUserPinnedPages, Guid.NewGuid())
            .AsNoTracking().ToQueryString();
        Assert.Contains("[GanjoorUserPinnedPages]", listSql);
        Assert.Contains("[FullTitle]", listSql);
        Assert.DoesNotContain("JOIN ", listSql.ToUpperInvariant());
        Assert.DoesNotContain("[GanjoorPages]", listSql);
        Assert.DoesNotContain("[GanjoorPoets]", listSql);
        Assert.DoesNotContain("[GanjoorCategories]", listSql);
        Assert.DoesNotContain("[GanjoorPoems]", listSql);

        // Only snapshot capture still needs live page eligibility.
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
            GanjoorPageType = GanjoorPageType.PoetPage,
            FullUrl = $"/poet-{id}",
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
