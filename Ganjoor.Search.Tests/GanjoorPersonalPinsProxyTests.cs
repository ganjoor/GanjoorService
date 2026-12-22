#nullable enable

using GanjooRazor.Pages;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Ganjoor.Search.Tests;

public class GanjoorPersonalPinsProxyTests
{
    private static PersonalPinsModel CreateModel(bool readOnly = false,
        bool offline = false)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ReadOnlyMode"] = readOnly.ToString(),
                ["OfflineMode"] = offline.ToString()
            }).Build();
        return new PersonalPinsModel(new HttpClient(), config)
        {
            PageContext = new PageContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };
    }

    [Fact]
    public async Task Anonymous_requests_are_rejected_before_contacting_API()
    {
        var model = CreateModel();
        Assert.IsType<UnauthorizedObjectResult>(await model.OnGetAsync(null));
        Assert.IsType<UnauthorizedObjectResult>(await model.OnGetAsync(1));
        Assert.IsType<UnauthorizedObjectResult>(
            await model.OnPostPinAsync(1, null!));
        Assert.IsType<UnauthorizedObjectResult>(
            await model.OnPostPinAsync(null, "/hafez"));
        Assert.IsType<UnauthorizedObjectResult>(
            await model.OnPostUnpinAsync(1));
        Assert.IsType<UnauthorizedObjectResult>(
            await model.OnPostOrderAsync(new[] { 1 }));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Readonly_and_offline_modes_block_pin_requests(
        bool readOnly, bool offline)
    {
        var model = CreateModel(readOnly, offline);
        var result = Assert.IsType<ObjectResult>(
            await model.OnPostPinAsync(1, null!));
        Assert.Equal(503, result.StatusCode);
    }

    [Theory]
    [InlineData("//example.com")]
    [InlineData("/\\example.com")]
    [InlineData("https://example.com")]
    [InlineData("")]
    public async Task Invalid_canonical_URL_is_rejected(string fullUrl)
    {
        var model = CreateModel();
        Assert.IsType<BadRequestObjectResult>(
            await model.OnPostPinAsync(null, fullUrl));
    }

    [Fact]
    public void Personal_responses_are_not_cacheable()
    {
        var attr = Assert.IsType<ResponseCacheAttribute>(Assert.Single(
            typeof(PersonalPinsModel).GetCustomAttributes(
                typeof(ResponseCacheAttribute), true)));
        Assert.True(attr.NoStore);
        Assert.Equal(ResponseCacheLocation.None, attr.Location);
    }
}
