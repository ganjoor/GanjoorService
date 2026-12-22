using Microsoft.EntityFrameworkCore;
using RMuseum.DbContext;
using RMuseum.Models.Ganjoor;
using RMuseum.Models.Ganjoor.ViewModels;
using RSecurityBackend.Models.Generic;
using RSecurityBackend.Services;
using RSecurityBackend.Services.Implementation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace RMuseum.Services.Implementation
{
    /// <summary>
    /// User Visits Tracking Service Implementation
    /// </summary>
    public class UserVisitsTrackingService : IUserVisitsTrackingService
    {
        /// <summary>
        /// add record
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="poemId"></param>
        /// <returns>previous visit date/time if any</returns>
        public async Task<RServiceResult<GanjoorUserPrePoemVisitViewModel>> AddAsync(Guid userId, int poemId)
        {
            bool keepHistory = false;
            var kRes = await _optionsService.GetValueAsync("KeepHistory", userId, null);
            if (!string.IsNullOrEmpty(kRes.Result))
                bool.TryParse(kRes.Result, out keepHistory);
            if (!keepHistory)
                return new RServiceResult<GanjoorUserPrePoemVisitViewModel>(new GanjoorUserPrePoemVisitViewModel()
                {
                    LastVisit = null,
                    TotalVisits = 0,
                    KeepTrack = keepHistory,
                });

            
            var oldTracks = await _context.GanjoorUserPoemVisits.Where(v => v.PoemId == poemId && v.UserId == userId).ToArrayAsync();
            int count = oldTracks.Any() ? Math.Max(oldTracks.Last().Counter, 1) : 0;
            DateTime? preVisit = oldTracks.Any() ? oldTracks.Last().DateTime : null;
            _context.RemoveRange(oldTracks);
            await _context.SaveChangesAsync();

            count++;

            GanjoorUserPoemVisit visit = new GanjoorUserPoemVisit()
            {
                UserId = userId,
                PoemId = poemId,
                DateTime = DateTime.Now,
                Counter = count,
            };

            _context.Add(visit);
            await _context.SaveChangesAsync();

            return new RServiceResult<GanjoorUserPrePoemVisitViewModel>
                (
                new GanjoorUserPrePoemVisitViewModel()
                {
                    LastVisit = preVisit,
                    TotalVisits = count,
                    KeepTrack= keepHistory,
                }
                );
        }

        /// <summary>
        /// delete record
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="recordId"></param>
        /// <returns></returns>
        public async Task<RServiceResult<bool>> DeleteAsync(Guid userId, Guid recordId)
        {
            var rec = await _context.GanjoorUserPoemVisits.Where(v => v.UserId == userId && v.Id == recordId).SingleOrDefaultAsync();//userId is not needed but it is added to prevent accidental delete of other users data
            if(rec == null)
                return new RServiceResult<bool>(false, "record not found!");
            _context.Remove(rec);
            await _context.SaveChangesAsync();
            return new RServiceResult<bool>(true);
        }



        /// <summary>
        /// start or stop tracking user
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="start"></param>
        /// <returns></returns>
        public async Task<RServiceResult<bool>> SwitchTrackingAsync(Guid userId, bool start)
        {
            var res = await _optionsService.SetAsync("KeepHistory", start.ToString(), userId, null);
            if (!string.IsNullOrEmpty(res.ExceptionString))
                return new RServiceResult<bool>(false, res.ExceptionString);
            if(!start)
            {
                try
                {
                    var recs = await _context.GanjoorUserPoemVisits.Where(v => v.UserId == userId).ToArrayAsync();
                    _context.RemoveRange(recs);
                    await _context.SaveChangesAsync();
                }
                catch (Exception exp)
                {
                    return new RServiceResult<bool>(false, exp.ToString());
                }
            }
            return new RServiceResult<bool>(true);
        }

        private const string RecentPoemsOption = "ShowRecentPoemsOnHome";
        private const int RecentPoemsLimit = 6;

        private async Task<bool> IsOptionEnabledAsync(
            string option, Guid userId)
        {
            var result = await _optionsService.GetValueAsync(
                option, userId, null);
            return string.IsNullOrEmpty(result.ExceptionString) &&
                bool.TryParse(result.Result, out bool enabled) && enabled;
        }

        /// <inheritdoc />
        public async Task<RServiceResult<bool>> GetRecentPoemsEnabledAsync(
            Guid userId)
        {
            if (userId == Guid.Empty ||
                !await IsOptionEnabledAsync("KeepHistory", userId))
                return new RServiceResult<bool>(false);

            return new RServiceResult<bool>(
                await IsOptionEnabledAsync(RecentPoemsOption, userId));
        }

        /// <inheritdoc />
        public async Task<RServiceResult<bool>> SetRecentPoemsEnabledAsync(
            Guid userId, bool enabled)
        {
            if (userId == Guid.Empty)
                return new RServiceResult<bool>(false, "شناسهٔ کاربر معتبر نیست.");

            if (enabled &&
                !await IsOptionEnabledAsync("KeepHistory", userId))
                return new RServiceResult<bool>(false,
                    "ابتدا ذخیرهٔ تاریخچهٔ بازدیدها را فعال کنید.");

            var result = await _optionsService.SetAsync(
                RecentPoemsOption, enabled.ToString(), userId, null);
            return new RServiceResult<bool>(
                string.IsNullOrEmpty(result.ExceptionString),
                result.ExceptionString);
        }

        /// <summary>
        /// Select only the six latest visits and their link metadata.
        /// Do not load poem text, verse collections, or user information.
        /// </summary>
        /// <param name="visits">History records.</param>
        /// <param name="userId">Authenticated user.</param>
        /// <returns>Bounded query for recent poem links.</returns>
        public static IQueryable<GanjoorRecentPoemViewModel> RecentPoemsQuery(
            IQueryable<GanjoorUserPoemVisit> visits, Guid userId)
        {
            return visits
                .Where(v => v.UserId == userId &&
                    v.Poem != null && v.Poem.Cat != null &&
                    v.Poem.Cat.Poet != null && v.Poem.Cat.Poet.Published)
                .OrderByDescending(v => v.DateTime)
                .ThenByDescending(v => v.Id)
                .Take(RecentPoemsLimit)
                .Select(v => new GanjoorRecentPoemViewModel
                {
                    PoemId = v.PoemId,
                    FullTitle = v.Poem.FullTitle,
                    FullUrl = v.Poem.FullUrl
                });
        }

        /// <inheritdoc />
        public async Task<RServiceResult<GanjoorRecentPoemViewModel[]>>
            GetRecentPoemsAsync(Guid userId)
        {
            var preference = await GetRecentPoemsEnabledAsync(userId);
            if (!preference.Result)
                return new RServiceResult<GanjoorRecentPoemViewModel[]>(
                    Array.Empty<GanjoorRecentPoemViewModel>());

            var items = await RecentPoemsQuery(
                _context.GanjoorUserPoemVisits.AsNoTracking(), userId)
                .ToArrayAsync();

            // Normally AddAsync keeps one record per user and poem.
            // Concurrent visits may produce duplicates; suppress them here.
            return new RServiceResult<GanjoorRecentPoemViewModel[]>(
                items.DistinctBy(item => item.PoemId).ToArray());
        }

        /// <summary>
        /// get user history
        /// </summary>
        /// <param name="paging"></param>
        /// <param name="userId"></param>
        /// <returns></returns>
        public async Task<RServiceResult<(PaginationMetadata PagingMeta, GanjoorUserBookmarkViewModel[] HistoryItems)>> GetUserHistoryAsync(PagingParameterModel paging, Guid userId)
        {
            var source =
                 _context.GanjoorUserPoemVisits
                 .Include(b => b.Poem).ThenInclude(p => p.Cat).ThenInclude(c => c.Poet)
                 .Where(b => b.UserId == userId)
                .OrderByDescending(b => b.DateTime)
                .AsQueryable();

            (PaginationMetadata PagingMeta, GanjoorUserPoemVisit[] HistoryItems) historiesPage =
                await QueryablePaginator<GanjoorUserPoemVisit>.Paginate(source, paging);


            List<GanjoorUserBookmarkViewModel> result = new List<GanjoorUserBookmarkViewModel>();
            foreach (var historyItem in historiesPage.HistoryItems)
            {
                var verses = await _context.GanjoorVerses.AsNoTracking().Where(v => v.PoemId == historyItem.PoemId && v.CoupletIndex == 0).OrderBy(v => v.VOrder).ToListAsync();
                result.Add
                    (
                    new GanjoorUserBookmarkViewModel()
                    {
                        Id = historyItem.Id,
                        PoetName = historyItem.Poem.Cat.Poet.Nickname,
                        PoetImageUrl = $"{WebServiceUrl.Url}{$"/api/ganjoor/poet/image/{historyItem.Poem.FullUrl.Substring(1, historyItem.Poem.FullUrl.IndexOf('/', 1) - 1)}.gif"}",
                        PoemFullTitle = historyItem.Poem.FullTitle,
                        PoemFullUrl = historyItem.Poem.FullUrl,
                        CoupletIndex = 0,
                        VerseText = verses.Count == 0 ? "" : verses[0].Text,
                        Verse2Text = verses.Count < 2 ? "" : verses[1].Text,
                        DateTime = historyItem.DateTime
                    }
                    );
            }
            
            return new RServiceResult<(PaginationMetadata PagingMeta, GanjoorUserBookmarkViewModel[] HistoryItems)>
                ((historiesPage.PagingMeta, result.ToArray()));
        }


        /// <summary>
        /// options service
        /// </summary>

        protected readonly IRGenericOptionsService _optionsService;

        /// <summary>
        /// Database Context
        /// </summary>
        protected readonly RMuseumDbContext _context;

        /// <summary>
        /// constructor
        /// </summary>
        /// <param name="context"></param>
        /// <param name="optionsService"></param>
        public UserVisitsTrackingService(RMuseumDbContext context, IRGenericOptionsService optionsService)
        {
            _context = context;
            _optionsService = optionsService;
        }
    }
}
