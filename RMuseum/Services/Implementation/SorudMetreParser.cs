using System.Net;
using System.Text.RegularExpressions;

namespace RMuseum.Services.Implementation
{
    /// <summary>Parses legacy and current Sorud metre labels.</summary>
    public static class SorudMetreParser
    {
        /// <summary>Returns true for a recognized result; a null metre means explicitly unidentified.</summary>
        public static bool TryParse(string html, out string metre)
        {
            metre = null;
            if (string.IsNullOrEmpty(html)) return false;
            foreach (string id in new[] { "lblMetricBottom", "ctl00_MainContent_lblMetricBottom", "lblMetricTop", "ctl00_MainContent_lblMetricTop" })
            {
                var span = Regex.Match(html, @"<span\b[^>]*\bid\s*=\s*['""]" + id + @"['""][^>]*>(.*?)</span\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                if (!span.Success) continue;
                string label = WebUtility.HtmlDecode(Regex.Replace(span.Groups[1].Value, "<[^>]+>", "")).Trim();
                if (label.Contains("آهنگِ همه‌ی بندها شناسایی نشد.")) return true;
                var match = Regex.Match(label, @"'([^']+)'\s*-\s*«[^»]+»");
                if (!match.Success) continue;
                metre = Regex.Replace(match.Groups[1].Value.Trim(), @"\s+", " ");
                if (metre.Length > 0) return true;
            }
            metre = null;
            return false;
        }
    }
}
