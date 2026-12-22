using RMuseum.Models.Ganjoor;
using RMuseum.Models.Ganjoor.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RMuseum.Utils
{
    /// <summary>
    /// Shared eligibility and ordering rules for personal pinned pages.
    /// </summary>
    public static class GanjoorPinnedPagePolicy
    {
        public const int MaxPinnedPages = 100;

        /// <summary>
        /// Follow the visibility rule used for the public Ganjoor corpus:
        /// the poet's Published flag is authoritative, not the legacy
        /// Published flags on GanjoorPage, GanjoorCat or GanjoorPoem.
        /// Resolve the owner through the actual content for categories
        /// and poems, even if the redundant page-level PoetId is missing.
        /// </summary>
        public static IQueryable<GanjoorPage> EligiblePages(
            IQueryable<GanjoorPage> pages)
        {
            return pages.Where(p =>
                (p.GanjoorPageType == GanjoorPageType.PoetPage &&
                 p.Poet != null && p.Poet.Published) ||
                (p.GanjoorPageType == GanjoorPageType.CatPage &&
                 p.Cat != null && p.Cat.Poet != null &&
                 p.Cat.Poet.Published) ||
                (p.GanjoorPageType == GanjoorPageType.PoemPage &&
                 p.Poem != null && p.Poem.Cat != null &&
                 p.Poem.Cat.Poet != null && p.Poem.Cat.Poet.Published));
        }

        /// <summary>
        /// The personal list reads only the indexed pin table, with no joins.
        /// </summary>
        public static IQueryable<GanjoorUserPinnedPage> UserPins(
            IQueryable<GanjoorUserPinnedPage> pins, Guid userId)
        {
            return pins.Where(p => p.UserId == userId)
                .OrderBy(p => p.DisplayOrder)
                .ThenBy(p => p.PageId);
        }

        /// <summary>
        /// Legacy rows without captured metadata are still removable.
        /// The flag describes the stored snapshot, not current publication.
        /// </summary>
        public static bool HasSnapshot(GanjoorUserPinnedPage pin)
        {
            return (pin.GanjoorPageType == GanjoorPageType.PoetPage ||
                    pin.GanjoorPageType == GanjoorPageType.CatPage ||
                    pin.GanjoorPageType == GanjoorPageType.PoemPage) &&
                !string.IsNullOrWhiteSpace(pin.FullUrl) &&
                pin.FullUrl.StartsWith("/") &&
                !pin.FullUrl.StartsWith("//") &&
                pin.FullUrl.Length <= 450 &&
                !pin.FullUrl.Contains('\\') &&
                !pin.FullUrl.Any(char.IsControl);
        }

        /// <summary>
        /// Convert the stored snapshot; do not read navigation properties.
        /// </summary>
        public static GanjoorUserPinnedPageViewModel ToViewModel(
            GanjoorUserPinnedPage pin)
        {
            var result = new GanjoorUserPinnedPageViewModel
            {
                PageId = pin.PageId,
                DisplayOrder = pin.DisplayOrder,
                DateTime = DateTime.SpecifyKind(pin.DateTime, DateTimeKind.Utc)
            };

            if (!HasSnapshot(pin))
                return result;

            result.IsAvailable = true;
            result.GanjoorPageType = pin.GanjoorPageType;
            result.Title = pin.Title;
            result.FullTitle = pin.FullTitle;
            result.FullUrl = pin.FullUrl;
            result.PoetId = pin.PoetId;
            result.PoetName = pin.PoetName;
            result.PoetImageUrl = pin.PoetImageUrl;
            result.CatId = pin.CatId;
            result.CatType = pin.CatType;
            result.PoemId = pin.PoemId;
            return result;
        }

        /// <summary>
        /// Check that the submitted order is a permutation of the pins with
        /// usable snapshots. Legacy incomplete rows keep their slots.
        /// No changes are made when the order is invalid or stale.
        /// </summary>
        public static bool TryReorder(
            IList<GanjoorUserPinnedPage> pins, int[] pageIds)
        {
            if (pageIds == null || pageIds.Length > MaxPinnedPages)
                return false;

            var expected = pins.Where(HasSnapshot)
                .Select(p => p.PageId).ToHashSet();

            if (pageIds.Length != expected.Count ||
                !expected.SetEquals(pageIds))
                return false;

            var byId = pins.ToDictionary(p => p.PageId);
            int next = 0;
            for (int i = 0; i < pins.Count; i++)
            {
                if (expected.Contains(pins[i].PageId))
                    pins[i] = byId[pageIds[next++]];
            }

            Renumber(pins);
            return true;
        }

        /// <summary>
        /// Keep the persisted order contiguous after a change.
        /// </summary>
        public static void Renumber(IList<GanjoorUserPinnedPage> pins)
        {
            for (int i = 0; i < pins.Count; i++)
                pins[i].DisplayOrder = i;
        }
    }
}
