using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using RMuseum.Models.Ganjoor.ViewModels;
using RMuseum.Services;
using RSecurityBackend.Models.Generic;
using System;
using System.Linq;
using System.Net;
using System.Threading.Tasks;

namespace RMuseum.Controllers
{
    /// <summary>
    /// user visits tracking controller
    /// </summary>
    [Produces("application/json")]
    [Route("api/tracking")]
    public class UserVisitsTrackingController : Controller
    {
        /// <summary>
        /// get user history
        /// </summary>
        /// <param name="paging"></param>
        /// <returns></returns>
        [HttpGet]
        [Authorize]
        [ProducesResponseType((int)HttpStatusCode.OK, Type = typeof(GanjoorUserBookmarkViewModel[]))]
        [ProducesResponseType((int)HttpStatusCode.BadRequest, Type = typeof(string))]
        public async Task<IActionResult> GetUserHistoryAsync(PagingParameterModel paging)
        {
            var loggedOnUserId = new Guid(User.Claims.FirstOrDefault(c => c.Type == "UserId").Value);
            var res = await _userVisitsTrackingService.GetUserHistoryAsync(paging, loggedOnUserId);
            if (!string.IsNullOrEmpty(res.ExceptionString))
                return BadRequest(res.ExceptionString);
            // Paging Header
            HttpContext.Response.Headers.Append("paging-headers", JsonConvert.SerializeObject(res.Result.PagingMeta));

            return Ok(res.Result.HistoryItems);
        }

        /// <summary>
        /// Get the signed-in user's recent poem links for the home page.
        /// </summary>
        /// <returns>Up to six links, or an empty array.</returns>
        [HttpGet("recent")]
        [Authorize]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        [ProducesResponseType(typeof(GanjoorRecentPoemViewModel[]), 200)]
        public async Task<IActionResult> GetRecentPoemsAsync()
        {
            if (!Guid.TryParse(User.FindFirst("UserId")?.Value, out var userId)
                || userId == Guid.Empty)
                return Unauthorized();

            var result = await _userVisitsTrackingService
                .GetRecentPoemsAsync(userId);
            return string.IsNullOrEmpty(result.ExceptionString)
                ? Ok(result.Result)
                : BadRequest(result.ExceptionString);
        }

        /// <summary>
        /// Get the effective home page history display setting.
        /// </summary>
        /// <returns>Whether recent poems are enabled.</returns>
        [HttpGet("recent/enabled")]
        [Authorize]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> GetRecentPoemsEnabledAsync()
        {
            if (!Guid.TryParse(User.FindFirst("UserId")?.Value, out var userId)
                || userId == Guid.Empty)
                return Unauthorized();

            var result = await _userVisitsTrackingService
                .GetRecentPoemsEnabledAsync(userId);
            return string.IsNullOrEmpty(result.ExceptionString)
                ? Ok(result.Result)
                : BadRequest(result.ExceptionString);
        }

        /// <summary>
        /// Set the home page history display setting.
        /// </summary>
        /// <param name="enabled">Display recent poems.</param>
        /// <returns>Whether the preference was saved.</returns>
        [HttpPut("recent/enabled")]
        [Authorize]
        public async Task<IActionResult> SetRecentPoemsEnabledAsync(
            [FromBody] bool? enabled)
        {
            if (!Guid.TryParse(User.FindFirst("UserId")?.Value, out var userId)
                || userId == Guid.Empty)
                return Unauthorized();
            if (!ModelState.IsValid || !enabled.HasValue)
                return BadRequest("مقدار تنظیم معتبر نیست.");

            var result = await _userVisitsTrackingService
                .SetRecentPoemsEnabledAsync(userId, enabled.Value);
            return string.IsNullOrEmpty(result.ExceptionString)
                ? Ok(result.Result)
                : BadRequest(result.ExceptionString);
        }

        /// <summary>
        /// add a user history track
        /// </summary>
        /// <param name="poemId"></param>
        /// <returns>GanjoorUserPrePoemVisitViewModel(LastVisit, TotalVisits)</returns>
        [HttpPost]
        [Authorize]
        [ProducesResponseType((int)HttpStatusCode.OK, Type = typeof(GanjoorUserPrePoemVisitViewModel))]
        [ProducesResponseType((int)HttpStatusCode.BadRequest, Type = typeof(string))]
        [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
        public async Task<IActionResult> AddAsync([FromBody] int poemId)
        {
            Guid loggedOnUserId = new Guid(User.Claims.FirstOrDefault(c => c.Type == "UserId").Value);
            var res = await _userVisitsTrackingService.AddAsync(loggedOnUserId, poemId);
            if (!string.IsNullOrEmpty(res.ExceptionString))
                return BadRequest(res.ExceptionString);
            return Ok(res.Result);
        }

        /// <summary>
        /// delete a user history track
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>

        [HttpDelete("{id}")]
        [Authorize]
        [ProducesResponseType((int)HttpStatusCode.OK, Type = typeof(bool))]
        [ProducesResponseType((int)HttpStatusCode.BadRequest, Type = typeof(string))]
        [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
        public async Task<IActionResult> DeleteAsync(Guid id)
        {
            Guid loggedOnUserId = new Guid(User.Claims.FirstOrDefault(c => c.Type == "UserId").Value);
            var res = await _userVisitsTrackingService.DeleteAsync(loggedOnUserId, id);
            if (!string.IsNullOrEmpty(res.ExceptionString))
                return BadRequest(res.ExceptionString);
            return Ok(res.Result);
        }

        /// <summary>
        /// start or stop tracking user
        /// </summary>
        /// <param name="start"></param>
        /// <returns></returns>
        [HttpPut]
        [Authorize]
        [ProducesResponseType((int)HttpStatusCode.OK, Type = typeof(bool))]
        [ProducesResponseType((int)HttpStatusCode.BadRequest, Type = typeof(string))]
        [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
        public async Task<IActionResult> SwitchTrackingAsync([FromBody] bool start)
        {
            Guid loggedOnUserId = new Guid(User.Claims.FirstOrDefault(c => c.Type == "UserId").Value);
            var res = await _userVisitsTrackingService.SwitchTrackingAsync(loggedOnUserId, start);
            if (!string.IsNullOrEmpty(res.ExceptionString))
                return BadRequest(res.ExceptionString);
            return Ok(res.Result);
        }

        /// <summary>
        /// User Visits Tracking Service
        /// </summary>
        protected readonly IUserVisitsTrackingService _userVisitsTrackingService;

        /// <summary>
        /// constructor
        /// </summary>
        /// <param name="userVisitsTrackingService"></param>
        public UserVisitsTrackingController(IUserVisitsTrackingService userVisitsTrackingService)
        {
            _userVisitsTrackingService = userVisitsTrackingService;
        }
    }
}
