using RMuseum.Services.Implementation;
using Xunit;

public class SorudMetreParserTests
{
    [Fact]
    public void PreservesPhoneticMarks()
    {
        Assert.Equal("کسرهٔ اضافه، ماهِ من", SorudMetreParser.PrepareText(" كسرهٔ اضافه، ماهِ من "));
        Assert.True(SorudMetreParser.RequiresEzafe("<table id='tblGenitive'>"));
        Assert.False(SorudMetreParser.RequiresEzafe("<div id='tblGenitive'>"));
    }

    [Fact]
    public void CurrentResponse()
    {
        var html = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Sorud-current.html"));
        Assert.True(SorudMetreParser.TryParse(html, out var metre));
        Assert.Equal("فعلاتن فعلاتن فعلاتن فعلن", metre);
    }

    [Theory]
    [InlineData("<span id=\"ctl00_MainContent_lblMetricBottom\">آهنگ ('فاعلاتن فاعلن' - «رمل»)</span>", "فاعلاتن فاعلن")]
    [InlineData("<span id='lblMetricTop'>آهنگ (&#39;فاعلاتن فاعلن&#39; - &#171;رمل&#187;)</span>", "فاعلاتن فاعلن")]
    [InlineData("<span id='lblMetricBottom'>آهنگِ همه‌ی بندها شناسایی نشد.</span>", null)]
    [InlineData("<span id='lblMetricBottom'></span>", null)]
    [InlineData("<span id='lblMetricBottom'>&nbsp;</span>", null)]
    [InlineData("<span id='lblMetricBottom'></span><span id='lblMetricTop'>'فاعلاتن فاعلن' - «رمل»</span>", "فاعلاتن فاعلن")]
    public void RecognizedResponses(string html, string expected)
    {
        Assert.True(SorudMetreParser.TryParse(html, out var metre));
        Assert.Equal(expected, metre);
    }

    [Theory]
    [InlineData("<html>Service unavailable</html>")]
    [InlineData("<span id='lblMetricBottom'>unexpected</span>")]
    public void UnexpectedResponses(string html)
    {
        Assert.False(SorudMetreParser.TryParse(html, out _));
    }
}
