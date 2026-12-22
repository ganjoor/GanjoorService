using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RMuseum.Models.Ganjoor.ViewModels;
using RMuseum.Services;
using System;
using System.Threading.Tasks;

namespace RMuseum.Controllers
{
    /// <summary>
    /// Personal shortcuts for the signed-in user.
    /// </summary>
    [Authorize]
    [Produces("application/json")]
    [Route("api/pins")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class GanjoorPinnedPageController : Controller
    {
        private readonly IGanjoorPinnedPageService _service;

        public GanjoorPinnedPageController(IGanjoorPinnedPageService service)
        {
            _service = service;
        }

        private bool TryGetUserId(out Guid userId)
        {
            return Guid.TryParse(User.FindFirst("UserId")?.Value, out userId)
                && userId != Guid.Empty;
        }

        /// <summary>
        /// Get the signed-in user's pinned pages, in display order.
        /// </summary>
        [HttpGet]
        [ProducesResponseType(typeof(GanjoorUserPinnedPageViewModel[]), 200)]
        public async Task<IActionResult> GetAsync()
        {
            if (!TryGetUserId(out var userId))
                return Unauthorized();

            var result = await _service.GetAsync(userId);
            if (!string.IsNullOrEmpty(result.ExceptionString))
                return BadRequest(result.ExceptionString);

            return Ok(result.Result);
        }

        /// <summary>
        /// Check whether this page is pinned by the signed-in user.
        /// </summary>
        [HttpGet("{pageId:int}")]
        [ProducesResponseType(typeof(bool), 200)]
        public async Task<IActionResult> IsPinnedAsync(int pageId)
        {
            if (!TryGetUserId(out var userId))
                return Unauthorized();

            if (pageId <= 0)
                return BadRequest("شناسهٔ صفحه معتبر نیست.");

            var result = await _service.IsPinnedAsync(userId, pageId);
            if (!string.IsNullOrEmpty(result.ExceptionString))
                return BadRequest(result.ExceptionString);

            return Ok(result.Result);
        }

        /// <summary>
        /// Pin a page, or leave it unchanged if already pinned.
        /// </summary>
        [HttpPut("{pageId:int}")]
        [ProducesResponseType(typeof(bool), 200)]
        public async Task<IActionResult> PinAsync(int pageId)
        {
            if (!TryGetUserId(out var userId))
                return Unauthorized();

            if (pageId <= 0)
                return BadRequest("شناسهٔ صفحه معتبر نیست.");

            var result = await _service.PinAsync(userId, pageId);
            if (!string.IsNullOrEmpty(result.ExceptionString))
                return BadRequest(result.ExceptionString);

            return Ok(result.Result);
        }

        /// <summary>
        /// Pin the current canonical URL (used for home page catalog cards).
        /// </summary>
        [HttpPut("by-url")]
        [ProducesResponseType(typeof(bool), 200)]
        public async Task<IActionResult> PinByUrlAsync(string fullUrl)
        {
            if (!TryGetUserId(out var userId))
                return Unauthorized();

            if (string.IsNullOrWhiteSpace(fullUrl) || fullUrl.Length > 450 ||
                !fullUrl.StartsWith("/") || fullUrl.StartsWith("//") ||
                fullUrl.Contains('\\'))
                return BadRequest("نشانی صفحه معتبر نیست.");

            var result = await _service.PinByUrlAsync(userId, fullUrl);
            if (!string.IsNullOrEmpty(result.ExceptionString))
                return BadRequest(result.ExceptionString);

            return Ok(result.Result);
        }

        /// <summary>
        /// Remove a personal shortcut. Does not affect bookmarks.
        /// </summary>
        [HttpDelete("{pageId:int}")]
        [ProducesResponseType(typeof(bool), 200)]
        public async Task<IActionResult> UnpinAsync(int pageId)
        {
            if (!TryGetUserId(out var userId))
                return Unauthorized();

            if (pageId <= 0)
                return BadRequest("شناسهٔ صفحه معتبر نیست.");

            var result = await _service.UnpinAsync(userId, pageId);
            if (!string.IsNullOrEmpty(result.ExceptionString))
                return BadRequest(result.ExceptionString);

            return Ok(result.Result);
        }

        /// <summary>
        /// Save the order of all pinned IDs with usable snapshots.
        /// </summary>
        [HttpPut("order")]
        [ProducesResponseType(typeof(bool), 200)]
        public async Task<IActionResult> ReorderAsync(
            [FromBody] int[] pageIds)
        {
            if (!TryGetUserId(out var userId))
                return Unauthorized();

            if (!ModelState.IsValid || pageIds == null)
                return BadRequest("ترتیب سنجاق‌ها معتبر نیست.");

            var result = await _service.ReorderAsync(userId, pageIds);
            if (!string.IsNullOrEmpty(result.ExceptionString))
                return BadRequest(result.ExceptionString);

            return Ok(result.Result);
        }
    }
}
