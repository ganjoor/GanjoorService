using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using RSecurityBackend.Models.Generic;

namespace RMuseum.Services.Implementation
{
    public partial class GeoLocationService
    {
        public const double RegionRecommendationDistanceKm = 100;

        public async Task<RServiceResult<int?>> SuggestRegionAsync(double latitude, double longitude)
        {
            if (!ValidCoordinates(latitude, longitude))
                return new RServiceResult<int?>(null, "مختصات نامعتبر است.");
            try
            {
                var locations = await _context.GanjoorGeoLocations.AsNoTracking()
                    .Where(l => l.RegionId != null).ToArrayAsync();
                var nearest = locations.Where(l => ValidCoordinates(l.Latitude, l.Longitude))
                    .Select(l => new { l.Id, l.RegionId, Distance = RegionDistance(latitude, longitude, l.Latitude, l.Longitude) })
                    .OrderBy(l => l.Distance).ThenBy(l => l.Id).Take(3).ToArray();
                return new RServiceResult<int?>(nearest.Length == 3 && nearest[2].Distance <= RegionRecommendationDistanceKm
                    && nearest.All(l => l.RegionId == nearest[0].RegionId) ? nearest[0].RegionId : null);
            }
            catch (Exception ex) { return new RServiceResult<int?>(null, ex.ToString()); }
        }

        private static bool ValidCoordinates(double lat, double lng) =>
            double.IsFinite(lat) && double.IsFinite(lng) && Math.Abs(lat) <= 90 && Math.Abs(lng) <= 180;

        private static double RegionDistance(double lat, double lng, double otherLat, double otherLng)
        {
            const double rad = Math.PI / 180;
            double a = Math.Pow(Math.Sin((otherLat - lat) * rad / 2), 2)
                + Math.Cos(lat * rad) * Math.Cos(otherLat * rad) * Math.Pow(Math.Sin((otherLng - lng) * rad / 2), 2);
            return 12742 * Math.Asin(Math.Sqrt(Math.Clamp(a, 0, 1)));
        }
    }
}
