using RMuseum.Models.Ganjoor;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.AspNetCore.WebUtilities;

namespace RMuseum.Utils
{
    /// <summary>
    /// Validation rules for a category's duplicate-poem transfer.
    /// </summary>
    public static class GanjoorCategoryTransferPolicy
    {
        private static bool TryParseId(string value, out int id)
        {
            value = (value ?? "").Trim();
            var normalized = new string(value.Select(c =>
                c >= '۰' && c <= '۹' ? (char)('0' + c - '۰') :
                c >= '٠' && c <= '٩' ? (char)('0' + c - '٠') : c)
                .ToArray());
            return int.TryParse(normalized, NumberStyles.None,
                CultureInfo.InvariantCulture, out id) && id > 0;
        }

        /// <summary>
        /// Resolve the input to a positive poem ID or a local Ganjoor
        /// path. This never makes an HTTP request to the supplied URL.
        /// </summary>
        public static bool TryParseTarget(string target,
            out int? poemId, out string fullUrl)
        {
            poemId = null;
            fullUrl = null;
            target = target?.Trim();
            if (string.IsNullOrEmpty(target))
                return false;

            if (TryParseId(target, out int id))
            {
                poemId = id;
                return true;
            }

            // Accept the canonical site address, a relative Ganjoor
            // path, and the site's short link /?p=ID.
            if (target.StartsWith("ganjoor.net/",
                    StringComparison.OrdinalIgnoreCase) ||
                target.StartsWith("www.ganjoor.net/",
                    StringComparison.OrdinalIgnoreCase))
                target = "https://" + target;

            if (target.StartsWith("/") && !target.StartsWith("//"))
                target = "https://ganjoor.net" + target;

            if (!Uri.TryCreate(target, UriKind.Absolute, out var uri) ||
                (uri.Scheme != "https" && uri.Scheme != "http") ||
                (!uri.Host.Equals("ganjoor.net",
                    StringComparison.OrdinalIgnoreCase) &&
                 !uri.Host.Equals("www.ganjoor.net",
                    StringComparison.OrdinalIgnoreCase)) ||
                !uri.IsDefaultPort || !string.IsNullOrEmpty(uri.UserInfo))
                return false;

            var path = Uri.UnescapeDataString(uri.AbsolutePath)
                .TrimEnd('/');
            if (path.Length == 0)
            {
                var query = QueryHelpers.ParseQuery(uri.Query);
                if (query.TryGetValue("p", out var value) &&
                    value.Count == 1 && TryParseId(value[0], out id))
                {
                    poemId = id;
                    return true;
                }
                return false;
            }

            fullUrl = path;
            return true;
        }

        /// <summary>
        /// Refuse incomplete, stale or non-one-to-one transfers before
        /// any source poems or category are removed.
        /// </summary>
        public static string ValidatePlan(int srcCatId, int destCatId,
            IReadOnlyCollection<int> sourcePoemIds,
            IReadOnlyCollection<int> destinationPoemIds,
            IReadOnlyCollection<GanjoorDuplicate> mappings)
        {
            if (srcCatId <= 0 || destCatId <= 0 || srcCatId == destCatId)
                return "بخش مبدأ و مقصد باید متفاوت و معتبر باشند.";

            // An empty category needs no poem mappings. The service
            // separately checks that both category pages exist and the
            // source has no children. Still reject any stale mappings.
            var sources = sourcePoemIds.ToHashSet();
            var destinations = destinationPoemIds.ToHashSet();
            var seenSources = new HashSet<int>();
            var seenDestinations = new HashSet<int>();

            foreach (var mapping in mappings)
            {
                if (mapping.SrcCatId != srcCatId ||
                    !sources.Contains(mapping.SrcPoemId))
                    return $"ارتباط نامعتبر برای شعر مبدأ {mapping.SrcPoemId}.";

                if (!seenSources.Add(mapping.SrcPoemId))
                    return $"برای شعر مبدأ {mapping.SrcPoemId} چند ارتباط ثبت شده است.";

                if (!mapping.DestPoemId.HasValue)
                    return $"مقصد شعر {mapping.SrcPoemId} مشخص نشده است.";

                int destId = mapping.DestPoemId.Value;
                if (destId == mapping.SrcPoemId ||
                    !destinations.Contains(destId))
                    return $"شعر مقصد {destId} در بخش مقصد انتخاب‌شده نیست.";

                if (!seenDestinations.Add(destId))
                    return $"شعر مقصد {destId} برای بیش از یک شعر مبدأ انتخاب شده است.";
            }

            foreach (int srcId in sources)
            {
                if (!seenSources.Contains(srcId))
                    return $"مقصد شعر {srcId} مشخص نشده است.";
            }

            return null;
        }
    }
}
