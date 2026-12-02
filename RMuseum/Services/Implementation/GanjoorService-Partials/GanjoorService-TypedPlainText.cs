using Microsoft.EntityFrameworkCore;
using RMuseum.DbContext;
using RMuseum.Models.Ganjoor;
using RSecurityBackend.Models.Generic;
using RSecurityBackend.Services.Implementation;
using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Collections.Generic;

namespace RMuseum.Services.Implementation
{
    public partial class GanjoorService
    {
        // Keep the legacy title and ordering semantics at each existing call site.
        private static void UpdatePoemSearchableTexts(GanjoorPoem poem, List<GanjoorVerse> verses, string title = null)
        {
            poem.PlainText = PreparePlainText(verses, title);
            PoemTypedSearchText.Update(poem, verses);
        }
        private static int _typedPlainTextJobQueued;

        /// <summary>Queue a resumable regeneration of classified searchable text only.</summary>
        public RServiceResult<bool> RegenerateTypedPlainTexts(int catId = 0, int batchSize = 500, bool force = false)
        {
            if (catId < 0 || batchSize < 1 || batchSize > 1000)
                return new RServiceResult<bool>(false, "Invalid category or batch size (1-1000).");
            if (Interlocked.CompareExchange(ref _typedPlainTextJobQueued, 1, 0) != 0)
                return new RServiceResult<bool>(false, "A typed plain text job is already queued or running.");

            try
            {
                _backgroundTaskQueue.QueueBackgroundWorkItem(async token =>
                {
                    try
                    {
                        using var progressContext = new RMuseumDbContext(new DbContextOptions<RMuseumDbContext>());
                        using var context = new RMuseumDbContext(new DbContextOptions<RMuseumDbContext>());
                        var progress = new LongRunningJobProgressServiceEF(progressContext);
                        var job = (await progress.NewJob($"RegenerateTypedPlainTexts {catId}", "Query data")).Result;
                        try
                        {
                            if (catId != 0 && !await context.GanjoorCategories.AnyAsync(c => c.Id == catId, token))
                                throw new ArgumentException("Category not found.");

                            var candidates = context.GanjoorPoems.AsNoTracking().Where(p => catId == 0 || p.CatId == catId);
                            if (!force)
                                candidates = candidates.Where(p => p.PlainTextTraditionalVerse == null || p.PlainTextProse == null || p.PlainTextFreeVerse == null);

                            int total = await candidates.CountAsync(token);
                            int processed = 0;
                            int? lastId = null;
                            while (true)
                            {
                                token.ThrowIfCancellationRequested();
                                int[] ids;
                                // Hold read locks on the selected poems and their verse ranges until
                                // the derived fields are committed. A conflicting editorial write
                                // must wait or SQL Server will abort one transaction as a deadlock.
                                await using (var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, token))
                                {
                                    var batch = candidates;
                                    if (lastId.HasValue)
                                        batch = batch.Where(p => p.Id > lastId.Value);
                                    ids = await batch.OrderBy(p => p.Id).Select(p => p.Id).Take(batchSize).ToArrayAsync(token);
                                    if (ids.Length == 0)
                                        break;

                                    var verses = await context.GanjoorVerses.AsNoTracking()
                                        .Where(v => ids.Contains(v.PoemId))
                                        .Select(v => new GanjoorVerse { PoemId = v.PoemId, VOrder = v.VOrder, VersePosition = v.VersePosition, Text = v.Text })
                                        .ToListAsync(token);
                                    var byPoem = verses.ToLookup(v => v.PoemId);
                                    foreach (int id in ids)
                                    {
                                        var poem = new GanjoorPoem { Id = id };
                                        PoemTypedSearchText.Update(poem, byPoem[id]);
                                        var entry = context.GanjoorPoems.Attach(poem);
                                        entry.Property(p => p.PlainTextTraditionalVerse).IsModified = true;
                                        entry.Property(p => p.PlainTextProse).IsModified = true;
                                        entry.Property(p => p.PlainTextFreeVerse).IsModified = true;
                                    }
                                    await context.SaveChangesAsync(token);
                                    await transaction.CommitAsync(token);
                                }
                                context.ChangeTracker.Clear();
                                lastId = ids[^1];
                                processed += ids.Length;
                                int percent = total == 0 ? 0 : (int)Math.Min(99L, 100L * processed / total);
                                await progress.UpdateJob(job.Id, percent, $"Processed {processed}/{total}; last poem {lastId}");
                            }
                            await progress.UpdateJob(job.Id, 100, $"Processed {processed} poems", true);
                        }
                        catch (Exception exp)
                        {
                            await progress.UpdateJob(job.Id, 100, "", false, exp.ToString());
                        }
                    }
                    finally
                    {
                        Interlocked.Exchange(ref _typedPlainTextJobQueued, 0);
                    }
                });
                return new RServiceResult<bool>(true);
            }
            catch (Exception exp)
            {
                Interlocked.Exchange(ref _typedPlainTextJobQueued, 0);
                return new RServiceResult<bool>(false, exp.ToString());
            }
        }
    }
}
