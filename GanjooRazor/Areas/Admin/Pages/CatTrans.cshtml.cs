using GanjooRazor.Utils;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Newtonsoft.Json;
using RMuseum.Models.Ganjoor.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

namespace GanjooRazor.Areas.Admin.Pages
{
    public class CatTransModel : PageModel
    {
        public string LastMessage { get; set; }
        public string DestinationError { get; set; }
        public GanjoorDuplicateViewModel[] Poems { get; set; } =
            Array.Empty<GanjoorDuplicateViewModel>();

        public int CatId { get; set; }
        public int DestCatId { get; set; }
        public GanjoorCatViewModel DestinationCat { get; set; }
        public bool OnlyEmpty { get; set; }
        public bool Loaded { get; set; }
        public int TotalCount { get; set; }
        public int MissingCount { get; set; }
        public int ProblemCount { get; set; }
        public int MappedCount => TotalCount - MissingCount;

        private HashSet<int> _repeatedDestinations = new();

        public bool CanFinalize => Loaded && DestinationCat != null &&
            MissingCount == 0 && ProblemCount == 0;

        public string GetMappingWarning(GanjoorDuplicateViewModel poem)
        {
            if (poem.MappingCount > 1)
                return "چند ارتباط برای این شعر ثبت شده است.";
            if (!poem.DestPoemId.HasValue)
                return null;
            if (!poem.DestCatId.HasValue)
                return "شعر مقصد پیدا نشد.";
            if (DestCatId > 0 && poem.DestCatId != DestCatId)
                return "شعر خارج از بخش مقصد انتخاب‌شده است.";
            if (_repeatedDestinations.Contains(poem.DestPoemId.Value))
                return "این مقصد برای چند شعر مبدأ انتخاب شده است.";
            return null;
        }

        private HttpClient CreateClient()
        {
            return new HttpClient(new GanjoorReloginHandler(Request, Response));
        }

        private async Task LoadAsync(int id, int? destCatId, int empty)
        {
            CatId = id;
            OnlyEmpty = empty == 1;
            DestCatId = destCatId ?? 0;
            if (id <= 0)
            {
                LastMessage = "شناسهٔ بخش مبدأ معتبر نیست.";
                return;
            }

            using var client = CreateClient();
            if (!await GanjoorSessionChecker.PrepareClient(
                client, Request, Response))
            {
                LastMessage = "لطفاً از گنجور خارج و مجدداً به آن وارد شوید.";
                return;
            }

            using var response = await client.GetAsync(
                $"{APIRoot.Url}/api/ganjoor/duplicates/{id}");
            if (!response.IsSuccessStatusCode)
            {
                LastMessage = await ApiErrorReader.ReadErrorAsync(response);
                return;
            }

            var all = JsonConvert.DeserializeObject<GanjoorDuplicateViewModel[]>(
                await response.Content.ReadAsStringAsync());
            if (all == null)
            {
                LastMessage = "فهرست اشعار مبدأ دریافت نشد.";
                return;
            }

            // Reuse earlier search results when possible. The existing
            // mapping table does not store a destination category ID.
            if (DestCatId <= 0)
            {
                var known = all.Where(p => p.DestCatId.HasValue)
                    .Select(p => p.DestCatId.Value).Distinct().ToArray();
                if (known.Length == 1)
                    DestCatId = known[0];
            }

            if (DestCatId == CatId)
            {
                DestinationError = "بخش مبدأ و مقصد باید متفاوت باشند.";
            }
            else if (DestCatId > 0)
            {
                using var catResponse = await client.GetAsync(
                    $"{APIRoot.Url}/api/ganjoor/cat/{DestCatId}?poems=false");
                if (catResponse.IsSuccessStatusCode)
                {
                    var cat = JsonConvert
                        .DeserializeObject<GanjoorPoetCompleteViewModel>(
                            await catResponse.Content.ReadAsStringAsync());
                    DestinationCat = cat?.Cat;
                }
                if (DestinationCat == null)
                    DestinationError = "بخش مقصد پیدا نشد.";
            }

            _repeatedDestinations = all
                .Where(p => p.DestPoemId.HasValue)
                .GroupBy(p => p.DestPoemId.Value)
                .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();

            TotalCount = all.Length;
            MissingCount = all.Count(p => !p.DestPoemId.HasValue);
            ProblemCount = all.Count(p => GetMappingWarning(p) != null);
            Poems = OnlyEmpty
                ? all.Where(p => !p.DestPoemId.HasValue).ToArray() : all;
            Loaded = true;
        }

        public async Task<IActionResult> OnGetAsync(
            int id, int? destCatId, int empty = 0)
        {
            if (string.IsNullOrEmpty(Request.Cookies["Token"]))
                return Redirect("/");

            LastMessage = TempData["CatTransMessage"] as string;
            await LoadAsync(id, destCatId, empty);
            return Page();
        }

