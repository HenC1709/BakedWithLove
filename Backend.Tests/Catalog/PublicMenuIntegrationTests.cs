using BakedWithLove.Api.Data;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Scheduling;
using Microsoft.EntityFrameworkCore;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Tests.Catalog;

public sealed class PublicMenuIntegrationTests
{
    private static async Task<JsonNode> Get(PublicMenuHost host, string query = "", int status = 200)
    {
        using var response = await host.Client.GetAsync("/api/menu" + query);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        Assert.Null(response.Headers.Location);
        var json = (await response.Content.ReadFromJsonAsync<JsonNode>())!;
        if (status != 200)
        {
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal(status, (int)json["status"]!);
            Assert.Equal(status == 400 ? "invalid_request" : "publication_unavailable", (string?)json["code"]);
            Assert.All(json.AsObject(), p => Assert.Contains(p.Key, new[] { "type", "title", "status", "code" }));
        }
        return json;
    }

    private static JsonNode Expected(Guid revision, long sequence, bool closed = false)
    {
        var changed = sequence == 8;
        return JsonNode.Parse($$"""
            {
              "revisionId": "{{revision}}", "sequence": {{sequence}}, "asOf": "2026-12-15T16:29:55Z",
              "service": {
                "timeZone":"America/Bogota","localDate":"2026-12-15",
                "isOpen":{{(closed ? "false" : "true")}}, "activeSlot":{{(closed ? "null" : "\"morning\"")}},
                "nextChangeAt":"{{(closed ? "2026-12-16T05:00:00Z" : "2026-12-15T16:30:00Z")}}",
                "today":{{(closed
                    ? """{"isExceptional":true,"opens":null,"closes":null,"middayStarts":null,"afternoonStarts":null}"""
                    : """{"isExceptional":false,"opens":"08:00","closes":"19:00","middayStarts":"11:30","afternoonStarts":"15:00"}""")}},
                "weeklyHours":[
                  {"weekday":0,"opens":"09:00","closes":"18:00"},
                  {"weekday":1,"opens":null,"closes":null},
                  {"weekday":2,"opens":"08:00","closes":"19:00"},
                  {"weekday":3,"opens":"08:00","closes":"19:00"},
                  {"weekday":4,"opens":"08:00","closes":"19:00"},
                  {"weekday":5,"opens":"08:00","closes":"20:00"},
                  {"weekday":6,"opens":"08:00","closes":"20:00"}
                ]
              },
              "categories":[{"id":"lunch","name":"Almuerzos gourmet"},{"id":"drinks","name":"Bebidas"}],
              "products":[
                {"id":"{{MenuData.First}}","name":"{{(closed ? "B" : "A")}}","category":"drinks","description":"Desc",
                 "priceCop":0,"slots":["morning","midday"],"availability":"{{(changed ? "available" : "soldOut")}}",
                 "photo":{"id":"{{MenuData.PhotoId}}","alt":"Test","thumbnailUrl":"/api/photos/{{MenuData.PhotoId}}/thumbnail",
                    "fullUrl":"/api/photos/{{MenuData.PhotoId}}/full"}, "vegan":false},
                {"id":"{{MenuData.Second}}","name":"Lunch","category":"lunch","description":"Desc",
                 "priceCop":5,"slots":["midday"],"availability":"{{(changed ? "soldOut" : "available")}}","photo":null}
              ]
            }
            """)!;
    }

    [Fact]
    public async Task PublicContractAndSelections()
    {
        await using var host = new PublicMenuHost();
        await host.Start();
        await using var db = host.Database();
        var id = (await db.Set<SiteState>().SingleAsync()).PublishedRevisionId!.Value;
        var expected = Expected(id, 7);
        var full = await Get(host);
        Assert.True(JsonNode.DeepEquals(expected, full), full.ToJsonString());
        Assert.True(JsonNode.DeepEquals(expected, await Get(host, "?slot=midday")));
        expected["products"]!.AsArray().RemoveAt(1);
        expected["categories"]!.AsArray().RemoveAt(0);
        Assert.True(JsonNode.DeepEquals(expected, await Get(host, "?slot=morning")));
        expected["products"]!.AsArray().Clear();
        expected["categories"]!.AsArray().Clear();
        Assert.True(JsonNode.DeepEquals(expected, await Get(host, "?slot=afternoon")));
    }

    [Fact]
    public async Task ClosedDayAndInvalidFilters()
    {
        await using var host = new PublicMenuHost();
        host.Clock.Instant = host.Clock.Instant.AddDays(-1);
        await host.Start();
        var menu = await Get(host);
        Assert.Equal(2, menu["products"]!.AsArray().Count);
        Assert.Equal("soldOut", (string?)menu["products"]![0]!["availability"]);
        Assert.Null(menu["service"]!["activeSlot"]);
        Assert.Equal("2026-12-15T05:00:00Z", (string?)menu["service"]!["nextChangeAt"]);
        foreach (var query in new[] { "?slot", "?slot=", "?slot=midday&slot=midday", "?slot=1", "?slot=Morning", "?slot=night" })
            await Get(host, query, 400);
    }

    [Fact]
    public async Task MissingPublicationOrPointerToDraft()
    {
        await using var host = new PublicMenuHost();
        await host.Start(false);
        await Get(host, status: 503);
        await using var db = host.Database();
        db.Add(new Features.Authentication.ApplicationUser { Id = "synthetic-id" });
        await MenuData.Seed(db);
        var state = await db.Set<SiteState>().SingleAsync();
        state.PublishedRevisionId = state.DraftRevisionId;
        state.DraftRevisionId = null;
        await db.SaveChangesAsync();
        await Get(host, status: 503);
    }

