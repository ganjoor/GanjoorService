using RMuseum.Models.Ganjoor;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace RMuseum.Services.Implementation
{
    /// <summary>Maintains the classified searchable text derived from poem verses.</summary>
    public static class PoemTypedSearchText
    {
        /// <summary>Regenerates all classified fields without changing legacy PlainText.</summary>
        public static void Update(GanjoorPoem poem, IEnumerable<GanjoorVerse> verses)
        {
            var traditional = new StringBuilder();
            var prose = new StringBuilder();
            var free = new StringBuilder();
            foreach (var verse in verses.OrderBy(v => v.VOrder))
            {
                if (verse.VersePosition == VersePosition.Comment)
                    continue;
                var target = verse.VersePosition == VersePosition.Paragraph ? prose
                    : verse.VersePosition == VersePosition.Single ? free : traditional;
                target.AppendLine(LanguageUtils.MakeTextSearchable(verse.Text ?? string.Empty));
            }
            poem.PlainTextTraditionalVerse = traditional.ToString().Trim();
            poem.PlainTextProse = prose.ToString().Trim();
            poem.PlainTextFreeVerse = free.ToString().Trim();
        }
    }
}
