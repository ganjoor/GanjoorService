using RMuseum.Models.Ganjoor;
using System.Collections.Generic;

namespace RMuseum.Services.Implementation
{
    public partial class GanjoorService
    {
        // Keep the legacy title and ordering semantics at each existing call site.
        private static void UpdatePoemSearchableTexts(GanjoorPoem poem, List<GanjoorVerse> verses, string title = null)
        {
            poem.PlainText = PreparePlainText(verses, title);
            PoemTypedSearchText.Update(poem, verses);
        }
    }
}