    [Theory]
    [InlineData("stock")]
    [InlineData("week")]
    [InlineData("photo")]
    [InlineData("price")]
    public async Task InvalidPublicationEvenOutsideSelection(string fault)
    {
        await using var host = new PublicMenuHost();
        await host.Start();
        await using var db = host.Database();
        var id = (await db.Set<SiteState>().SingleAsync()).PublishedRevisionId;
        switch (fault)
        {
            case "stock":
                await db.Set<Stock>().Where(s => s.ProductId == MenuData.Second).ExecuteDeleteAsync();
                break;
            case "week":
                await db.Set<WeeklyDay>().Where(d => EF.Property<Guid>(d, "RevisionId") == id).ExecuteDeleteAsync();
                break;
            case "photo":
                await db.Set<Photo>().ExecuteUpdateAsync(s => s.SetProperty(p => p.Validated, false));
                break;
            case "price":
                await db.Set<ProductEntryRow>().Where(e => e.RevisionId == id)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.PriceCop, (int?)null));
                break;
        }
        await Get(host, "?slot=afternoon", 503);
    }

    private sealed class AdvancingClock : TimeProvider
    {
        public int Calls { get; private set; }
        public override DateTimeOffset GetUtcNow() => new MenuClock().Instant.AddSeconds(10 * Calls++);
    }

    [Fact]
    public async Task OneClockSampleForSnapshotAndService()
    {
        await using var host = new PublicMenuHost();
        await host.Start();
        await using var db = host.Database();
        var clock = new AdvancingClock();
        var menu = await db.ReadPublicMenuAsync(null, clock, CancellationToken.None);
        Assert.Equal(1, clock.Calls);
        Assert.Equal(new MenuClock().Instant.UtcDateTime, menu.AsOf);
        Assert.Equal("morning", menu.Service.ActiveSlot);
        Assert.Equal(menu.AsOf.AddSeconds(5), menu.Service.NextChangeAt);
    }

    [Fact]
    public async Task MissingFileIsNotCreatedAndRecovers()
    {
        await using var host = new PublicMenuHost();
        await host.Start();
        host.OverridePath = "relative.db";
        await Get(host, status: 503);
        host.OverridePath = null;
        host.Barrier.SimulateBusy = true;
        await Get(host, status: 503);
        host.Barrier.SimulateBusy = false;
        File.Move(host.PathName, host.PathName + ".saved");
        await Get(host, status: 503);
        Assert.False(File.Exists(host.PathName));
        File.Move(host.PathName + ".saved", host.PathName);
        await Get(host);
    }

    [Fact]
    public async Task ProtectionUnavailableAndInvalidCookieDoNotAffectMenu()
    {
        await using var host = new PublicMenuHost();
        await host.Start();
        using var session = await host.Client.GetAsync("/api/auth/session");
        Assert.Equal(503, (int)session.StatusCode);
        var menu = await Get(host);
        host.Client.DefaultRequestHeaders.Add("Cookie", "__Host-BWL.Auth=invalid");
        Assert.True(JsonNode.DeepEquals(menu, await Get(host)));
        Assert.DoesNotContain(host.Barrier.Queries, sql => sql.Contains("AspNet") || sql.Contains("AdministrativeSessions"));
    }

    [Theory]
    [InlineData(true, "Revisions")]
    [InlineData(false, "Revisions")]
    [InlineData(true, "Availabilities")]
    [InlineData(false, "Availabilities")]
    public async Task ConcurrentCommitKeepsWholeSnapshot(bool publish, string pauseBefore)
    {
        await using var host = new PublicMenuHost();
        await host.Start();
        host.Barrier.PauseBefore = pauseBefore;
        var pending = Get(host);
        await using var writer = host.Database();
        Guid before, after;
        try
        {
            await host.Barrier.Paused.Task.WaitAsync(TimeSpan.FromSeconds(15));
            Assert.Contains("SiteState", host.Barrier.Queries.First());
            await using var transaction = await writer.Database.BeginTransactionAsync();
            var state = await writer.Set<SiteState>().SingleAsync();
            before = state.PublishedRevisionId!.Value;
            after = before;
            if (publish)
            {
                state.DraftRevisionId = null;
                await writer.SaveChangesAsync();
                await writer.Set<Revision>().Where(r => r.PublishedAtUtc == null).ExecuteDeleteAsync();
                after = await MenuData.AddVersion(writer, "B");
                state.PublishedRevisionId = after;
            }
            foreach (var stock in await writer.Set<Stock>().ToListAsync())
            {
                if (stock.ProductId == MenuData.First) stock.Change(StockStatus.Available, 0);
                if (stock.ProductId == MenuData.Second) stock.Change(StockStatus.SoldOut, 0);
            }
            state.Sequence++;
            await writer.SaveChangesAsync();
            await transaction.CommitAsync();
            Assert.False(pending.IsCompleted);
        }
        finally
        {
            host.Barrier.Resume.TrySetResult();
        }
        Assert.True(JsonNode.DeepEquals(Expected(before, 7), await pending));
        Assert.True(JsonNode.DeepEquals(Expected(after, 8, publish), await Get(host)));
    }
}
