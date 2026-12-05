using RMuseum.Models.Ganjoor;
using RSecurityBackend.Models.Generic;
using System.Threading.Tasks;

namespace RMuseum.Services
{
    /// <summary>
    /// geo location service
    /// </summary>
    public interface IGeoLocationService
    {
        /// <summary>
        /// add new location
        /// </summary>
        /// <param name="name"></param>
        /// <param name="x"></param>
        /// <param name="y"></param>
        /// <param name="regionId">Optional approved geographical region ID.</param>
        /// <returns></returns>
       Task<RServiceResult<GanjoorGeoLocation>> AddLocationAsync(string name, double x, double y, int? regionId = null);

        /// <summary>
        /// update an existing location
        /// </summary>
        /// <param name="updated"></param>
        /// <returns></returns>
        Task<RServiceResult<bool>> UpdateLocationAsync(GanjoorGeoLocation updated);

        /// <summary>
        /// delete location
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        Task<RServiceResult<bool>> DeleteLocationAsync(int id);

        /// <summary>
        /// get location by id
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        Task<RServiceResult<GanjoorGeoLocation>> GetLocationAsync(int id);

        /// <summary>
        /// get all locations
        /// </summary>
        /// <returns></returns>
        Task<RServiceResult<GanjoorGeoLocation[]>> GetLocationsAsync();
        Task<RServiceResult<int?>> SuggestRegionAsync(double latitude, double longitude);
        Task<RServiceResult<GanjoorGeoRegion[]>> GetRegionsAsync();
        Task<RServiceResult<GanjoorGeoRegion>> SaveRegionAsync(GanjoorGeoRegion region, bool create);
        Task<RServiceResult<bool>> DeleteRegionAsync(int id);
        Task<RServiceResult<bool>> AssignRegionAsync(GanjoorGeoRegionAssignment assignment);
    }
}
