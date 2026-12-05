using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RMuseum.Models.Auth.Memory;
using RMuseum.Models.Ganjoor;
using RSecurityBackend.Models.Auth.Memory;
using System.Threading.Tasks;

namespace RMuseum.Controllers
{
    public partial class GeoLocationController
    {
        [HttpGet("region-recommendation")]
        [Authorize(Policy = RMuseumSecurableItem.GanjoorEntityShortName + ":" + SecurableItem.ModifyOperationShortName)]
        public async Task<IActionResult> SuggestRegionAsync(double latitude, double longitude)
        {
            var res = await _locationService.SuggestRegionAsync(latitude, longitude);
            if (!string.IsNullOrEmpty(res.ExceptionString)) return BadRequest(res.ExceptionString);
            return Ok(new { regionId = res.Result });
        }

        [HttpGet("regions")]
        [AllowAnonymous]
        public async Task<IActionResult> GetRegionsAsync()
        {
            var res = await _locationService.GetRegionsAsync();
            if (!string.IsNullOrEmpty(res.ExceptionString)) return BadRequest(res.ExceptionString);
            return Ok(res.Result);
        }

        [HttpPost("regions")]
        [Authorize(Policy = RMuseumSecurableItem.GanjoorEntityShortName + ":" + SecurableItem.ModifyOperationShortName)]
        public async Task<IActionResult> AddRegionAsync([FromBody] GanjoorGeoRegion region)
        {
            if (ReadOnlyMode) return BadRequest("سایت در حالت فقط خواندنی است.");
            var res = await _locationService.SaveRegionAsync(region, true);
            if (!string.IsNullOrEmpty(res.ExceptionString)) return BadRequest(res.ExceptionString);
            return Ok(res.Result);
        }

        [HttpPut("regions")]
        [Authorize(Policy = RMuseumSecurableItem.GanjoorEntityShortName + ":" + SecurableItem.ModifyOperationShortName)]
        public async Task<IActionResult> UpdateRegionAsync([FromBody] GanjoorGeoRegion region)
        {
            if (ReadOnlyMode) return BadRequest("سایت در حالت فقط خواندنی است.");
            var res = await _locationService.SaveRegionAsync(region, false);
            if (!string.IsNullOrEmpty(res.ExceptionString)) return BadRequest(res.ExceptionString);
            return Ok(res.Result);
        }

        [HttpDelete("regions/{id:int}")]
        [Authorize(Policy = RMuseumSecurableItem.GanjoorEntityShortName + ":" + SecurableItem.ModifyOperationShortName)]
        public async Task<IActionResult> DeleteRegionAsync(int id)
        {
            if (ReadOnlyMode) return BadRequest("سایت در حالت فقط خواندنی است.");
            var res = await _locationService.DeleteRegionAsync(id);
            if (!string.IsNullOrEmpty(res.ExceptionString)) return BadRequest(res.ExceptionString);
            return Ok(res.Result);
        }

        [HttpPut("region-assignment")]
        [Authorize(Policy = RMuseumSecurableItem.GanjoorEntityShortName + ":" + SecurableItem.ModifyOperationShortName)]
        public async Task<IActionResult> AssignRegionAsync([FromBody] GanjoorGeoRegionAssignment assignment)
        {
            if (ReadOnlyMode) return BadRequest("سایت در حالت فقط خواندنی است.");
            var res = await _locationService.AssignRegionAsync(assignment);
            if (!string.IsNullOrEmpty(res.ExceptionString)) return BadRequest(res.ExceptionString);
            return Ok(res.Result);
        }
    }
}
