using Microsoft.EntityFrameworkCore;
using RMuseum.Models.Ganjoor;
using RMuseum.Models.Ganjoor.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace RMuseum.Services.Implementation
{
    /// <summary>Catalog page ID resolution for personal pins.</summary>
    public partial class GanjoorService
    {
        private sealed class CatalogPageIdentity
        {
            public int Id { get; set; }
            public int? PoetId { get; set; }
            public int? CatId { get; set; }
            public string FullUrl { get; set; }
            public GanjoorPageType PageType { get; set; }
        }

        // Resolve just the catalog URLs using the existing FullUrl index.
        // Do not traverse all the poem pages belonging to every poet or book.
        private async Task<List<CatalogPageIdentity>> LoadCatalogPageIdsAsync(
            IEnumerable<string> urls)
        {
            var pages = new List<CatalogPageIdentity>();
            var batches = urls.Where(url => !string.IsNullOrEmpty(url))
                .Distinct(StringComparer.Ordinal)
                .Chunk(200);

            foreach (var batch in batches)
            {
                var matches = await _context.GanjoorPages.AsNoTracking()
                    .Where(p => batch.Contains(p.FullUrl) &&
                        (p.GanjoorPageType == GanjoorPageType.PoetPage ||
                         p.GanjoorPageType == GanjoorPageType.CatPage))
                    .Select(p => new CatalogPageIdentity
                    {
                        Id = p.Id,
                        PoetId = p.PoetId,
                        CatId = p.CatId,
                        FullUrl = p.FullUrl,
                        PageType = p.GanjoorPageType
                    })
                    .ToListAsync();

                pages.AddRange(matches);
            }

            return pages;
        }

        private async Task PopulatePoetCatalogPageIdsAsync(
            List<GanjoorPoetViewModel> poets)
        {
            var pages = await LoadCatalogPageIdsAsync(
                poets.Select(p => p.FullUrl));
            var byUrl = pages.ToLookup(p => p.FullUrl, StringComparer.OrdinalIgnoreCase);

            foreach (var poet in poets)
            {
                poet.PageId = byUrl[poet.FullUrl]
                    .Where(p => p.PoetId == poet.Id &&
                        p.CatId == poet.RootCatId &&
                        p.PageType == GanjoorPageType.PoetPage)
                    .OrderBy(p => p.Id)
                    .Select(p => (int?)p.Id)
                    .FirstOrDefault();
            }
        }

        private async Task PopulateBookCatalogPageIdsAsync(
            List<GanjoorBookViewModel> books)
        {
            var pages = await LoadCatalogPageIdsAsync(
                books.Select(b => b.FullUrl));
            var byUrl = pages.ToLookup(p => p.FullUrl, StringComparer.OrdinalIgnoreCase);

            foreach (var book in books)
            {
                // A book that is itself a root category has a PoetPage.
                book.PageId = byUrl[book.FullUrl]
                    .Where(p => p.PoetId == book.PoetId &&
                        p.CatId == book.Id)
                    .OrderBy(p => p.Id)
                    .Select(p => (int?)p.Id)
                    .FirstOrDefault();
            }
        }
    }
}
