using RMuseum.Models.Ganjoor;
using RMuseum.Services.Implementation;
using Xunit;

public class PoemTypedSearchTextTests
{
    private static GanjoorVerse Verse(int order, VersePosition position, string text) =>
        new GanjoorVerse { VOrder = order, VersePosition = position, Text = text };

    [Fact]
    public void MixedTextIsClassifiedAndOrderedWithoutChangingLegacyText()
    {
        var poem = new GanjoorPoem { PlainText = "legacy", Title = "عنوان" };
        PoemTypedSearchText.Update(poem, new[] {
            Verse(6, VersePosition.Left, "دوم"),
            Verse(1, VersePosition.Right, "می‌روم"),
            Verse(2, VersePosition.Paragraph, "نثر،"),
            Verse(3, VersePosition.Comment, "توضیح"),
            Verse(4, VersePosition.Single, "آزاد"),
            Verse(5, VersePosition.CenteredVerse1, "بند"),
            Verse(7, VersePosition.CenteredVerse2, "پایان")
        });
        Assert.Equal(string.Join(Environment.NewLine, "می روم", "بند", "دوم", "پایان"), poem.PlainTextTraditionalVerse);
        Assert.Equal("نثر", poem.PlainTextProse);
        Assert.Equal("آزاد", poem.PlainTextFreeVerse);
        Assert.Equal("legacy", poem.PlainText);
    }

    [Fact]
    public void ReclassificationAndDeletionReplacePreviousValues()
    {
        var poem = new GanjoorPoem();
        var verse = Verse(1, VersePosition.Paragraph, "متن");
        PoemTypedSearchText.Update(poem, new[] { verse });
        Assert.Equal("متن", poem.PlainTextProse);
        verse.VersePosition = VersePosition.Single;
        verse.Text = "تازه";
        PoemTypedSearchText.Update(poem, new[] { verse });
        Assert.Equal("", poem.PlainTextProse);
        Assert.Equal("تازه", poem.PlainTextFreeVerse);
        PoemTypedSearchText.Update(poem, Array.Empty<GanjoorVerse>());
        Assert.Equal("", poem.PlainTextTraditionalVerse);
        Assert.Equal("", poem.PlainTextProse);
        Assert.Equal("", poem.PlainTextFreeVerse);
    }
}
