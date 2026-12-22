#nullable enable

using System.Reflection;
using System.Security.Claims;
using GanjooRazor.Pages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using RMuseum.Controllers;
using RMuseum.DbContext;
using RMuseum.Models.Ganjoor;
using RMuseum.Services.Implementation;
using RSecurityBackend.Models.Generic;
using RSecurityBackend.Services;
using Xunit;

namespace Ganjoor.Search.Tests;

public class GanjoorRecentPoemsTests
{
    [Fact]
    public void Query_limits_results_and_uses_only_the_readers_public_poems()
    {
        var user = Guid.NewGuid();
        var visits = Enumerable.Range(1, 10)
            .Select(i => Visit(user, i, true)).ToList();
        visits.Add(Visit(Guid.NewGuid(), 100, true));
        visits.Add(Visit(user, 101, false));
        visits.Add(Visit(null, 102, true));

        var result = UserVisitsTrackingService.RecentPoemsQuery(
            visits.AsQueryable(), user).ToArray();

        Assert.Equal(new[] { 10, 9, 8, 7, 6, 5 },
            result.Select(item => item.PoemId));
        Assert.All(result, item =>
        {
            Assert.Equal($"/poet/sh{item.PoemId}", item.FullUrl);
            Assert.Equal($"poem {item.PoemId}", item.FullTitle);
        });
    }

    private static GanjoorUserPoemVisit Visit(
        Guid? user, int id, bool published)
    {
        return new GanjoorUserPoemVisit
        {
            Id = Guid.NewGuid(),
            UserId = user,
            PoemId = id,
            DateTime = new DateTime(2026, 1, 1).AddMinutes(id),
            Poem = new GanjoorPoem
            {
                Id = id,
                FullUrl = $"/poet/sh{id}",
                FullTitle = $"poem {id}",
                Cat = new GanjoorCat
                {
                    Poet = new GanjoorPoet { Published = published }
                }
            }
        };
    }

    [Theory]
    [InlineData("", "True")]
    [InlineData("False", "True")]
    [InlineData("True", "")]
    [InlineData("True", "False")]
    [InlineData("True", "invalid")]
    public async Task Disabled_preferences_do_not_query_history(
        string keepHistory, string showRecent)
    {
        var user = Guid.NewGuid();
        var options = CreateOptions(user, keepHistory, showRecent);
        // No context is needed while either preference is off.
        var service = new UserVisitsTrackingService(null!, options);
        Assert.False((await service.GetRecentPoemsEnabledAsync(user)).Result);
        Assert.Empty((await service.GetRecentPoemsAsync(user)).Result);
    }

    [Fact]
    public async Task Both_preferences_must_be_enabled()
    {
        var user = Guid.NewGuid();
        var options = CreateOptions(user, "True", "True");
        var service = new UserVisitsTrackingService(null!, options);
        Assert.True((await service.GetRecentPoemsEnabledAsync(user)).Result);
    }

    [Fact]
    public async Task Display_cannot_be_enabled_when_tracking_is_disabled()
    {
        var user = Guid.NewGuid();
        var options = CreateOptions(user, "False", "");
        var service = new UserVisitsTrackingService(null!, options);
        var result = await service.SetRecentPoemsEnabledAsync(user, true);
        Assert.False(result.Result);
        Assert.False(string.IsNullOrEmpty(result.ExceptionString));
    }

    private static IRGenericOptionsService CreateOptions(
        Guid user, string keep, string show)
    {
        var options = DispatchProxy.Create<
            IRGenericOptionsService, RecentOptionsProxy>();
        var proxy = (RecentOptionsProxy)(object)options;
        proxy.User = user;
        proxy.Keep = keep;
        proxy.Show = show;
        return options;
    }

    public class RecentOptionsProxy : DispatchProxy
    {
        public Guid User;
        public string Keep = "";
        public string Show = "";

        protected override object? Invoke(
            MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal("GetValueAsync", targetMethod?.Name);
            Assert.NotNull(args);
            Assert.Equal(User, Assert.IsType<Guid>(args[1]));
            Assert.Null(args[2]);

            var value = args[0] switch
            {
                "KeepHistory" => Keep,
                "ShowRecentPoemsOnHome" => Show,
                _ => throw new InvalidOperationException()
            };
            return Task.FromResult(new RServiceResult<string>(value));
        }
    }

    [Fact]
    public void Ef_has_recent_visit_index_and_bounded_sql_projection()
    {
        using var settings = System.Text.Json.JsonDocument.Parse(
            File.ReadAllText("appsettings.json"));
        Assert.Equal("false", settings.RootElement
            .GetProperty("DatabaseMigrate").GetString());

        var options = new DbContextOptionsBuilder<RMuseumDbContext>()
            .UseSqlServer("Server=localhost;Database=GanjoorRecentTest;" +
                          "Integrated Security=true;TrustServerCertificate=true")
            .Options;
        using var context = new RMuseumDbContext(options);

        var entity = context.Model.FindEntityType(
            typeof(GanjoorUserPoemVisit));
        Assert.NotNull(entity);
        Assert.Contains(entity.GetIndexes(), index =>
            index.Properties.Select(p => p.Name)
                .SequenceEqual(new[] { "UserId", "DateTime", "Id" }));

        var sql = UserVisitsTrackingService.RecentPoemsQuery(
            context.GanjoorUserPoemVisits.AsNoTracking(), Guid.NewGuid())
            .ToQueryString();
        Assert.Contains("TOP(", sql);
        Assert.Contains("[FullTitle]", sql);
        Assert.Contains("[FullUrl]", sql);
        Assert.Contains("[Published]", sql);
        Assert.DoesNotContain("[PlainText]", sql);
        Assert.DoesNotContain("[HtmlText]", sql);
        Assert.DoesNotContain("[GanjoorVerses]", sql);
    }

    [Fact]
    public async Task Anonymous_proxy_request_is_rejected()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        using var client = new HttpClient();
        var model = new RecentPoemsModel(client, config)
        {
            PageContext = new PageContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };
        Assert.IsType<UnauthorizedObjectResult>(await model.OnGetAsync());
        var cache = typeof(RecentPoemsModel)
            .GetCustomAttribute<ResponseCacheAttribute>();
        Assert.NotNull(cache);
        Assert.True(cache.NoStore);
    }

    [Fact]
    public async Task Controller_rejects_missing_user_and_requires_auth()
    {
        var controller = new UserVisitsTrackingController(null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity())
                }
            }
        };
        Assert.IsType<UnauthorizedResult>(
            await controller.GetRecentPoemsAsync());
        Assert.IsType<UnauthorizedResult>(
            await controller.GetRecentPoemsEnabledAsync());
        Assert.IsType<UnauthorizedResult>(
            await controller.SetRecentPoemsEnabledAsync(true));

        foreach (var name in new[]
        {
            nameof(controller.GetRecentPoemsAsync),
            nameof(controller.GetRecentPoemsEnabledAsync),
            nameof(controller.SetRecentPoemsEnabledAsync)
        })
        {
            var method = typeof(UserVisitsTrackingController).GetMethod(name);
            Assert.NotNull(method?.GetCustomAttribute<AuthorizeAttribute>());
        }

        Assert.True(typeof(UserVisitsTrackingController)
            .GetMethod(nameof(controller.GetRecentPoemsAsync))!
            .GetCustomAttribute<ResponseCacheAttribute>()!.NoStore);
    }
}
