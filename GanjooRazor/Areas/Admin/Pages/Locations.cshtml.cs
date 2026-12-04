using GanjooRazor.Utils;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Newtonsoft.Json;
using RMuseum.Models.Ganjoor;
using System.Net.Http;
using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
namespace GanjooRazor.Areas.Admin.Pages
{
    public class LocationsModel : PageModel
    {
        public string LastMessage { get; set; }
        public GanjoorGeoLocation[] Locations { get; set; }
        public GanjoorGeoRegion[] Regions { get; set; } = Array.Empty<GanjoorGeoRegion>();
        public bool RegionsLoaded { get; set; }
        [BindProperty(SupportsGet = true)]
        public int? RegionFilter { get; set; }
        [BindProperty(SupportsGet = true)]
        public string Query { get; set; }
        public GanjoorGeoLocation[] VisibleLocations => (Locations ?? Array.Empty<GanjoorGeoLocation>())
            .Where(l => (!RegionFilter.HasValue || (RegionFilter == 0 ? !l.RegionId.HasValue : l.RegionId == RegionFilter))
                && (string.IsNullOrWhiteSpace(Query) || l.Name.Contains(Query.Trim(), StringComparison.OrdinalIgnoreCase))).ToArray();

        [BindProperty]
        public GanjoorGeoLocation Location { get; set; }

        private async Task ReadLocationsAsync()
        {
            LastMessage = "";

            using (HttpClient secureClient = new HttpClient(new GanjoorReloginHandler(Request, Response)))
            {
                if (await GanjoorSessionChecker.PrepareClient(secureClient, Request, Response))
                {
                    var response = await secureClient.GetAsync($"{APIRoot.Url}/api/locations");
                    if (!response.IsSuccessStatusCode)
                    {
                        LastMessage = await global::GanjooRazor.Utils.ApiErrorReader.ReadErrorAsync(response);
                        return;
                    }
                    Locations = JsonConvert.DeserializeObject<GanjoorGeoLocation[]>(await response.Content.ReadAsStringAsync());
                    var regionsResponse = await secureClient.GetAsync($"{APIRoot.Url}/api/locations/regions");
                    if (!regionsResponse.IsSuccessStatusCode)
                    {
                        LastMessage = await ApiErrorReader.ReadErrorAsync(regionsResponse);
                        return;
                    }
                    Regions = JsonConvert.DeserializeObject<GanjoorGeoRegion[]>(await regionsResponse.Content.ReadAsStringAsync()) ?? Array.Empty<GanjoorGeoRegion>();
                    RegionsLoaded = true;

                }
                else
                {
                    LastMessage = "لطفاً از گنجور خارج و مجددا به آن وارد شوید.";
                }

            }
        }
        public async Task<IActionResult> OnGetAsync()
        {
            if (string.IsNullOrEmpty(Request.Cookies["Token"]))
                return Redirect("/");

            await ReadLocationsAsync();

            return Page();
        }

        public async Task<IActionResult> OnPostAsync(GanjoorGeoLocation Location)
        {
            LastMessage = "";
            using (HttpClient secureClient = new HttpClient(new GanjoorReloginHandler(Request, Response)))
            {
                if (await GanjoorSessionChecker.PrepareClient(secureClient, Request, Response))
                {
                    HttpResponseMessage response = await secureClient.PostAsync($"{APIRoot.Url}/api/locations", new StringContent(JsonConvert.SerializeObject(Location), Encoding.UTF8, "application/json"));
                    if (!response.IsSuccessStatusCode)
                    {
                        LastMessage = await global::GanjooRazor.Utils.ApiErrorReader.ReadErrorAsync(response);
                    }
                    else
                    {
                        return RedirectToPage(new { RegionFilter, Query });
                    }
                }
                else
                {
                    LastMessage = "لطفاً از گنجور خارج و مجددا به آن وارد شوید.";
                }
            }
            var error = LastMessage;
            await ReadLocationsAsync();
            LastMessage = error;
            return Page();
        }

        public async Task<IActionResult> OnPostAssignRegionAsync(int[] locationIds, int? regionId)
        {
            if (!ModelState.IsValid || locationIds == null || locationIds.Length == 0 || locationIds.Length > 1000)
                return BadRequest("فهرست مکان‌ها یا ناحیه نامعتبر است.");
            using var client = new HttpClient(new GanjoorReloginHandler(Request, Response));
            if (!await GanjoorSessionChecker.PrepareClient(client, Request, Response))
                return BadRequest("لطفاً از گنجور خارج و مجددا به آن وارد شوید.");
            var assignment = new GanjoorGeoRegionAssignment { LocationIds = locationIds, RegionId = regionId };
            var response = await client.PutAsync($"{APIRoot.Url}/api/locations/region-assignment",
                new StringContent(JsonConvert.SerializeObject(assignment), Encoding.UTF8, "application/json"));
            if (!response.IsSuccessStatusCode) return BadRequest(await ApiErrorReader.ReadErrorAsync(response));
            return new JsonResult(true);
        }

        public async Task<IActionResult> OnDeleteAsync(int id)
        {
            using (HttpClient secureClient = new HttpClient(new GanjoorReloginHandler(Request, Response)))
            {
                if (await GanjoorSessionChecker.PrepareClient(secureClient, Request, Response))
                {
                    var response = await secureClient.DeleteAsync($"{APIRoot.Url}/api/locations/{id}");

                    if (!response.IsSuccessStatusCode)
                    {
                        return new BadRequestObjectResult(await global::GanjooRazor.Utils.ApiErrorReader.ReadErrorAsync(response));
                    }
                }
                else
                {
                    return new BadRequestObjectResult("لطفاً از گنجور خارج و مجددا به آن وارد شوید.");
                }
            }
            return new JsonResult(true);
        }

        public async Task<IActionResult> OnPutEditAsync(int id, string name, double latitude, double longitude)
        {
            using (HttpClient secureClient = new HttpClient(new GanjoorReloginHandler(Request, Response)))
            {
                if (await GanjoorSessionChecker.PrepareClient(secureClient, Request, Response))
                {
                    GanjoorGeoLocation model = new GanjoorGeoLocation()
                    {
                        Id = id,
                        Name = name,
                        Latitude = latitude,
                        Longitude = longitude
                    };
                    HttpResponseMessage response = await secureClient.PutAsync($"{APIRoot.Url}/api/locations", new StringContent(JsonConvert.SerializeObject(model), Encoding.UTF8, "application/json"));
                    if (!response.IsSuccessStatusCode)
                    {
                        return new BadRequestObjectResult(await global::GanjooRazor.Utils.ApiErrorReader.ReadErrorAsync(response));
                    }
                }
                else
                {
                    return new BadRequestObjectResult("لطفاً از گنجور خارج و مجددا به آن وارد شوید.");
                }

            }
            return new JsonResult(true);
        }
    }
}