        public Task<IActionResult> OnPostFindDuplicatesAsync(
            int id, int destCatId, int empty = 0)
        {
            return StartJobAsync(id, destCatId, empty, finalize: false);
        }

        public Task<IActionResult> OnPostFinalizeAsync(
            int id, int destCatId, int empty = 0)
        {
            return StartJobAsync(id, destCatId, empty, finalize: true);
        }

        private async Task<IActionResult> StartJobAsync(
            int id, int destCatId, int empty, bool finalize)
        {
            if (id <= 0 || destCatId <= 0 || id == destCatId)
            {
                await LoadAsync(id, destCatId, empty);
                LastMessage = "بخش مبدأ و مقصد باید متفاوت و معتبر باشند.";
                return Page();
            }

            using var client = CreateClient();
            if (!await GanjoorSessionChecker.PrepareClient(
                client, Request, Response))
                return Redirect("/");

            using var response = finalize
                ? await client.PutAsync(
                    $"{APIRoot.Url}/api/ganjoor/duplicates/finish/{id}/{destCatId}",
                    null)
                : await client.PostAsync(
                    $"{APIRoot.Url}/api/ganjoor/duplicates/{id}/{destCatId}?hardTry=true",
                    null);

            if (!response.IsSuccessStatusCode)
            {
                var error = await ApiErrorReader.ReadErrorAsync(response);
                await LoadAsync(id, destCatId, empty);
                LastMessage = error;
                return Page();
            }

            // Avoid reloading a category while the transfer is deleting
            // it. The administrator can monitor the queued job here.
            if (finalize)
                return RedirectToPage("./LongRunningJobs");

            // PRG: refreshing the list won't queue the same job again.
            TempData["CatTransMessage"] = "فرایند شروع شد. " +
                "وضعیت را در صفحهٔ کارهای طولانی بررسی کنید.";
            return RedirectToPage(new { id, destCatId,
                empty = empty == 1 ? (int?)1 : null });
        }

        public async Task<IActionResult> OnPostPreviewDestinationAsync(
            int id, int destCatId, int srcPoemId, string target)
        {
            if (id <= 0 || destCatId <= 0 || srcPoemId <= 0 ||
                string.IsNullOrWhiteSpace(target) || target.Length > 2048)
                return BadRequest("اطلاعات مقصد معتبر نیست.");

            using var client = CreateClient();
            if (!await GanjoorSessionChecker.PrepareClient(
                client, Request, Response))
                return BadRequest("لطفاً دوباره وارد گنجور شوید.");

            var url = $"{APIRoot.Url}/api/ganjoor/duplicates/preview/" +
                $"{id}/{destCatId}/{srcPoemId}?" +
                $"target={Uri.EscapeDataString(target)}";
            using var response = await client.GetAsync(url);

            if (!response.IsSuccessStatusCode)
                return BadRequest(await ApiErrorReader.ReadErrorAsync(response));

            var poem = JsonConvert.DeserializeObject<GanjoorDuplicateViewModel>(
                await response.Content.ReadAsStringAsync());
            if (poem == null || !poem.DestPoemId.HasValue)
                return BadRequest("شعر مقصد پیدا نشد.");

            return new JsonResult(poem);
        }

        public async Task<IActionResult> OnPostSaveDestinationAsync(
            int id, int destCatId, int srcPoemId, int destPoemId)
        {
            if (id <= 0 || destCatId <= 0 ||
                srcPoemId <= 0 || destPoemId <= 0)
                return BadRequest("اطلاعات مقصد معتبر نیست.");

            using var client = CreateClient();
            if (!await GanjoorSessionChecker.PrepareClient(
                client, Request, Response))
                return BadRequest("لطفاً دوباره وارد گنجور شوید.");

            using var response = await client.PutAsync(
                $"{APIRoot.Url}/api/ganjoor/duplicates/manual/" +
                $"{id}/{destCatId}/{srcPoemId}/{destPoemId}", null);
            if (!response.IsSuccessStatusCode)
                return BadRequest(await ApiErrorReader.ReadErrorAsync(response));

            return new OkResult();
        }

        public async Task<IActionResult> OnPostDeleteDestinationAsync(
            int mappingId)
        {
            if (mappingId <= 0)
                return BadRequest("این شعر مقصد ثبت‌شده‌ای ندارد.");

            using var client = CreateClient();
            if (!await GanjoorSessionChecker.PrepareClient(
                client, Request, Response))
                return BadRequest("لطفاً دوباره وارد گنجور شوید.");

            using var response = await client.DeleteAsync(
                $"{APIRoot.Url}/api/ganjoor/duplicates/{mappingId}");
            if (!response.IsSuccessStatusCode)
                return BadRequest(await ApiErrorReader.ReadErrorAsync(response));

            return new OkResult();
        }
    }
}
