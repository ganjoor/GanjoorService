using System;
using System.Collections.Generic;
using System.Linq;
using RMuseum.Models.Ganjoor;
using RMuseum.Models.Ganjoor.ViewModels;

namespace GanjooRazor.Utils
{
    /// <summary>
    /// Build tag pickers and review labels using the persisted couplet
    /// indices, not a second numbering of the poem's verse positions.
    /// </summary>
    public static class EditorCoupletHelper
    {
        public sealed class Couplet
        {
            public int Index { get; set; }
            public string Text { get; set; }
            public string FirstHemistich { get; set; }
            public string SecondHemistich { get; set; }
        }

        public static Couplet[] Build(IEnumerable<GanjoorVerseViewModel> verses)
        {
            return (verses ?? Array.Empty<GanjoorVerseViewModel>())
                .Where(v => v.VersePosition != VersePosition.Comment &&
                            v.CoupletIndex.HasValue &&
                            v.CoupletIndex.Value >= 0)
                .OrderBy(v => v.VOrder)
                .GroupBy(v => v.CoupletIndex.Value)
                .OrderBy(g => g.Key)
                .Select(g =>
                {
                    var first = g.Where(v =>
                        v.VersePosition == VersePosition.Right ||
                        v.VersePosition == VersePosition.CenteredVerse1 ||
                        v.VersePosition == VersePosition.Paragraph ||
                        v.VersePosition == VersePosition.Single).ToArray();
                    var second = g.Where(v =>
                        v.VersePosition == VersePosition.Left ||
                        v.VersePosition == VersePosition.CenteredVerse2)
                        .ToArray();

                    // An empty paragraph can serve as the first half of
                    // a couplet whose actual text is on the left. Keep
                    // that text in the second hemistich for word offsets.
                    // If several rows compete for one hemistich, do not
                    // invent a combined string with invalid word offsets.
                    return new Couplet
                    {
                        Index = g.Key,
                        Text = string.Join(" - ", g.Select(v => v.Text)
                            .Where(t => !string.IsNullOrWhiteSpace(t))),
                        FirstHemistich = first.Length == 1
                            ? first[0].Text : null,
                        SecondHemistich = second.Length == 1
                            ? second[0].Text : null
                    };
                }).ToArray();
        }

        public static Tuple<int, string>[] GetTextCouplets(
            IEnumerable<GanjoorVerseViewModel> verses)
        {
            return Build(verses)
                .Select(c => Tuple.Create(c.Index, c.Text)).ToArray();
        }

        public static Dictionary<int, Tuple<string, string>> GetHemistichs(
            IEnumerable<GanjoorVerseViewModel> verses)
        {
            return Build(verses).ToDictionary(c => c.Index,
                c => Tuple.Create(c.FirstHemistich, c.SecondHemistich));
        }
    }
}
