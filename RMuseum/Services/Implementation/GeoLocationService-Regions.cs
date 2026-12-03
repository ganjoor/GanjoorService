using Microsoft.EntityFrameworkCore;
using RMuseum.Models.Ganjoor;
using RSecurityBackend.Models.Generic;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace RMuseum.Services.Implementation
{
    public partial class GeoLocationService
    {
        public async Task<RServiceResult<GanjoorGeoRegion[]>> GetRegionsAsync()
        {
            try { return new RServiceResult<GanjoorGeoRegion[]>(await _context.GanjoorGeoRegions.AsNoTracking().OrderBy(r => r.DisplayOrder).ThenBy(r => r.Name).ThenBy(r => r.Id).ToArrayAsync()); }
            catch (Exception ex) { return new RServiceResult<GanjoorGeoRegion[]>(null, ex.ToString()); }
        }

        public async Task<RServiceResult<GanjoorGeoRegion>> SaveRegionAsync(GanjoorGeoRegion region, bool create)
        {
            try
            {
                if (region == null || string.IsNullOrWhiteSpace(region.Name) || (create ? region.Id != 0 : region.Id <= 0))
                    return new RServiceResult<GanjoorGeoRegion>(null, "اطلاعات ناحیه نامعتبر است.");
                await using var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                var name = region.Name.Trim();
                if (await _context.GanjoorGeoRegions.AnyAsync(r => r.Name == name && r.Id != region.Id))
                    return new RServiceResult<GanjoorGeoRegion>(null, "نام ناحیه تکراری است.");
                var parents = await _context.GanjoorGeoRegions.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.ParentId);
                var seen = new HashSet<int> { region.Id };
                var parent = region.ParentId;
                while (parent.HasValue)
                {
                    if (!seen.Add(parent.Value) || !parents.TryGetValue(parent.Value, out var next))
                        return new RServiceResult<GanjoorGeoRegion>(null, "ناحیهٔ والد نامعتبر است.");
                    parent = next;
                }
                var entity = create ? new GanjoorGeoRegion() : await _context.GanjoorGeoRegions.FindAsync(region.Id);
                if (entity == null) return new RServiceResult<GanjoorGeoRegion>(null, "ناحیه یافت نشد.");
                entity.Name = name;
                entity.Description = region.Description;
                entity.ParentId = region.ParentId;
                entity.DisplayOrder = region.DisplayOrder;
                if (create) _context.GanjoorGeoRegions.Add(entity);
                await _context.SaveChangesAsync();
                await tx.CommitAsync();
                return new RServiceResult<GanjoorGeoRegion>(entity);
            }
            catch (Exception ex) { return new RServiceResult<GanjoorGeoRegion>(null, ex.ToString()); }
        }

        public async Task<RServiceResult<bool>> DeleteRegionAsync(int id)
        {
            try
            {
                var entity = await _context.GanjoorGeoRegions.FindAsync(id);
                if (entity == null) return new RServiceResult<bool>(false, "ناحیه یافت نشد.");
                if (await _context.GanjoorGeoLocations.AnyAsync(l => l.RegionId == id) || await _context.GanjoorGeoRegions.AnyAsync(r => r.ParentId == id))
                    return new RServiceResult<bool>(false, "ناحیه دارای مکان یا زیرناحیه است.");
                _context.GanjoorGeoRegions.Remove(entity);
                await _context.SaveChangesAsync();
                return new RServiceResult<bool>(true);
            }
            catch (Exception ex) { return new RServiceResult<bool>(false, ex.ToString()); }
        }

        public async Task<RServiceResult<bool>> AssignRegionAsync(GanjoorGeoRegionAssignment assignment)
        {
            try
            {
                if (assignment?.LocationIds == null || assignment.LocationIds.Length == 0 || assignment.LocationIds.Length > 1000)
                    return new RServiceResult<bool>(false, "فهرست مکان‌ها نامعتبر است.");
                if (assignment.RegionId.HasValue && !await _context.GanjoorGeoRegions.AnyAsync(r => r.Id == assignment.RegionId.Value))
                    return new RServiceResult<bool>(false, "ناحیه یافت نشد.");
                var ids = assignment.LocationIds.Distinct().ToArray();
                var locations = await _context.GanjoorGeoLocations.Where(l => ids.Contains(l.Id)).ToArrayAsync();
                if (locations.Length != ids.Length) return new RServiceResult<bool>(false, "یک یا چند مکان یافت نشد.");
                foreach (var location in locations) location.RegionId = assignment.RegionId;
                await _context.SaveChangesAsync();
                return new RServiceResult<bool>(true);
            }
            catch (Exception ex) { return new RServiceResult<bool>(false, ex.ToString()); }
        }
    }
}
