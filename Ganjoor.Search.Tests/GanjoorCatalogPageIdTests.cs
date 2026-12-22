#nullable enable

using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using RMuseum.Controllers;
using RMuseum.Models.Ganjoor.ViewModels;
using RMuseum.Services;
using RSecurityBackend.Models.Generic;
using Xunit;

namespace Ganjoor.Search.Tests;

public class GanjoorCatalogPageIdTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Poet_catalog_keeps_optional_ids_out_of_public_cache(
        bool enrichedFirst)
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var (controller, proxy) = CreateController(cache);

        if (enrichedFirst)
            Assert.Equal(100, Poet(await controller.GetPoets(true)).PageId);

        Assert.Null(Poet(await controller.GetPoets()).PageId);
        Assert.Equal(100, Poet(await controller.GetPoets(true)).PageId);
        Assert.Null(Poet(await controller.GetPoets()).PageId);

        Assert.Equal(enrichedFirst
            ? new[] { true, false, true }
            : new[] { false, true }, proxy.PoetCalls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Book_catalog_keeps_optional_ids_out_of_public_cache(
        bool enrichedFirst)
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var (controller, proxy) = CreateController(cache);

        if (enrichedFirst)
        {
            Assert.Equal(200, Book(await controller.GetBookCatalog(
                includePageId: true)).PageId);
        }

        Assert.Null(Book(await controller.GetBookCatalog()).PageId);
        Assert.Equal(200, Book(await controller.GetBookCatalog(
            includePageId: true)).PageId);
        Assert.Null(Book(await controller.GetBookCatalog()).PageId);

        Assert.Equal(enrichedFirst
            ? new[] { true, false, true }
            : new[] { false, true }, proxy.BookCalls);
    }

    private static GanjoorPoetViewModel Poet(IActionResult action)
    {
        var result = Assert.IsType<OkObjectResult>(action);
        return Assert.Single(Assert.IsType<GanjoorPoetViewModel[]>(result.Value));
    }

    private static GanjoorBookViewModel Book(IActionResult action)
    {
        var result = Assert.IsType<OkObjectResult>(action);
        return Assert.Single(Assert.IsType<GanjoorBookViewModel[]>(result.Value));
    }

    private static (GanjoorController, CatalogServiceProxy) CreateController(
        IMemoryCache cache)
    {
        var service = DispatchProxy.Create<IGanjoorService, CatalogServiceProxy>();
        var proxy = (CatalogServiceProxy)(object)service;
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AggressiveCacheEnabled"] = "true"
            })
            .Build();

        return (new GanjoorController(service, null!, null!, null!,
            cache, configuration, null!), proxy);
    }

    // Only the two catalog calls are used by these controller tests.
    public class CatalogServiceProxy : DispatchProxy
    {
        public List<bool> PoetCalls { get; } = new();
        public List<bool> BookCalls { get; } = new();

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == nameof(IGanjoorService.GetPoets))
            {
                bool includePageId = (bool)args![2]!;
                PoetCalls.Add(includePageId);
                return Task.FromResult(
                    new RServiceResult<GanjoorPoetViewModel[]>(new[]
                    {
                        new GanjoorPoetViewModel
                        {
                            Id = 1,
                            PageId = includePageId ? 100 : null
                        }
                    }));
            }

            if (targetMethod?.Name == nameof(IGanjoorService.GetBookCatalogAsync))
            {
                bool includePageId = (bool)args![2]!;
                BookCalls.Add(includePageId);
                return Task.FromResult(
                    new RServiceResult<GanjoorBookViewModel[]>(new[]
                    {
                        new GanjoorBookViewModel
                        {
                            Id = 2,
                            PageId = includePageId ? 200 : null
                        }
                    }));
            }

            throw new NotSupportedException(targetMethod?.Name);
        }
    }
}
