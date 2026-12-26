using GanjooRazor.Areas.User.Pages;
using GanjooRazor.Utils;
using Newtonsoft.Json.Linq;
using RMuseum.Models.Ganjoor;
using RMuseum.Models.Ganjoor.ViewModels;
using Xunit;

namespace Ganjoor.Search.Tests;

public class EditorCoupletTests
{
    // Same arrangement as poem 86573, vorders 8–14: two normal
    // hemistichs, an empty paragraph with a left hemistich, an unpaired
    // right hemistich, and two independent centered verses.
    private static GanjoorVerseViewModel[] ReportedPattern() =>
        new[]
        {
            Verse(8, 5, VersePosition.Right, "مصرع اول"),
            Verse(9, 5, VersePosition.Left, "مصرع دوم"),
            Verse(10, 6, VersePosition.Paragraph, ""),
            Verse(11, 6, VersePosition.Left, "شهر ما شهر فرنگست پی دخلت باش"),
            Verse(12, 7, VersePosition.Right, "مصرع تنها"),
            Verse(13, 8, VersePosition.CenteredVerse1, "بند اول"),
            Verse(14, 9, VersePosition.CenteredVerse1, "بند دوم")
        };

    [Fact]
    public void Empty_paragraph_and_left_verse_form_one_addressable_couplet()
    {
        var couplets = EditorCoupletHelper.GetTextCouplets(ReportedPattern());

        Assert.Equal(new[] { 5, 6, 7, 8, 9 },
            couplets.Select(c => c.Item1).ToArray());
        Assert.Equal("مصرع اول - مصرع دوم", couplets[0].Item2);
        Assert.Equal("شهر ما شهر فرنگست پی دخلت باش", couplets[1].Item2);
        Assert.Equal("مصرع تنها", couplets[2].Item2);
        Assert.Equal("بند دوم", couplets[4].Item2);
    }

    [Fact]
    public void Editor_serializes_unique_keys_and_preserves_hemistich_positions()
    {
        var verses = ReportedPattern();
        var editor = new EditorModel
        {
            PageInformation = new GanjoorPageCompleteViewModel
            {
                Poem = new GanjoorPoemCompleteViewModel { Verses = verses }
            },
            Couplets = EditorCoupletHelper.GetTextCouplets(verses)
        };

        var geo = JObject.Parse(editor.GeoDateTagCoupletTextsJson);
        Assert.Equal(5, geo.Properties().Count());
        Assert.Equal(verses[3].Text, (string)geo["6"]);

        var lit = JArray.Parse(editor.LiteraryCoupletsJson);
        var c = lit.Single(v => (int)v["n"] == 6);
        Assert.Equal("", (string)c["m1"]);
        Assert.Equal(verses[3].Text, (string)c["m2"]);
        Assert.Equal(verses[3].Text, (string)c["text"]);

        var review = LiteraryDisplayContext.GetHemistichs(verses);
        Assert.Equal("", review[6].Item1);
        Assert.Equal(verses[3].Text, review[6].Item2);

        Assert.Equal(7, editor.GetVerseCoupletNumber(verses[2]));
        Assert.Equal(7, editor.GetVerseCoupletNumber(verses[3]));
        Assert.Equal(8, editor.GetVerseCoupletNumber(verses[4]));
        Assert.Equal(10, editor.TotalCoupletsCount);
    }

    [Fact]
    public void Keeps_stored_gaps_and_orders_text_by_verse_order()
    {
        var verses = new[]
        {
            Verse(4, 8, VersePosition.Left, "دوم"),
            Verse(3, 8, VersePosition.Right, "اول"),
            Verse(2, null, VersePosition.Comment, "توضیح"),
            Verse(1, 2, VersePosition.Paragraph, "نثر"),
            Verse(5, 10, VersePosition.CenteredVerse1, "بند"),
            Verse(6, 10, VersePosition.CenteredVerse2, "دنباله"),
            Verse(7, 12, VersePosition.Single, "شعر آزاد"),
            Verse(8, null, VersePosition.Right, "بدون شناسه"),
            Verse(9, -1, VersePosition.Left, "شماره نامعتبر")
        };

        var couplets = EditorCoupletHelper.Build(verses);
        Assert.Equal(new[] { 2, 8, 10, 12 },
            couplets.Select(c => c.Index).ToArray());
        Assert.Equal("نثر", couplets[0].Text);
        Assert.Equal("اول - دوم", couplets[1].Text);
        Assert.Equal("بند - دنباله", couplets[2].Text);
        Assert.Equal("شعر آزاد", couplets[3].Text);
        Assert.Equal("دنباله", couplets[2].SecondHemistich);
    }

    [Fact]
    public void Ambiguous_hemistich_is_not_combined_into_invalid_word_offsets()
    {
        var verses = new[]
        {
            Verse(1, 0, VersePosition.Right, "الف"),
            Verse(2, 0, VersePosition.Right, "ب"),
            Verse(3, 0, VersePosition.Left, "ج")
        };
        var couplet = Assert.Single(EditorCoupletHelper.Build(verses));
        Assert.Equal("الف - ب - ج", couplet.Text);
        Assert.Null(couplet.FirstHemistich);
        Assert.Equal("ج", couplet.SecondHemistich);
    }

    [Fact]
    public void Missing_poem_data_does_not_break_tag_json()
    {
        var editor = new EditorModel();
        Assert.Empty(JObject.Parse(editor.GeoDateTagCoupletTextsJson));
        Assert.Empty(JArray.Parse(editor.LiteraryCoupletsJson));
        Assert.Empty(EditorCoupletHelper.Build(null));
    }

    private static GanjoorVerseViewModel Verse(int order, int? index,
        VersePosition position, string text)
    {
        return new GanjoorVerseViewModel
        {
            Id = order,
            VOrder = order,
            CoupletIndex = index,
            VersePosition = position,
            Text = text
        };
    }
}
