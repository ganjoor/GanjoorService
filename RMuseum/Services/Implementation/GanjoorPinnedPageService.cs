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
            return GanjoorPinnedPagePolicy.UserPins(
                _context.GanjoorUserPinnedPages, userId);
        }

        private IQueryable<GanjoorPage> EligiblePages()
        {
            return GanjoorPinnedPagePolicy.EligiblePages(
                _context.GanjoorPages.AsNoTracking());
        }

        public async Task<RServiceResult<GanjoorUserPinnedPageViewModel[]>>
            GetAsync(Guid userId)
        {
            // All display metadata is stored on the pin itself.
            // No joining or reloading the referenced content here.
            var pins = await UserPins(userId).AsNoTracking().ToArrayAsync();

            return new RServiceResult<GanjoorUserPinnedPageViewModel[]>(
                pins.Select(GanjoorPinnedPagePolicy.ToViewModel).ToArray());
        }

        /// <summary>
        /// Capture public metadata once, at insertion (or repair of a
        /// legacy record). Never materialize the HTML, verses or full page.
        /// </summary>
        private async Task<GanjoorUserPinnedPage> CaptureSnapshotAsync(
            IQueryable<GanjoorPage> pages)
        {
            var page = await pages.OrderBy(p => p.Id)
                .Select(p => new
                {
                    p.Id,
                    p.GanjoorPageType,
                    p.Title,
                    p.FullTitle,
                    p.FullUrl,
                    PoetId = p.GanjoorPageType == GanjoorPageType.PoemPage
                        ? (int?)p.Poem.Cat.PoetId
                        : p.GanjoorPageType == GanjoorPageType.CatPage
                            ? (int?)p.Cat.PoetId : p.PoetId,
                    CatId = p.GanjoorPageType == GanjoorPageType.PoemPage
                        ? (int?)p.Poem.CatId : p.CatId,
                    CatType = p.GanjoorPageType == GanjoorPageType.PoemPage
                        ? (GanjoorCatType?)p.Poem.Cat.CatType
                        : p.Cat == null ? null : (GanjoorCatType?)p.Cat.CatType,
                    p.PoemId
                }).FirstOrDefaultAsync();

            if (page == null || !page.PoetId.HasValue)
                return null;

            // One small lookup for the actual owner, only when pinning.
            // Do not assume the redundant page-level PoetId is populated
            // for every historical poem or category record.
            var poet = await _context.GanjoorPoets.AsNoTracking()
                .Where(p => p.Id == page.PoetId.Value && p.Published)
                .Select(p => new
                {
                    p.Nickname,
                    HasImage = p.RImageId != null,
                    RootUrl = _context.GanjoorCategories
                        .Where(c => c.PoetId == p.Id && c.ParentId == null)
                        .OrderBy(c => c.Id)
                        .Select(c => c.FullUrl).FirstOrDefault()
                }).FirstOrDefaultAsync();

            if (poet == null)
                return null;

            return new GanjoorUserPinnedPage
            {
                PageId = page.Id,
                GanjoorPageType = page.GanjoorPageType,
                Title = page.Title,
                FullTitle = page.FullTitle,
                FullUrl = page.FullUrl,
                PoetId = page.PoetId,
                PoetName = poet.Nickname,
                PoetImageUrl = poet.HasImage &&
                    !string.IsNullOrEmpty(poet.RootUrl)
                    ? $"/api/ganjoor/poet/image{poet.RootUrl}.gif"
                    : "",
                CatId = page.CatId,
                CatType = page.CatType,
                PoemId = page.PoemId
            };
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
        public Task<RServiceResult<bool>> PinByUrlAsync(
            Guid userId, string fullUrl)
        {
            if (string.IsNullOrWhiteSpace(fullUrl) || fullUrl.Length > 450 ||
                !fullUrl.StartsWith("/") || fullUrl.StartsWith("//") ||
                fullUrl.Contains('\\'))
            {
                return Task.FromResult(new RServiceResult<bool>(false,
                    "نشانی صفحه معتبر نیست."));
            }

            return ChangePinsAsync(userId, pins => SavePinAsync(
                userId, pins, EligiblePages().Where(p => p.FullUrl == fullUrl)));
        }

        public Task<RServiceResult<bool>> PinAsync(Guid userId, int pageId)
        {
            return ChangePinsAsync(userId, pins => SavePinAsync(
                userId, pins, EligiblePages().Where(p => p.Id == pageId),
                pageId));
        }

        private async Task<RServiceResult<bool>> SavePinAsync(
            Guid userId, List<GanjoorUserPinnedPage> pins,
            IQueryable<GanjoorPage> pages, int? pageId = null)
        {
            // The common repeated PUT by ID is entirely idempotent.
            // A legacy row with no snapshot can be repaired here.
            var existing = pageId.HasValue
                ? pins.SingleOrDefault(p => p.PageId == pageId.Value)
                : null;
            if (existing != null && GanjoorPinnedPagePolicy.HasSnapshot(existing))
                return new RServiceResult<bool>(true);

            // Publication/eligibility is checked when capturing metadata.
            var snapshot = await CaptureSnapshotAsync(pages);
            if (snapshot == null || !GanjoorPinnedPagePolicy.HasSnapshot(snapshot))
            {
                return new RServiceResult<bool>(false,
                    "این صفحه قابل سنجاق کردن نیست.");
            }

            existing ??= pins.SingleOrDefault(p => p.PageId == snapshot.PageId);
            if (existing != null)
            {
                if (!GanjoorPinnedPagePolicy.HasSnapshot(existing))
                    RepairSnapshot(existing, snapshot);

                return new RServiceResult<bool>(true);
            }

            if (pins.Count >= GanjoorPinnedPagePolicy.MaxPinnedPages)
            {
                return new RServiceResult<bool>(false,
                    "تعداد سنجاق‌ها به حداکثر مجاز (۱۰۰) رسیده است.");
            }

            snapshot.Id = Guid.NewGuid();
            snapshot.UserId = userId;
            snapshot.DateTime = DateTime.UtcNow;
            _context.GanjoorUserPinnedPages.Add(snapshot);
            pins.Insert(0, snapshot);
            GanjoorPinnedPagePolicy.Renumber(pins);

            return new RServiceResult<bool>(true);
        }

        private static void RepairSnapshot(
            GanjoorUserPinnedPage pin, GanjoorUserPinnedPage snapshot)
        {
            // Preserve the record ID, user, page, order and original date.
            pin.GanjoorPageType = snapshot.GanjoorPageType;
            pin.Title = snapshot.Title;
            pin.FullTitle = snapshot.FullTitle;
            pin.FullUrl = snapshot.FullUrl;
            pin.PoetId = snapshot.PoetId;
            pin.PoetName = snapshot.PoetName;
            pin.PoetImageUrl = snapshot.PoetImageUrl;
            pin.CatId = snapshot.CatId;
            pin.CatType = snapshot.CatType;
            pin.PoemId = snapshot.PoemId;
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

            return ChangePinsAsync(userId, pins =>
            {
                if (!GanjoorPinnedPagePolicy.TryReorder(pins, pageIds))
                {
                    return Task.FromResult(new RServiceResult<bool>(false,
                        "فهرست سنجاق‌ها تغییر کرده یا معتبر نیست. " +
                        "لطفاً فهرست را دوباره بارگیری کنید."));
                }

                return Task.FromResult(new RServiceResult<bool>(true));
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
