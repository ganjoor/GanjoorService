using RMuseum.Services.Implementation;
using Xunit;

public class SorudMetreParserTests
{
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
    public void RecognizedResponses(string html, string expected)
    {
        Assert.True(SorudMetreParser.TryParse(html, out var metre));
        Assert.Equal(expected, metre);
    }

    [Theory]
    [InlineData("<html>Service unavailable</html>")]
    [InlineData("<span id='lblMetricBottom'></span><span>'wrong' - «wrong»</span>")]
    public void UnexpectedResponses(string html)
    {
        Assert.False(SorudMetreParser.TryParse(html, out _));
    }
}
