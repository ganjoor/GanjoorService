using Microsoft.EntityFrameworkCore;
using RMuseum.Models.Ganjoor.ViewModels;
using System.Linq;
using System.Threading.Tasks;

namespace RMuseum.Services.Implementation
{
    public partial class GanjoorService
    {
        public async Task<GanjoorSearchFacetsViewModel> GetSearchFacetsAsync()
        {
            var centuries = await _context.GanjoorCenturies.AsNoTracking()
                .Include(c => c.Poets).OrderBy(c => c.HalfCenturyOrder).ThenBy(c => c.Id).ToArrayAsync();
            var memberships = centuries.SelectMany(c => c.Poets.Where(p => p.PoetId.HasValue)
                .Select(p => new { PoetId = p.PoetId.Value, CenturyId = c.Id }))
                .ToLookup(p => p.PoetId, p => p.CenturyId);
            var poets = await _context.GanjoorPoets.AsNoTracking().Where(p => p.Published)
                .Select(p => new { p.Id, p.BirthLocationId, RegionId = p.BirthLocation == null ? (int?)null : p.BirthLocation.RegionId })
                .ToArrayAsync();
            var occupiedRegionIds = poets.Where(p => p.RegionId.HasValue).Select(p => p.RegionId.Value).Distinct().ToArray();
            return new GanjoorSearchFacetsViewModel
            {
                Centuries = centuries.Select(c => new GanjoorSearchFacet { Id = c.Id, Name = c.Name, Order = c.HalfCenturyOrder }).ToArray(),
                Regions = await _context.GanjoorGeoRegions.AsNoTracking().Where(r => occupiedRegionIds.Contains(r.Id)).OrderBy(r => r.DisplayOrder).ThenBy(r => r.Name).ThenBy(r => r.Id)
                    .Select(r => new GanjoorSearchFacet { Id = r.Id, Name = r.Name, Order = r.DisplayOrder }).ToArrayAsync(),
                Poets = poets.Select(p => new GanjoorSearchPoetFacet { Id = p.Id, BirthLocationId = p.BirthLocationId,
                    RegionId = p.RegionId, CenturyIds = memberships[p.Id].Distinct().ToArray() }).ToArray()
            };
        }
    }
}
