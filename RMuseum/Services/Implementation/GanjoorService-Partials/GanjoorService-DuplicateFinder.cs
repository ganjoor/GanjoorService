using Microsoft.EntityFrameworkCore;
using RMuseum.DbContext;
using RMuseum.Models.Ganjoor;
using RSecurityBackend.Models.Generic;
using RSecurityBackend.Services.Implementation;
using System;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace RMuseum.Services.Implementation
{
    /// <summary>
    /// IGanjoorService implementation
    /// </summary>
    public partial class GanjoorService : IGanjoorService
    {
        /// <summary>
        /// Finding Category Poems Duplicates
        /// </summary>
        /// <param name="srcCatId"></param>
        /// <param name="destCatId"></param>
        /// <param name="hardTry"></param>
        /// <returns></returns>
        public RServiceResult<bool> StartFindingCategoryPoemsDuplicates(int srcCatId, int destCatId, bool hardTry)
        {
            if (srcCatId <= 0 || destCatId <= 0 || srcCatId == destCatId)
                return new RServiceResult<bool>(false,
                    "بخش مبدأ و مقصد باید متفاوت و معتبر باشند.");
            try
            {
                _backgroundTaskQueue.QueueBackgroundWorkItem
                           (
                           async token =>
                           {
                               using (RMuseumDbContext context = new RMuseumDbContext(new DbContextOptions<RMuseumDbContext>())) //this is long running job, so _context might be already been freed/collected by GC
                               {
                                   LongRunningJobProgressServiceEF jobProgressServiceEF = new LongRunningJobProgressServiceEF(context);
                                   var job = (await jobProgressServiceEF.NewJob("StartFindingCategoryPoemsDuplicates", "Query data")).Result;
                                   try
                                   {
                                       var result = await _FindCategoryPoemsDuplicates(
                                           context, srcCatId, destCatId, hardTry);
                                       context.ChangeTracker.Clear();
                                       await jobProgressServiceEF.UpdateJob(job.Id,
                                           100, "", string.IsNullOrEmpty(result.ExceptionString),
                                           result.ExceptionString ?? "");
                                   }
                                   catch (Exception exp)
                                   {
                                       context.ChangeTracker.Clear();
                                       await jobProgressServiceEF.UpdateJob(job.Id, 100, "", false, exp.ToString());
                                   }

                               }
                           });
                return new RServiceResult<bool>(true);
            }
            catch (Exception exp)
            {
                return new RServiceResult<bool>(false, exp.ToString());
            }
        }

        /// <summary>
        /// Start a validated, atomic transfer of the source category.
        /// </summary>
        /// <param name="catId">Source category ID.</param>
        /// <param name="destCatId">Destination category ID.</param>
        /// <returns></returns>
        public async Task<RServiceResult<bool>>
            StartRemovingCategoryDuplicatesAsync(int catId, int destCatId)
        {
            try
            {
                // Return actionable errors to the admin before queueing.
                var preflight = await ValidateCategoryTransferAsync(
                    _context, catId, destCatId);
                if (preflight != null)
                    return new RServiceResult<bool>(false, preflight);

                _backgroundTaskQueue.QueueBackgroundWorkItem(async token =>
                {
                    using var context = new RMuseumDbContext(
                        new DbContextOptions<RMuseumDbContext>());
                    var progress = new LongRunningJobProgressServiceEF(context);
                    var job = (await progress.NewJob(
                        $"RemoveCategoryDuplicates {catId}",
                        $"Validating and transferring to category {destCatId}"))
                        .Result;

                    string error;
                    try
                    {
                        var strategy = context.Database.CreateExecutionStrategy();
                        error = await strategy.ExecuteAsync(async () =>
                        {
                            context.ChangeTracker.Clear();
                            await using var tx = await context.Database
                                .BeginTransactionAsync(
                                    IsolationLevel.Serializable, token);

                            // The list might have changed after queueing.
                            var validation = await ValidateCategoryTransferAsync(
                                context, catId, destCatId);
                            if (validation != null)
                                return validation;

                            await ApplyCategoryTransferAsync(
                                context, catId, destCatId, token);
                            await context.SaveChangesAsync(token);
                            await tx.CommitAsync(token);
                            return (string)null;
                        });

                    }
                    catch (Exception exp)
                    {
                        error = exp.ToString();
                    }

                    // UpdateJob saves changes on its context. Only report
                    // after the transaction ends, and clear failed tracked
                    // mutations so reporting cannot save them by accident.
                    // A job-reporting error must not be reported as a
                    // rolled-back data transfer after a successful commit.
                    context.ChangeTracker.Clear();
                    await progress.UpdateJob(job.Id, 100, "",
                        error == null, error ?? "");
                });
                return new RServiceResult<bool>(true);
            }
            catch (Exception exp)
            {
                return new RServiceResult<bool>(false, exp.ToString());
            }
        }

        private static async Task ApplyCategoryTransferAsync(
            RMuseumDbContext context, int catId, int destCatId,
            System.Threading.CancellationToken token)
        {
            var dups = await context.GanjoorDuplicates
                .Where(p => p.SrcCatId == catId)
                .OrderBy(p => p.SrcPoemId).ToListAsync(token);
            var poems = await context.GanjoorPoems
                .Where(p => p.CatId == catId).ToDictionaryAsync(p => p.Id, token);

            foreach (var dup in dups)
            {
                token.ThrowIfCancellationRequested();
                var srcPoem = poems[dup.SrcPoemId];
                int destId = dup.DestPoemId.Value;

                var destPage = await context.GanjoorPages
                    .SingleAsync(p => p.Id == destId, token);
                destPage.RedirectFromFullUrl = srcPoem.FullUrl;

                var destMainPoemSection = await context.GanjoorPoemSections
                    .Where(s => s.PoemId == destId &&
                        s.SectionType == PoemSectionType.WholePoem &&
                        s.VerseType == VersePoemSectionType.First)
                    .OrderBy(s => s.Index).FirstOrDefaultAsync(token);
                if (destMainPoemSection != null &&
                    destMainPoemSection.GanjoorMetreId == null)
                {
                    var srcMainPoemSection = await context.GanjoorPoemSections
                        .AsNoTracking().Where(s => s.PoemId == srcPoem.Id &&
                            s.SectionType == PoemSectionType.WholePoem &&
                            s.VerseType == VersePoemSectionType.First &&
                            s.GanjoorMetreId != null)
                        .OrderBy(s => s.Index).FirstOrDefaultAsync(token);
                    if (srcMainPoemSection != null)
                    {
                        destMainPoemSection.GanjoorMetreId =
                            srcMainPoemSection.GanjoorMetreId;
                        var dependentSections = await context.GanjoorPoemSections
                            .Where(s => s.PoemId == destId &&
                                s.GanjoorMetreRefSectionIndex ==
                                    destMainPoemSection.Index)
                            .ToListAsync(token);
                        foreach (var section in dependentSections)
                            section.GanjoorMetreId =
                                srcMainPoemSection.GanjoorMetreId;
                    }
                }

                var comments = await context.GanjoorComments
                    .Where(c => c.PoemId == srcPoem.Id).ToListAsync(token);
                foreach (var comment in comments)
                    comment.PoemId = destId;

                var bookmarks = await context.GanjoorUserBookmarks
                    .Where(b => b.PoemId == srcPoem.Id).ToListAsync(token);
                foreach (var bookmark in bookmarks)
                    bookmark.PoemId = destId;

                var songs = await context.GanjoorPoemMusicTracks
                    .Where(m => m.PoemId == srcPoem.Id).ToListAsync(token);
                foreach (var song in songs)
                {
                    var alreadyAdded = await context.GanjoorPoemMusicTracks
                        .AnyAsync(m => m.PoemId == destId &&
                            m.TrackUrl == song.TrackUrl, token);
                    if (!alreadyAdded)
                        song.PoemId = destId;
                }

                var recitations = await context.Recitations
                    .Where(r => r.GanjoorPostId == srcPoem.Id).ToListAsync(token);
                foreach (var recitation in recitations)
                    recitation.GanjoorPostId = destId;

                var links = await context.GanjoorLinks
                    .Where(l => l.GanjoorPostId == srcPoem.Id).ToListAsync(token);
                foreach (var link in links)
                    link.GanjoorPostId = destId;

                var pins = await context.PinterestLinks
                    .Where(l => l.GanjoorPostId == srcPoem.Id).ToListAsync(token);
                foreach (var pin in pins)
                    pin.GanjoorPostId = destId;

                var corrections = await context.GanjoorPoemCorrections
                    .Include(c => c.VerseOrderText)
                    .Where(c => c.PoemId == srcPoem.Id).ToListAsync(token);
                context.RemoveRange(corrections);

                var page = await context.GanjoorPages
                    .SingleAsync(p => p.Id == srcPoem.Id &&
                        p.GanjoorPageType == GanjoorPageType.PoemPage, token);
                context.Remove(page);
            }

            // Fix up changed foreign keys before deleting the source
            // principals, so tracked dependents are not cascade-deleted.
            context.ChangeTracker.DetectChanges();
            context.RemoveRange(dups);
            context.RemoveRange(poems.Values);

            var catPage = await context.GanjoorPages.SingleAsync(
                p => p.GanjoorPageType == GanjoorPageType.CatPage &&
                    p.CatId == catId, token);
            var destCatPage = await context.GanjoorPages.SingleAsync(
                p => p.GanjoorPageType == GanjoorPageType.CatPage &&
                    p.CatId == destCatId, token);
            destCatPage.RedirectFromFullUrl = catPage.FullUrl;
            context.Remove(catPage);

            var cat = await context.GanjoorCategories
                .SingleAsync(c => c.Id == catId, token);
            context.Remove(cat);
        }

        private async Task<RServiceResult<bool>> _FindCategoryPoemsDuplicates(RMuseumDbContext context, int srcCatId, int destCatId, bool hardTry)
        {
            try
            {
                if (srcCatId <= 0 || destCatId <= 0 || srcCatId == destCatId)
                    return new RServiceResult<bool>(false,
                        "بخش مبدأ و مقصد باید متفاوت و معتبر باشند.");
                if (await context.GanjoorCategories.AsNoTracking().CountAsync(
                    c => c.Id == srcCatId || c.Id == destCatId) != 2)
                    return new RServiceResult<bool>(false,
                        "بخش مبدأ یا مقصد پیدا نشد.");
                var poems = await context.GanjoorPoems.AsNoTracking().Where(p => p.CatId == srcCatId).ToListAsync();
                var targetPoems = await context.GanjoorPoems.AsNoTracking().Where(p => p.CatId == destCatId).ToListAsync();
                var alreayFoundOnes = await context.GanjoorDuplicates.AsNoTracking().Where(p => p.SrcCatId == srcCatId).ToListAsync();
                foreach (var poem in poems)
                {
                    var sourceVerses = await context.GanjoorVerses.AsNoTracking().Where(p => p.PoemId == poem.Id).OrderBy(v => v.VOrder).ToListAsync();
                    if (alreayFoundOnes.Any(p => p.SrcPoemId == poem.Id))
                        continue;
                    var probablyTheOnes = targetPoems.Where(p => poem.GanjoorMetreId != null && p.GanjoorMetreId == poem.GanjoorMetreId && p.RhymeLetters == poem.RhymeLetters).ToList();
                    bool found = false;
                    foreach (var probable in probablyTheOnes)
                    {
                        var targetVerses = await context.GanjoorVerses.AsNoTracking().Where(p => p.PoemId == probable.Id).OrderBy(v => v.VOrder).ToListAsync();
                        foreach (var firstVerse in sourceVerses)
                        {
                            foreach (var targetVerse in targetVerses)
                            {
                                if (_AreSimilar(firstVerse.Text, targetVerse.Text, false))
                                {
                                    await StoreAutomaticDuplicateAsync(context,
                                        srcCatId, destCatId, poem.Id, probable.Id);
                                    found = true;
                                    break;
                                }
                            }
                            if (found) break;
                        }
                        
                        if (found) break;
                    }
                    if (found) continue;
                    foreach (var probable in targetPoems)
                    {
                        var targetVerses = await context.GanjoorVerses.AsNoTracking().Where(p => p.PoemId == probable.Id).OrderBy(v => v.VOrder).ToListAsync();
                        foreach (var firstVerse in sourceVerses)
                        {
                            foreach (var targetVerse in targetVerses)
                            {
                                if (_AreSimilar(firstVerse.Text, targetVerse.Text, false))
                                {
                                    await StoreAutomaticDuplicateAsync(context,
                                        srcCatId, destCatId, poem.Id, probable.Id);
                                    found = true;
                                    break;
                                }
                                break;//only compare the first verses
                            }
                            if (found) break;
                            if (!hardTry) break;
                        }
                        if (found) break;
                    }
                }
                return new RServiceResult<bool>(true);
            }
            catch (Exception exp)
            {
                return new RServiceResult<bool>(false, exp.ToString());
            }
        }

        /// <summary>
        /// Similarity search must not overwrite a manual mapping that
        /// was saved after the search started.
        /// </summary>
        private static async Task StoreAutomaticDuplicateAsync(
            RMuseumDbContext context, int srcCatId, int destCatId,
            int srcPoemId, int destPoemId)
        {
            var strategy = context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                context.ChangeTracker.Clear();
                await using var tx = await context.Database
                    .BeginTransactionAsync(IsolationLevel.Serializable);

                if (await context.GanjoorDuplicates.AsNoTracking()
                    .AnyAsync(d => d.SrcPoemId == srcPoemId))
                    return;

                if (!await context.GanjoorPoems.AsNoTracking().AnyAsync(
                    p => p.Id == srcPoemId && p.CatId == srcCatId) ||
                    !await context.GanjoorPoems.AsNoTracking().AnyAsync(
                    p => p.Id == destPoemId && p.CatId == destCatId))
                    return;

                context.GanjoorDuplicates.Add(new GanjoorDuplicate
                {
                    SrcCatId = srcCatId,
                    SrcPoemId = srcPoemId,
                    DestPoemId = destPoemId
                });
                await context.SaveChangesAsync();
                await tx.CommitAsync();
            });
        }

        private static bool _AreSimilar(string str1, string str2, bool reverse)
        {
            if (string.IsNullOrEmpty(str1) || string.IsNullOrEmpty(str2))
                return false;
            string[] words2 = str2.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int total = words2.Length;
            int found = 0;
            for (int i = 0; i < total; i++)
            {
                if (str1.IndexOf(words2[i]) != -1)
                    found++;
            }
            if (!reverse)
                return (float)found / total > 0.7f;
            return (float)found / total > 0.7f && _AreSimilar(str2, str1, false);
        }
    }
}