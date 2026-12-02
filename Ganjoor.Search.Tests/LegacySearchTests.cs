using System.Net;
using System.Text;
using GanjooRazor.Pages;
using GanjooRazor.Utils;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Ganjoor.Search.Tests;

public class LegacySearchTests
{
    [Theory]
    [InlineData("?s=عشق", "عشق", 0, 0, 1, false, false, "")]
    [InlineData("?s=عشق&author=2", "عشق", 2, 0, 1, false, false, "")]
    [InlineData("?s=عشق&author=2&cat=24&page=2", "عشق", 2, 24, 2, false, false, "")]
    [InlineData("?s=عشق&author=7&cat=1665", "عشق", 7, 1665, 1, false, false, "")]
    [InlineData("?s=عشق&author=0&cat=24", "عشق", 0, 0, 1, false, false, "")]
    [InlineData("?s=عشق&e=2&e=3&e=4&page=2", "عشق", 0, 0, 2, false, false, "2,3,4")]
    [InlineData("?s=دل+من&es=1", "\"دل من\"", 0, 0, 1, true, true, "")]
    [InlineData("?s=%22دل%20من%22", "\"دل من\"", 0, 0, 1, false, true, "")]
    [InlineData("?s=دل+من", "دل من", 0, 0, 1, false, false, "")]
    [InlineData("?s=مي%E2%80%8Cروم", "می روم", 0, 0, 1, false, false, "")]
    [InlineData("?s=عشق&i=2&i=7&page=2", "عشق", 0, 0, 2, false, false, "")]
    [InlineData("?s=عشق&i=2&i=7&e=2", "عشق", 0, 0, 1, false, false, "2")]
    [InlineData("?s=دل+من&es=1&i=2&i=2", "\"دل من\"", 0, 0, 1, true, true, "")]
    [InlineData("?s=عشق&ic=24&ic=1665&page=2", "عشق", 0, 0, 2, false, false, "")]
    [InlineData("?s=عشق&ec=1665", "عشق", 0, 0, 1, false, false, "")]
    [InlineData("?s=عشق&i=2&ic=-1665", "عشق", 0, 0, 1, false, false, "")]
    [InlineData("?s=عشق&t=1", "عشق", 0, 0, 1, false, false, "")]
    [InlineData("?s=عشق&t=2&i=7&page=2", "عشق", 0, 0, 2, false, false, "")]
    [InlineData("?s=عشق&t=4&ec=1665", "عشق", 0, 0, 1, false, false, "")]
    [InlineData("?s=دل+من&es=1&t=3", "\"دل من\"", 0, 0, 1, true, true, "")]
    [InlineData("?s=عشق&t=5", "عشق", 0, 0, 1, false, false, "")]
    [InlineData("?s=عشق&t=6", "عشق", 0, 0, 1, false, false, "")]
    [InlineData("?s=عشق&t=7", "عشق", 0, 0, 1, false, false, "")]
    public async Task Legacy_url_reaches_existing_api(string query, string term, int poet, int cat,
        int page, bool exact, bool quoted, string exclusions)
    {
        Assert.True(File.Exists("appsettings.json"), "Run tests from the test output directory (VSTest default).");
        using var handler = new FakeApi(page);
        using var client = new HttpClient(handler);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var model = new SearchModel(client, new ConfigurationBuilder().Build(), new PoetCacheService(client, cache));
        var http = new DefaultHttpContext();
        var uri = new Uri("https://ganjoor.net/search" + query);
        http.Request.Scheme = uri.Scheme;
        http.Request.Host = new HostString(uri.Host);
        http.Request.Path = uri.AbsolutePath;
        http.Request.QueryString = new QueryString(uri.Query);
        model.PageContext = new PageContext(new ActionContext(http, new RouteData(), new PageActionDescriptor()))
        {
            ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary())
        };
        Assert.IsType<PageResult>(await model.OnGetAsync());
        Assert.Null(model.LastError);
        Assert.Equal(term, model.Query);
        Assert.Equal(exact, model.ExactSearch);
        Assert.Equal(quoted, model.Quoted);
        Assert.Equal(poet, model.PoetId);
        Assert.Equal(cat, model.CatId);
        var expected = exclusions.Split(',', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(expected.Select(int.Parse).ToArray(), model.ExceptPoetId);
        var request = Assert.Single(handler.SearchRequests);
        var parameters = QueryHelpers.ParseQuery(request.Query);
        Assert.Equal(term, parameters["term"].ToString());
        Assert.Equal(poet.ToString(), parameters["poetId"].ToString());
        Assert.Equal(cat.ToString(), parameters["catId"].ToString());
        Assert.Equal(page.ToString(), parameters["PageNumber"].ToString());
        Assert.Equal("20", parameters["PageSize"].ToString());
        var mask = QueryHelpers.ParseQuery(uri.Query).TryGetValue("t", out var typeValues) ? int.Parse(typeValues.ToString()) : 7;
        Assert.Equal(mask, model.TextType);
        if (mask == 7)
        {
            Assert.False(parameters.ContainsKey("t"));
            Assert.DoesNotContain("&t=", model.PagingToolsHtml);
        }
        else
        {
            Assert.Equal(mask.ToString(), parameters["t"].ToString());
            Assert.Contains($"&t={mask}", model.PagingToolsHtml);
            Assert.Contains($"&t={mask}", model.IncludeUrl);
            Assert.True(model.HasExtendedScope);
        }
        Assert.Equal(expected, parameters.TryGetValue("e", out var eValues) ? eValues.ToArray() : Array.Empty<string>());
        var included = QueryHelpers.ParseQuery(uri.Query).TryGetValue("i", out var ids) ? ids.Select(int.Parse).Distinct().ToArray() : Array.Empty<int>();
        Assert.Equal(included, model.IncludePoetId);
        Assert.Equal(included.Select(x => x.ToString()).ToArray(), parameters.TryGetValue("i", out var actualIds) ? actualIds.ToArray() : Array.Empty<string>());
        foreach (var key in new[] { "ic", "ec" })
        {
            var rules = QueryHelpers.ParseQuery(uri.Query).TryGetValue(key, out var ruleValues) ? ruleValues.Select(int.Parse).Distinct().ToArray() : Array.Empty<int>();
            Assert.Equal(rules, key == "ic" ? model.IncludeCategoryId : model.ExcludeCategoryId);
            Assert.Equal(rules.Select(x => x.ToString()).ToArray(), parameters.TryGetValue(key, out var actualRules) ? actualRules.ToArray() : Array.Empty<string>());
            foreach (var rule in rules) Assert.Contains($"&{key}={rule}", model.PagingToolsHtml);
        }
        foreach (var id in included) Assert.Contains($"&i={id}", model.PagingToolsHtml);
        Assert.Contains("hilite", Assert.Single(model.Poems).PlainText);
        Assert.Contains("page=", model.PagingToolsHtml);
        foreach (var e in expected) Assert.Contains($"&e={e}", model.PagingToolsHtml);
        if (cat != 0) Assert.Contains($"&cat={cat}", model.PagingToolsHtml);
    }

    private sealed class FakeApi(int page) : HttpMessageHandler
    {
        public List<Uri> SearchRequests { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!;
            var path = uri.AbsolutePath;
            string json;
            if (path == "/api/ganjoor/poets")
                json = "[{\"id\":2,\"name\":\"حافظ\"},{\"id\":7,\"name\":\"سعدی\"}]";
            else if (path.StartsWith("/api/ganjoor/cat/") || path.StartsWith("/api/ganjoor/poet/"))
                json = "{\"cat\":{\"title\":\"نمونه\",\"fullUrl\":\"/sample\",\"ancestors\":[]}}";
            else if (path == "/api/ganjoor/poems/search")
            {
                SearchRequests.Add(uri);
                json = "[{\"id\":123,\"plainText\":\"عشق دل من می روم\"}]";
            }
            else throw new InvalidOperationException($"Unexpected API request: {uri}");
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
            response.Headers.TryAddWithoutValidation("paging-headers", $"{{\"currentPage\":{page},\"totalPages\":5,\"totalCount\":100,\"pageSize\":20}}");
            return Task.FromResult(response);
        }
    }
}
