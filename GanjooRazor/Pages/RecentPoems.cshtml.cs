using GanjooRazor.Utils;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;
using RMuseum.Models.Ganjoor.ViewModels;
using System;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace GanjooRazor.Pages
{
    /// <summary>
    /// Private, same-origin bridge for the home page reading history.
    /// </summary>
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class RecentPoemsModel : GanjoorPageModelBase
    {
        private readonly IConfiguration _configuration;

        public RecentPoemsModel(HttpClient httpClient,
            IConfiguration configuration) : base(httpClient)
        {
            _configuration = configuration;
        }

        private bool FlagEnabled(string name)
        {
            return bool.TryParse(_configuration[name], out var enabled) &&
                enabled;
        }

        public async Task<IActionResult> OnGetAsync()
        {
            if (FlagEnabled("OfflineMode") || FlagEnabled("ReadOnlyMode") ||
                FlagEnabled("MaintenanceMode"))
                return new OkObjectResult(
                    Array.Empty<GanjoorRecentPoemViewModel>());

            if (string.IsNullOrEmpty(Request.Cookies["Token"]))
                return new UnauthorizedObjectResult(NotLoggedInMessage);

            try
            {
                return await WithSecureClientAsync(async client =>
                {
                    using var response = await client.GetAsync(
                        $"{APIRoot.Url}/api/tracking/recent");
                    if (response.StatusCode == HttpStatusCode.Unauthorized)
                        return new UnauthorizedObjectResult(NotLoggedInMessage);
                    if (!response.IsSuccessStatusCode)
                        return new StatusCodeResult((int)response.StatusCode);

                    var items = JsonConvert.DeserializeObject<
                        GanjoorRecentPoemViewModel[]>(
                        await response.Content.ReadAsStringAsync());
                    return new OkObjectResult(items ??
                        Array.Empty<GanjoorRecentPoemViewModel>());
                }, new UnauthorizedObjectResult(NotLoggedInMessage));
            }
            catch (Exception ex) when (ex is HttpRequestException ||
                ex is TaskCanceledException || ex is JsonException)
            {
                return new StatusCodeResult(
                    StatusCodes.Status503ServiceUnavailable);
            }
        }
    }
}
