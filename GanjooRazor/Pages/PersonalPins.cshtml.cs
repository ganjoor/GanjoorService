using GanjooRazor.Utils;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;
using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using RMuseum.Models.Ganjoor.ViewModels;

namespace GanjooRazor.Pages
{
    /// <summary>
    /// Same-origin, non-cacheable bridge to the authenticated personal pins API.
    /// The browser never receives an authentication token or supplies a user ID.
    /// Razor's standard antiforgery validation protects all POST handlers.
    /// </summary>
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class PersonalPinsModel : GanjoorPageModelBase
    {
        private readonly IConfiguration _configuration;

        public PersonalPinsModel(HttpClient httpClient,
            IConfiguration configuration) : base(httpClient)
        {
            _configuration = configuration;
        }

        private bool FlagEnabled(string name)
        {
            return bool.TryParse(_configuration[name], out var enabled) &&
                enabled;
        }

        private async Task<IActionResult> CallPinsAsync<T>(
            Func<HttpClient, Task<HttpResponseMessage>> call)
        {
            if (FlagEnabled("OfflineMode") || FlagEnabled("ReadOnlyMode") ||
                FlagEnabled("MaintenanceMode"))
                return new ObjectResult("امکان سنجاق کردن در حال حاضر در دسترس نیست.")
                {
                    StatusCode = StatusCodes.Status503ServiceUnavailable
                };

            if (string.IsNullOrEmpty(Request.Cookies["Token"]))
                return new UnauthorizedObjectResult(NotLoggedInMessage);

            try
            {
                return await WithSecureClientAsync(async client =>
                {
                    using var response = await call(client);
                    if (response.StatusCode == HttpStatusCode.Unauthorized)
                        return new UnauthorizedObjectResult(NotLoggedInMessage);

                    if (!response.IsSuccessStatusCode)
                        return new ObjectResult(await ReadErrorMessageAsync(response))
                        {
                            StatusCode = (int)response.StatusCode
                        };

                    var json = await response.Content.ReadAsStringAsync();
                    return new OkObjectResult(
                        JsonConvert.DeserializeObject<T>(json));
                }, new UnauthorizedObjectResult(NotLoggedInMessage));
            }
            catch (Exception ex) when (ex is HttpRequestException ||
                ex is TaskCanceledException || ex is JsonException)
            {
                return new ObjectResult("ارتباط با سرویس سنجاق‌شده‌ها برقرار نشد.")
                {
                    StatusCode = StatusCodes.Status503ServiceUnavailable
                };
            }
        }

        public Task<IActionResult> OnGetAsync(int? pageId)
        {
            if (!ModelState.IsValid || (pageId.HasValue && pageId <= 0))
                return Task.FromResult<IActionResult>(
                    BadRequest("شناسهٔ صفحه معتبر نیست."));

            if (pageId.HasValue)
                return CallPinsAsync<bool>(client =>
                    client.GetAsync($"{APIRoot.Url}/api/pins/{pageId.Value}"));

            return CallPinsAsync<GanjoorUserPinnedPageViewModel[]>(client =>
                client.GetAsync($"{APIRoot.Url}/api/pins"));
        }

        public Task<IActionResult> OnPostPinAsync(int? pageId, string fullUrl)
        {
            if (!ModelState.IsValid ||
                (pageId.HasValue && pageId <= 0) ||
                (!pageId.HasValue && (string.IsNullOrWhiteSpace(fullUrl) ||
                    fullUrl.Length > 450 || !fullUrl.StartsWith("/") ||
                    fullUrl.StartsWith("//") || fullUrl.Contains('\\'))))
            {
                return Task.FromResult<IActionResult>(
                    BadRequest("شناسه یا نشانی صفحه معتبر نیست."));
            }

            string path = pageId.HasValue
                ? $"/{pageId.Value}"
                : $"/by-url?fullUrl={Uri.EscapeDataString(fullUrl)}";

            return CallPinsAsync<bool>(client =>
                client.PutAsync($"{APIRoot.Url}/api/pins{path}", null));
        }

        public Task<IActionResult> OnPostUnpinAsync(int pageId)
        {
            if (!ModelState.IsValid || pageId <= 0)
                return Task.FromResult<IActionResult>(
                    BadRequest("شناسهٔ صفحه معتبر نیست."));

            return CallPinsAsync<bool>(client =>
                client.DeleteAsync($"{APIRoot.Url}/api/pins/{pageId}"));
        }

        public Task<IActionResult> OnPostOrderAsync([FromBody] int[] pageIds)
        {
            if (!ModelState.IsValid || pageIds == null || pageIds.Length > 100)
                return Task.FromResult<IActionResult>(
                    BadRequest("ترتیب سنجاق‌ها معتبر نیست."));

            return CallPinsAsync<bool>(async client =>
            {
                using var body = new StringContent(
                    JsonConvert.SerializeObject(pageIds), Encoding.UTF8,
                    "application/json");
                return await client.PutAsync($"{APIRoot.Url}/api/pins/order", body);
            });
        }
    }
}
