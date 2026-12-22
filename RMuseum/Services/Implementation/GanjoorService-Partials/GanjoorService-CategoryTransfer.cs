using Microsoft.EntityFrameworkCore;
using RMuseum.DbContext;
using RMuseum.Models.Ganjoor;
using RMuseum.Models.Ganjoor.ViewModels;
using RMuseum.Utils;
using RSecurityBackend.Models.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace RMuseum.Services.Implementation
{
    public partial class GanjoorService
    {
        /// <summary>
        /// Preview a destination before changing an existing mapping.
        /// Accept a Ganjoor URL or a numeric poem ID.
        /// </summary>
        public async Task<RServiceResult<GanjoorDuplicateViewModel>>
            PreviewDuplicateDestinationAsync(int srcCatId, int destCatId,
                int srcPoemId, string target)
        {
            if (!GanjoorCategoryTransferPolicy.TryParseTarget(target,
                out var poemId, out var fullUrl))
            {
                return new RServiceResult<GanjoorDuplicateViewModel>(
                    null, "نشانی شعر گنجور یا شناسهٔ عددی آن را وارد کنید.");
            }

            var query = _context.GanjoorPoems.AsNoTracking();
            if (poemId.HasValue)
                query = query.Where(p => p.Id == poemId.Value);
            else
                query = query.Where(p => p.FullUrl == fullUrl);

            var poem = await query.Select(p => new GanjoorDuplicateViewModel
                {
                    SrcPoemId = srcPoemId,
                    DestPoemId = p.Id,
                    DestCatId = p.CatId,
                    DestPoemFullTitle = p.FullTitle,
                    DestPoemFullUrl = p.FullUrl,
                    DestPoemFirstVerse = _context.GanjoorVerses
                        .Where(v => v.PoemId == p.Id)
                        .OrderBy(v => v.VOrder).Select(v => v.Text)
                        .FirstOrDefault()
                }).FirstOrDefaultAsync();

            if (poem == null)
                return new RServiceResult<GanjoorDuplicateViewModel>(
                    null, "شعر مقصد پیدا نشد.");

            var error = await ValidateDuplicateDestinationAsync(_context,
                srcCatId, destCatId, srcPoemId, poem.DestPoemId.Value);

            return new RServiceResult<GanjoorDuplicateViewModel>(
                error == null ? poem : null, error);
        }

        /// <summary>
        /// Replace or insert a mapping within the selected destination
        /// category. The old POST endpoint still supports adding only.
        /// </summary>
        public Task<RServiceResult<bool>> SetDuplicateDestinationAsync(
            int srcCatId, int destCatId, int srcPoemId, int destPoemId)
        {
            return SaveDuplicateDestinationAsync(srcCatId, destCatId,
                srcPoemId, destPoemId, replace: true);
        }

        private async Task<RServiceResult<bool>> SaveDuplicateDestinationAsync(
            int srcCatId, int? destCatId, int srcPoemId, int destPoemId,
            bool replace)
        {
            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                // A retry must not reuse changes from a rolled-back attempt.
                _context.ChangeTracker.Clear();
                await using var tx = await _context.Database
                    .BeginTransactionAsync(IsolationLevel.Serializable);

                var actualDestCatId = await _context.GanjoorPoems
                    .AsNoTracking().Where(p => p.Id == destPoemId)
                    .Select(p => (int?)p.CatId).SingleOrDefaultAsync();
                if (!actualDestCatId.HasValue)
                    return new RServiceResult<bool>(false,
                        "شعر مقصد پیدا نشد.");

                var error = await ValidateDuplicateDestinationAsync(_context,
                    srcCatId, destCatId ?? actualDestCatId.Value,
                    srcPoemId, destPoemId);
                if (error != null)
                    return new RServiceResult<bool>(false, error);

                var existing = await _context.GanjoorDuplicates
                    .Where(p => p.SrcPoemId == srcPoemId)
                    .OrderBy(p => p.Id).ToListAsync();

                if (existing.Any(p => p.SrcCatId != srcCatId))
                    return new RServiceResult<bool>(false,
                        "برای این شعر ارتباطی از بخش دیگری ثبت شده است.");

                if (existing.Count > 0 && !replace)
                    return new RServiceResult<bool>(false,
                        $"already dupped : {existing[0].DestPoemId}");

                if (existing.Count == 0)
                {
                    _context.GanjoorDuplicates.Add(new GanjoorDuplicate
                    {
                        SrcCatId = srcCatId,
                        SrcPoemId = srcPoemId,
                        DestPoemId = destPoemId
                    });
                }
                else
                {
                    existing[0].DestPoemId = destPoemId;
                    // Repair multiple old rows for the same source, if any.
                    _context.GanjoorDuplicates.RemoveRange(existing.Skip(1));
                }

                await _context.SaveChangesAsync();
                await tx.CommitAsync();
                return new RServiceResult<bool>(true);
            });
        }

        private static async Task<string> ValidateDuplicateDestinationAsync(
            RMuseumDbContext context, int srcCatId, int destCatId,
            int srcPoemId, int destPoemId)
        {
            if (srcCatId <= 0 || destCatId <= 0 || srcCatId == destCatId)
                return "بخش مبدأ و مقصد باید متفاوت و معتبر باشند.";

            if (!await context.GanjoorPoems.AsNoTracking().AnyAsync(
                p => p.Id == srcPoemId && p.CatId == srcCatId))
                return "شعر مبدأ در بخش مبدأ انتخاب‌شده نیست.";

            if (srcPoemId == destPoemId ||
                !await context.GanjoorPoems.AsNoTracking().AnyAsync(
                    p => p.Id == destPoemId && p.CatId == destCatId))
                return "شعر مقصد در بخش مقصد انتخاب‌شده نیست.";

            if (!await context.GanjoorPages.AsNoTracking().AnyAsync(
                p => p.Id == destPoemId &&
                     p.GanjoorPageType == GanjoorPageType.PoemPage))
                return "صفحهٔ شعر مقصد پیدا نشد.";

            var usedBy = await context.GanjoorDuplicates.AsNoTracking()
                .Where(p => p.SrcCatId == srcCatId &&
                            p.DestPoemId == destPoemId &&
                            p.SrcPoemId != srcPoemId)
                .Select(p => (int?)p.SrcPoemId).FirstOrDefaultAsync();
            if (usedBy.HasValue)
                return $"این مقصد قبلاً برای شعر مبدأ {usedBy.Value} ثبت شده است.";

            return null;
        }

        /// <summary>
        /// A transfer deletes a category and its poems. Validate the
        /// entire plan, including page existence and category ownership.
        /// Called before queueing and again inside the write transaction.
        /// </summary>
        private static async Task<string> ValidateCategoryTransferAsync(
            RMuseumDbContext context, int srcCatId, int destCatId)
        {
            if (srcCatId <= 0 || destCatId <= 0 || srcCatId == destCatId)
                return "بخش مبدأ و مقصد باید متفاوت و معتبر باشند.";

            if (await context.GanjoorCategories.AsNoTracking().CountAsync(
                c => c.Id == srcCatId || c.Id == destCatId) != 2)
                return "بخش مبدأ یا مقصد پیدا نشد.";

            if (await context.GanjoorCategories.AsNoTracking().AnyAsync(
                c => c.ParentId == srcCatId))
                return "بخش مبدأ دارای زیربخش است. ابتدا تکلیف زیربخش‌ها را مشخص کنید.";

            var categoryPages = await context.GanjoorPages.AsNoTracking()
                .Where(p => p.GanjoorPageType == GanjoorPageType.CatPage &&
                    (p.CatId == srcCatId || p.CatId == destCatId))
                .Select(p => p.CatId).ToArrayAsync();
            if (categoryPages.Length != 2 ||
                !categoryPages.Contains(srcCatId) ||
                !categoryPages.Contains(destCatId))
                return "صفحهٔ معتبر بخش مبدأ یا مقصد پیدا نشد.";

            var sources = await context.GanjoorPoems.AsNoTracking()
                .Where(p => p.CatId == srcCatId)
                .Select(p => p.Id).ToArrayAsync();
            var destinations = await context.GanjoorPoems.AsNoTracking()
                .Where(p => p.CatId == destCatId)
                .Select(p => p.Id).ToArrayAsync();
            var mappings = await context.GanjoorDuplicates.AsNoTracking()
                .Where(p => p.SrcCatId == srcCatId).ToArrayAsync();

            var error = GanjoorCategoryTransferPolicy.ValidatePlan(
                srcCatId, destCatId, sources, destinations, mappings);
            if (error != null)
                return error;

            // Correlated checks avoid passing thousands of IDs as SQL
            // parameters for large categories.
            var missingSourcePage = await context.GanjoorPoems.AsNoTracking()
                .Where(p => p.CatId == srcCatId)
                .AnyAsync(p => !context.GanjoorPages.Any(page =>
                    page.Id == p.Id &&
                    page.GanjoorPageType == GanjoorPageType.PoemPage));

            var missingDestinationPage = await context.GanjoorDuplicates
                .AsNoTracking().Where(d => d.SrcCatId == srcCatId)
                .AnyAsync(d => !context.GanjoorPages.Any(page =>
                    page.Id == d.DestPoemId &&
                    page.GanjoorPageType == GanjoorPageType.PoemPage));

            if (missingSourcePage || missingDestinationPage)
                return "صفحهٔ یکی از اشعار مبدأ یا مقصد پیدا نشد.";

            return null;
        }
    }
}
