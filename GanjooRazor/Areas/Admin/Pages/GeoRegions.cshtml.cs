using GanjooRazor.Utils;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Newtonsoft.Json;
using RMuseum.Models.Ganjoor;
using System;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace GanjooRazor.Areas.Admin.Pages
{
    public class GeoRegionsModel : PageModel
    {
        public GanjoorGeoRegion[] Regions { get; set; } = Array.Empty<GanjoorGeoRegion>();
        public GanjoorGeoLocation[] Locations { get; set; } = Array.Empty<GanjoorGeoLocation>();
        public string LastMessage { get; set; }
        public bool Loaded { get; set; }
        [BindProperty] public GanjoorGeoRegion Region { get; set; } = new GanjoorGeoRegion();
        [BindProperty(SupportsGet = true)] public int? EditId { get; set; }

        private async Task LoadAsync()
        {
            using var client = new HttpClient(new GanjoorReloginHandler(Request, Response));
            if (!await GanjoorSessionChecker.PrepareClient(client, Request, Response))
            { LastMessage = "لطفاً از گنجور خارج و مجددا به آن وارد شوید."; return; }
            var regions = await client.GetAsync($"{APIRoot.Url}/api/locations/regions");
            var locations = await client.GetAsync($"{APIRoot.Url}/api/locations");
            if (!regions.IsSuccessStatusCode || !locations.IsSuccessStatusCode)
            { LastMessage = await ApiErrorReader.ReadErrorAsync(!regions.IsSuccessStatusCode ? regions : locations); return; }
            Regions = JsonConvert.DeserializeObject<GanjoorGeoRegion[]>(await regions.Content.ReadAsStringAsync()) ?? Array.Empty<GanjoorGeoRegion>();
            Locations = JsonConvert.DeserializeObject<GanjoorGeoLocation[]>(await locations.Content.ReadAsStringAsync()) ?? Array.Empty<GanjoorGeoLocation>();
            Loaded = true;
        }
        public async Task<IActionResult> OnGetAsync()
        {
            if (string.IsNullOrEmpty(Request.Cookies["Token"])) return Redirect("/");
            await LoadAsync();
            if (Loaded && EditId.HasValue)
            {
                Region = Regions.FirstOrDefault(r => r.Id == EditId.Value);
                if (Region == null) { Region = new GanjoorGeoRegion(); LastMessage = "ناحیه یافت نشد."; }
            }
            return Page();
        }
        public async Task<IActionResult> OnPostSaveAsync()
        {
            if (!ModelState.IsValid || Region == null || string.IsNullOrWhiteSpace(Region.Name))
            { await LoadAsync(); LastMessage = "اطلاعات ناحیه نامعتبر است."; return Page(); }
            using var client = new HttpClient(new GanjoorReloginHandler(Request, Response));
            if (!await GanjoorSessionChecker.PrepareClient(client, Request, Response)) return Redirect("/");
            var payload = new GanjoorGeoRegion { Id = Region.Id, Name = Region.Name, Description = Region.Description, ParentId = Region.ParentId, DisplayOrder = Region.DisplayOrder };
            using var content = new StringContent(JsonConvert.SerializeObject(payload), Encoding.UTF8, "application/json");
            var response = Region.Id == 0 ? await client.PostAsync($"{APIRoot.Url}/api/locations/regions", content) : await client.PutAsync($"{APIRoot.Url}/api/locations/regions", content);
            if (response.IsSuccessStatusCode) return RedirectToPage();
            var error = await ApiErrorReader.ReadErrorAsync(response);
            await LoadAsync(); LastMessage = error; return Page();
        }
        public async Task<IActionResult> OnPostDeleteAsync(int id)
        {
            using var client = new HttpClient(new GanjoorReloginHandler(Request, Response));
            if (!await GanjoorSessionChecker.PrepareClient(client, Request, Response)) return BadRequest("لطفاً دوباره وارد شوید.");
            var response = await client.DeleteAsync($"{APIRoot.Url}/api/locations/regions/{id}");
            if (!response.IsSuccessStatusCode) return BadRequest(await ApiErrorReader.ReadErrorAsync(response));
            return new JsonResult(true);
        }
    }
}
