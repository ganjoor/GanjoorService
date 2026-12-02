using RMuseum.Models.Ganjoor;
using RMuseum.Services.Implementation;
using Xunit;

namespace Ganjoor.Search.Tests;

public class PoemTextTypeSearchTests
{
    [Theory]
    [InlineData(1, "PlainTextTraditionalVerse")]
    [InlineData(2, "PlainTextProse")]
    [InlineData(3, "PlainTextTraditionalVerse,PlainTextProse")]
    [InlineData(4, "PlainTextFreeVerse")]
    [InlineData(5, "PlainTextTraditionalVerse,PlainTextFreeVerse")]
    [InlineData(6, "PlainTextProse,PlainTextFreeVerse")]
    [InlineData(7, "PlainText")]
    public void PredicateUsesOnlySelectedColumns(int mask, string columns)
    {
        var expression = PoemTextTypeSearch.Predicate(mask, "\"دل من\"").ToString();
        foreach (var column in new[] { "PlainText", "PlainTextTraditionalVerse", "PlainTextProse", "PlainTextFreeVerse" })
            Assert.Equal(columns.Split(',').Contains(column), expression.Contains("p." + column + ","));
        Assert.Equal(columns.Contains(','), expression.Contains("OrElse"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(8)]
    public void InvalidMasksAreRejected(int mask)
    {
        Assert.False(PoemTextTypeSearch.IsValid(mask));
        Assert.Throws<ArgumentOutOfRangeException>(() => PoemTextTypeSearch.Predicate(mask, "عشق"));
    }

    [Theory]
    [InlineData(1, "شعر اول|شعر دوم")]
    [InlineData(2, "نثر")]
    [InlineData(3, "شعر اول|نثر|شعر دوم")]
    [InlineData(4, "آزاد")]
    [InlineData(5, "شعر اول|آزاد|شعر دوم")]
    [InlineData(6, "نثر|آزاد")]
    public void ExcerptsContainOnlySelectedTypesInOriginalOrder(int mask, string expected)
    {
        GanjoorVerse[] verses = [
            new() { VOrder = 5, VersePosition = VersePosition.Left, Text = "شعر دوم" },
            new() { VOrder = 2, VersePosition = VersePosition.Paragraph, Text = "نثر" },
            new() { VOrder = 4, VersePosition = VersePosition.Single, Text = "آزاد" },
            new() { VOrder = 1, VersePosition = VersePosition.Right, Text = "شعر اول" },
            new() { VOrder = 3, VersePosition = VersePosition.Comment, Text = "توضیح" }
        ];
        Assert.Equal(expected.Replace("|", Environment.NewLine), PoemTextTypeSearch.ExcerptText(mask, verses));
    }
}
