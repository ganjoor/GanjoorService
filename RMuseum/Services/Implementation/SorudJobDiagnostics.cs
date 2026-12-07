using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace RMuseum.Services.Implementation
{
    internal sealed class SorudJobDiagnostics
    {
        private readonly Func<string, Task> _update;
        private readonly Queue<string> _recent = new Queue<string>();
        private DateTime _lastUpdate = DateTime.MinValue;
        public int Requests, Matches, NoMetre, ParseErrors, CatalogueErrors, RequestErrors;
        public int Failed, Samples, Retries, Ezafe, Timeouts, ConnectionErrors, HttpErrors, MatchingErrors;
        private readonly Dictionary<string, int> _sampleCounts = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _errors = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _http = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _metres = new Dictionary<string, int>();
        private static void Count(Dictionary<string, int> counts, string key)
        {
            if (key.Length > 120) key = key.Substring(0, 120);
            if (!counts.ContainsKey(key) && counts.Count >= 30) key = "Other";
            counts[key] = counts.TryGetValue(key, out int n) ? n + 1 : 1;
        }
        public void Http(int status) => Count(_http, status.ToString());
        public void Error(string error) => Count(_errors, error);
        public void Unmatched(string metre) => Count(_metres, metre);
        private static string Format(Dictionary<string, int> counts) => string.Join(", ", counts);
        private string _sampleDirectory;
        public int Completed, Found, Paragraphs, Empty, Skipped;
        public string LastHttp = "No HTTP response yet";
        public SorudJobDiagnostics(Func<string, Task> update) { _update = update; }
        public void Record(string result)
        {
            Completed++;
            if (result == "paragraph") Paragraphs++;
            else if (string.IsNullOrEmpty(result)) Empty++;
            else Found++;
        }
        public async Task Capture(string kind, string html, string verse, int poemId, int sectionId, int order)
        {
            if (_sampleCounts.TryGetValue(kind, out int n) && n >= 3) return;
            Count(_sampleCounts, kind);
            Samples++;
            try
            {
                _sampleDirectory ??= Path.Combine(Path.GetTempPath(), "Ganjoor-Sorud-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(_sampleDirectory);
                var path = Path.Combine(_sampleDirectory, $"{kind}-{Samples}-{poemId}-{sectionId}-{order}");
                await File.WriteAllTextAsync(path + ".html", html);
                await File.WriteAllTextAsync(path + ".txt", verse);
            }
            catch (Exception ex) { await Report("Diagnostic capture failed: " + ex.Message); }
        }
        public string Summary => $"Sections: {Completed + Failed + Skipped}; found: {Found}; paragraph: {Paragraphs}; empty: {Empty}; skipped: {Skipped}; failed: {Failed} | Sorud requests: {Requests}; matched: {Matches}; no metre: {NoMetre}; parse errors: {ParseErrors}; catalogue errors: {CatalogueErrors}; request/matching errors: {RequestErrors} | retries: {Retries}; ezafe: {Ezafe}; timeouts: {Timeouts}; connection: {ConnectionErrors}; HTTP errors: {HttpErrors}; matching: {MatchingErrors} | HTTP counts: {Format(_http)} | Errors: {Format(_errors)} | Unmatched: {Format(_metres)} | {LastHttp} | Samples: {Samples}; path: {_sampleDirectory} | Recent: {string.Join(" / ", _recent)}";
        public async Task Report(string message, bool force = false)
        {
            if (message.Length > 400) message = message.Substring(0, 400);
            _recent.Enqueue($"{DateTime.Now:HH:mm:ss} {message}");
            while (_recent.Count > 5) _recent.Dequeue();
            if (force || (DateTime.UtcNow - _lastUpdate).TotalSeconds >= 5)
            {
                await _update(Summary);
                _lastUpdate = DateTime.UtcNow;
            }
        }
    }
}
