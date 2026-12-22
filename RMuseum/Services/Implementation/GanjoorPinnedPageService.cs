using Microsoft.EntityFrameworkCore;
using RMuseum.DbContext;
using RMuseum.Models.Ganjoor;
using RMuseum.Models.Ganjoor.ViewModels;
using RMuseum.Utils;
using RSecurityBackend.Models.Generic;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace RMuseum.Services.Implementation
{
    /// <summary>
    /// Personal pinned pages. All mutations are scoped to one user and
    /// serialized at database level, including concurrent browser requests.
    /// </summary>
    public class GanjoorPinnedPageService : IGanjoorPinnedPageService
    {
        private readonly RMuseumDbContext _context;

        public GanjoorPinnedPageService(RMuseumDbContext context)
        {
            _context = context;
        }

        private IQueryable<GanjoorUserPinnedPage> UserPins(Guid userId)
        {
            return _context.GanjoorUserPinnedPages
                .Where(p => p.UserId == userId)
                .OrderBy(p => p.DisplayOrder)
                .ThenBy(p => p.PageId);
        }

        private IQueryable<GanjoorPage> EligiblePages()
        {
            return GanjoorPinnedPagePolicy.EligiblePages(
                _context.GanjoorPages.AsNoTracking());
        }

        public async Task<RServiceResult<GanjoorUserPinnedPageViewModel[]>>
            GetAsync(Guid userId)
        {
            var pins = await UserPins(userId).AsNoTracking()
                .Select(p => new GanjoorUserPinnedPageViewModel
                {
                    PageId = p.PageId,
                    DisplayOrder = p.DisplayOrder,
                    DateTime = p.DateTime
                }).ToArrayAsync();

            // Do not load HTML, verses or full page models. One batched
            // metadata query is sufficient for the entire personal list.
            var pageIds = pins.Select(p => p.PageId).ToArray();
            if (pageIds.Length == 0)
                return new RServiceResult<GanjoorUserPinnedPageViewModel[]>(
                    pins);

            var pages = await EligiblePages()
                .Where(p => pageIds.Contains(p.Id))
                .Select(p => new
                {
                    p.Id,
                    p.GanjoorPageType,
                    p.Title,
                    p.FullTitle,
                    p.FullUrl,
                    p.PoetId,
                    PoetName = p.Poet.Nickname,
                    HasPoetImage = p.Poet.RImageId != null,
                    PoetUrl = _context.GanjoorCategories
                        .Where(c => c.PoetId == p.PoetId &&
                                    c.ParentId == null)
                        .Select(c => c.FullUrl).FirstOrDefault(),
                    p.CatId,
                    CatType = p.Cat == null
                        ? (GanjoorCatType?)null : p.Cat.CatType,
                    p.PoemId
                }).ToDictionaryAsync(p => p.Id);

            foreach (var pin in pins)
            {
                // SQL Server datetime2 does not preserve DateTime.Kind.
                pin.DateTime = DateTime.SpecifyKind(
                    pin.DateTime, DateTimeKind.Utc);

                if (!pages.TryGetValue(pin.PageId, out var page))
                    continue;

                pin.IsAvailable = true;
                pin.GanjoorPageType = page.GanjoorPageType;
                pin.Title = page.Title;
                pin.FullTitle = page.FullTitle;
                pin.FullUrl = page.FullUrl;
                pin.PoetId = page.PoetId;
                pin.PoetName = page.PoetName;
                pin.PoetImageUrl = page.HasPoetImage &&
                    !string.IsNullOrEmpty(page.PoetUrl)
                    ? $"/api/ganjoor/poet/image{page.PoetUrl}.gif"
                    : "";
                pin.CatId = page.CatId;
                pin.CatType = page.CatType;
                pin.PoemId = page.PoemId;
            }

            return new RServiceResult<GanjoorUserPinnedPageViewModel[]>(pins);
        }

        public async Task<RServiceResult<bool>> IsPinnedAsync(
            Guid userId, int pageId)
        {
            return new RServiceResult<bool>(
                await UserPins(userId).AnyAsync(p => p.PageId == pageId));
        }

        /// <summary>
        /// Resolve only the requested page through the FullUrl index.
        /// Home-page catalog buttons do not require page IDs for all poets/books.
        /// </summary>
        public async Task<RServiceResult<bool>> PinByUrlAsync(
            Guid userId, string fullUrl)
        {
            if (string.IsNullOrWhiteSpace(fullUrl) || fullUrl.Length > 450 ||
                !fullUrl.StartsWith("/") || fullUrl.StartsWith("//") ||
                fullUrl.Contains('\\'))
            {
                return new RServiceResult<bool>(false,
                    "نشانی صفحه معتبر نیست.");
            }

            var pageId = await EligiblePages()
                .Where(p => p.FullUrl == fullUrl)
                .OrderBy(p => p.Id)
                .Select(p => (int?)p.Id)
                .FirstOrDefaultAsync();

            if (!pageId.HasValue)
                return new RServiceResult<bool>(false,
                    "این صفحه قابل سنجاق کردن نیست.");

            return await PinAsync(userId, pageId.Value);
        }

        public Task<RServiceResult<bool>> PinAsync(Guid userId, int pageId)
        {
            return ChangePinsAsync(userId, async pins =>
            {
                if (!await EligiblePages().AnyAsync(p => p.Id == pageId))
                {
                    return new RServiceResult<bool>(false,
                        "این صفحه قابل سنجاق کردن نیست.");
                }

                // Repeated PUT must not create duplicates or change order.
                if (pins.Any(p => p.PageId == pageId))
                    return new RServiceResult<bool>(true);

                if (pins.Count >= GanjoorPinnedPagePolicy.MaxPinnedPages)
                {
                    return new RServiceResult<bool>(false,
                        "تعداد سنجاق‌ها به حداکثر مجاز (۱۰۰) رسیده است.");
                }

                var pin = new GanjoorUserPinnedPage
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    PageId = pageId,
                    DateTime = DateTime.UtcNow
                };
                _context.GanjoorUserPinnedPages.Add(pin);
                pins.Insert(0, pin);
                GanjoorPinnedPagePolicy.Renumber(pins);

                return new RServiceResult<bool>(true);
            });
        }

        public Task<RServiceResult<bool>> UnpinAsync(
            Guid userId, int pageId)
        {
            return ChangePinsAsync(userId, pins =>
            {
                // Repeated DELETE is also idempotent.
                var pin = pins.SingleOrDefault(p => p.PageId == pageId);
                if (pin != null)
                {
                    _context.GanjoorUserPinnedPages.Remove(pin);
                    pins.Remove(pin);
                    GanjoorPinnedPagePolicy.Renumber(pins);
                }

                return Task.FromResult(new RServiceResult<bool>(true));
            });
        }

        public Task<RServiceResult<bool>> ReorderAsync(
            Guid userId, int[] pageIds)
        {
            if (pageIds == null ||
                pageIds.Length > GanjoorPinnedPagePolicy.MaxPinnedPages ||
                pageIds.Any(id => id <= 0))
            {
                return Task.FromResult(new RServiceResult<bool>(false,
                    "ترتیب سنجاق‌ها معتبر نیست."));
            }

            return ChangePinsAsync(userId, async pins =>
            {
                var pinnedIds = pins.Select(p => p.PageId).ToArray();
                var availableIds = await EligiblePages()
                    .Where(p => pinnedIds.Contains(p.Id))
                    .Select(p => p.Id).ToArrayAsync();

                if (!GanjoorPinnedPagePolicy.TryReorder(
                    pins, availableIds, pageIds))
                {
                    return new RServiceResult<bool>(false,
                        "فهرست سنجاق‌ها تغییر کرده یا معتبر نیست. " +
                        "لطفاً فهرست را دوباره بارگیری کنید.");
                }

                return new RServiceResult<bool>(true);
            });
        }

        private Task<RServiceResult<bool>> ChangePinsAsync(
            Guid userId,
            Func<List<GanjoorUserPinnedPage>,
                Task<RServiceResult<bool>>> change)
        {
            // SQL Server retry-on-failure is enabled in Startup. Retry
            // the entire transaction, not just individual SQL statements.
            var strategy = _context.Database.CreateExecutionStrategy();

            return strategy.ExecuteAsync(async () =>
            {
                // A failed attempt can leave tracked changes behind.
                // This service owns the unit of work for its API request.
                _context.ChangeTracker.Clear();

                await using var transaction = await _context.Database
                    .BeginTransactionAsync(IsolationLevel.Serializable);

                var pins = await UserPins(userId).ToListAsync();
                var result = await change(pins);
                if (!string.IsNullOrEmpty(result.ExceptionString))
                    return result;

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                return result;
            });
        }
    }
}
