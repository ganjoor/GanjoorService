using RMuseum.Models.Ganjoor.ViewModels;
using RSecurityBackend.Models.Generic;
using System;
using System.Threading.Tasks;

namespace RMuseum.Services
{
    /// <summary>
    /// User Visits Tracking Service
    /// </summary>
    public interface IUserVisitsTrackingService
    {
        /// <summary>
        /// add record
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="poemId"></param>
        /// <returns></returns>
        Task<RServiceResult<GanjoorUserPrePoemVisitViewModel>> AddAsync(Guid userId, int poemId);

        /// <summary>
        /// delete record
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="recordId"></param>
        /// <returns></returns>
        Task<RServiceResult<bool>> DeleteAsync(Guid userId, Guid recordId);

        /// <summary>
        /// start or stop tracking user
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="start"></param>
        /// <returns></returns>
        Task<RServiceResult<bool>> SwitchTrackingAsync(Guid userId, bool start);

        /// <summary>
        /// Whether recent poems may be shown on the user's home page.
        /// </summary>
        /// <param name="userId">Authenticated user.</param>
        /// <returns>Effective display preference.</returns>
        Task<RServiceResult<bool>> GetRecentPoemsEnabledAsync(Guid userId);

        /// <summary>
        /// Change the home page display preference without deleting history.
        /// </summary>
        /// <param name="userId">Authenticated user.</param>
        /// <param name="enabled">Display recent poems.</param>
        /// <returns>Whether the preference was saved.</returns>
        Task<RServiceResult<bool>> SetRecentPoemsEnabledAsync(
            Guid userId, bool enabled);

        /// <summary>
        /// Return up to six recent poems, only when both preferences allow it.
        /// </summary>
        /// <param name="userId">Authenticated user.</param>
        /// <returns>Recent poem links.</returns>
        Task<RServiceResult<GanjoorRecentPoemViewModel[]>> GetRecentPoemsAsync(
            Guid userId);

        /// <summary>
        /// get user history
        /// </summary>
        /// <param name="paging"></param>
        /// <param name="userId"></param>
        /// <returns></returns>
        Task<RServiceResult<(PaginationMetadata PagingMeta, GanjoorUserBookmarkViewModel[] HistoryItems)>> GetUserHistoryAsync(PagingParameterModel paging, Guid userId);
    }
}
