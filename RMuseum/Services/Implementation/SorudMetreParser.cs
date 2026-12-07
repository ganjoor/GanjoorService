using System.Net;
using System.Text.RegularExpressions;

namespace RMuseum.Services.Implementation
{
    /// <summary>Parses legacy and current Sorud metre labels.</summary>
    public static class SorudMetreParser
    {
        /// <summary>Preserves phonetic marks and punctuation for metre analysis.</summary>
        public static string PrepareText(string text) => (text ?? "").Trim().Normalize(System.Text.NormalizationForm.FormC).Replace('ي', 'ی').Replace('ك', 'ک');

        /// <summary>Whether Sorud requests manual ezafe disambiguation.</summary>
        public static bool RequiresEzafe(string html) => Regex.IsMatch(html ?? "", @"<table\b[^>]*\bid\s*=\s*['""]tblGenitive['""]", RegexOptions.IgnoreCase);

        internal static string DescribeLabel(string html)
        {
            var match = Regex.Match(html ?? "", @"<span\b[^>]*\bid\s*=\s*['""](?:ctl00_MainContent_)?lblMetric(?:Bottom|Top)['""][^>]*>(.*?)</span\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (!match.Success) return "(missing)";
            var label = WebUtility.HtmlDecode(Regex.Replace(match.Groups[1].Value, "<[^>]+>", "")).Trim();
            return label.Length > 250 ? label.Substring(0, 250) : label;
        }

        /// <summary>Returns true for a recognized result; a null metre means explicitly unidentified.</summary>
        public static bool TryParse(string html, out string metre)
        {
            metre = null;
            if (string.IsNullOrEmpty(html)) return false;
            bool empty = false, unexpected = false;
            foreach (string id in new[] { "lblMetricBottom", "ctl00_MainContent_lblMetricBottom", "lblMetricTop", "ctl00_MainContent_lblMetricTop" })
            {
                var span = Regex.Match(html, @"<span\b[^>]*\bid\s*=\s*['""]" + id + @"['""][^>]*>(.*?)</span\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                if (!span.Success) continue;
                string label = WebUtility.HtmlDecode(Regex.Replace(span.Groups[1].Value, "<[^>]+>", "")).Trim();
                if (label.Length == 0) { empty = true; continue; }
                if (label.Contains("آهنگِ همه‌ی بندها شناسایی نشد.")) return true;
                var match = Regex.Match(label, @"'([^']+)'\s*-\s*«[^»]+»");
                if (!match.Success) { unexpected = true; continue; }
                metre = Regex.Replace(match.Groups[1].Value.Trim(), @"\s+", " ");
                if (metre.Length > 0) return true;
            }
            metre = null;
            return empty && !unexpected;
        }
    }
}
