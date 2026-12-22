using RMuseum.Models.Ganjoor.ViewModels;
using RSecurityBackend.Models.Generic;
using System;
using System.Threading.Tasks;

namespace RMuseum.Services
{
    /// <summary>
    /// Manage personal pinned pages for the authenticated user.
    /// </summary>
    public interface IGanjoorPinnedPageService
    {
        Task<RServiceResult<GanjoorUserPinnedPageViewModel[]>> GetAsync(
            Guid userId);

        Task<RServiceResult<bool>> IsPinnedAsync(Guid userId, int pageId);

        Task<RServiceResult<bool>> PinAsync(Guid userId, int pageId);

        /// <summary>Pin a page by its canonical URL, without loading its content.</summary>
        Task<RServiceResult<bool>> PinByUrlAsync(Guid userId, string fullUrl);

        Task<RServiceResult<bool>> UnpinAsync(Guid userId, int pageId);

        /// <summary>
        /// Save the complete order of pinned IDs with stored display metadata.
        /// Legacy incomplete pins retain their positions.
        /// </summary>
        Task<RServiceResult<bool>> ReorderAsync(Guid userId, int[] pageIds);
    }
}
