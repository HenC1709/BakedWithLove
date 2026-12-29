using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Authentication;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private const string AvailabilityPath = "/api/admin/availability";

    private static async Task<JsonElement> ReadAvailability(HttpClient client)
    {
        using var response = await client.GetAsync(AvailabilityPath);
        return await DraftBody(response);
    }

    [Fact]
    public async Task AvailabilityReadOnlyPermissionReturnsExactPublishedSnapshotWithoutWrites()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true, firstStockVersion: 4);
        var add = EditBody(scenario, AddProduct, 3, Guid.NewGuid());
        using var added = await SendEdit(scenario.Client, AddProduct, add);
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        await SetVisibility(scenario.Client, MenuData.First, new(scenario.Id, scenario.DraftId, 4, "retired"));
        await RevokeOperationAccess(scenario, "permission", "edit");
        await RevokeOperationAccess(scenario, "permission", "publish");
        using var reader = scenario.NewClient();
        await LoginAsEditor(reader);
        using var denied = await reader.GetAsync(DraftPath);
        await CheckProblem(denied, 403, "forbidden");

        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await db.Database.OpenConnectionAsync();
        await using var observer = db.Database.GetDbConnection().CreateCommand();
        observer.CommandText = "PRAGMA data_version";
        var before = await observer.ExecuteScalarAsync();
        Assert.NotNull(before);
        var result = await ReadAvailability(reader);
        var expected = JsonSerializer.SerializeToElement(new
        {
            revisionId = scenario.RevisionId,
            sequence = 7,
            items = new[]
            {
                new { productId = MenuData.First, name = "A", availability = "soldOut", stockVersion = 4 },
                new { productId = MenuData.Second, name = "Lunch", availability = "available", stockVersion = 0 }
            }
        });
        Assert.True(JsonElement.DeepEquals(expected, result));
        Assert.Equal(result.GetRawText(), (await ReadAvailability(reader)).GetRawText());
        Assert.Equal(before, await observer.ExecuteScalarAsync());
        var state = await db.Set<SiteState>().SingleAsync();
        Assert.Equal(7, state.Sequence);
        Assert.Equal(scenario.RevisionId, state.PublishedRevisionId);
        Assert.Equal(scenario.DraftId, state.DraftRevisionId);
        Assert.Equal(5, (await db.Set<Revision>().SingleAsync(r => r.Id == scenario.DraftId)).DraftVersion);
        Assert.Equal(3, await db.Set<Revision>().CountAsync());
        Assert.Equal(3, await db.Set<Stock>().CountAsync());
        Assert.Equal(4, (await db.Set<Stock>().SingleAsync(s => s.ProductId == MenuData.First)).StockVersion);
        Assert.Equal(2, await db.Set<Operation>().CountAsync());
        Assert.False(await db.Set<StockBatch>().AnyAsync());
        Assert.False(await db.Set<StockChange>().AnyAsync());
        await VerifyGuards(db);
    }

    [Fact]
    public async Task AvailabilityReadRejectsAnonymousRevokedAndMissingPermission()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        using var anonymous = scenario.NewClient();
        using var challenge = await anonymous.GetAsync(AvailabilityPath);
        await CheckProblem(challenge, 401, "unauthenticated");
        await RevokeOperationAccess(scenario, "permission");
        using var revoked = await scenario.Client.GetAsync(AvailabilityPath);
        await CheckProblem(revoked, 401, "unauthenticated");
        using var restricted = scenario.NewClient();
        await LoginAsEditor(restricted);
        using var forbidden = await restricted.GetAsync(AvailabilityPath);
        await CheckProblem(forbidden, 403, "forbidden");
        await scenario.AssertRows(0, 7);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AvailabilityReadRevalidatesSessionAndFinalExpiration(bool expired)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var barrier = new MenuBarrier { PauseBefore = expired ? "Availabilities" : "AdministrativeSessions" };
        scenario.Probe.ReadBarrier = barrier;
        var pending = scenario.Client.GetAsync(AvailabilityPath);
        try
        {
            await barrier.Paused.Task.WaitAsync(TimeSpan.FromSeconds(10));
            if (expired) ticketClock.Now = ticketClock.Now.AddHours(8);
            else await RevokeOperationAccess(scenario, "session");
        }
        finally { barrier.Resume.TrySetResult(); }
        using var result = await pending;
        await CheckProblem(result, 401, "unauthenticated");
        Assert.DoesNotContain("stockVersion", await result.Content.ReadAsStringAsync());
        await scenario.AssertRows(0, 7);
    }

    [Fact]
    public async Task AvailabilityReadWithoutPublicationReturnsUnavailable()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true);
        var security = scenario.App.Services.GetRequiredService<EditorialSecurityChanges>();
        Assert.True((await security.SetPermissionAsync(Account, "availability", true, default)).Succeeded);
        using var reader = scenario.NewClient();
        await LoginAsEditor(reader);
        using var response = await reader.GetAsync(AvailabilityPath);
        await CheckProblem(response, 503, "publication_unavailable");
        await scenario.AssertRows(0, 0);
    }

    [Fact]
    public async Task AvailabilityReadRejectsIncompleteStockWithoutRepairOrPartialList()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        // Preparar una publicación sintética inconsistente en el archivo temporal.
        Assert.Equal(1, await db.Set<Stock>().Where(s => s.ProductId == MenuData.Second).ExecuteDeleteAsync());
        using var response = await scenario.Client.GetAsync(AvailabilityPath);
        await CheckProblem(response, 503, "publication_unavailable");
        Assert.DoesNotContain("items", await response.Content.ReadAsStringAsync());
        Assert.False(await db.Set<Stock>().AnyAsync(s => s.ProductId == MenuData.Second));
        await scenario.AssertRows(0, 7);
    }

    [Fact]
    public async Task AvailabilityReadKeepsSnapshotAcrossRetirementAndReinclusion()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true, firstStockVersion: 3);
        using var reader = scenario.NewClient();
        await LoginAsEditor(reader);
        var writer = scenario.Client;
        await SetVisibility(writer, MenuData.First, Retirement(scenario));
        var before = await ReadAvailability(reader);
        Assert.Equal(scenario.RevisionId, before.GetProperty("revisionId").GetGuid());
        Assert.Equal(7, before.GetProperty("sequence").GetInt64());
        var first = before.GetProperty("items")[0];
        Assert.Equal(MenuData.First, first.GetProperty("productId").GetGuid());
        Assert.Equal(3, first.GetProperty("stockVersion").GetInt64());
        var publication = ReviewedPublication(Guid.NewGuid(), await Preview(writer));
        var barrier = new MenuBarrier { PauseBefore = "FROM \"Revisions\"" };
        scenario.Probe.ReadBarrier = barrier;
        var pending = ReadAvailability(reader);
        try
        {
            await barrier.Paused.Task.WaitAsync(TimeSpan.FromSeconds(10));
            using var published = await writer.PostAsJsonAsync(Publications, publication);
            Assert.Equal(HttpStatusCode.Created, published.StatusCode);
            Assert.False(pending.IsCompleted);
        }
        finally { barrier.Resume.TrySetResult(); }
        Assert.Equal(before.GetRawText(), (await pending).GetRawText());
        var retired = await ReadAvailability(reader);
        Assert.Equal(scenario.DraftId, retired.GetProperty("revisionId").GetGuid());
        Assert.Equal(8, retired.GetProperty("sequence").GetInt64());
        Assert.Equal(MenuData.Second, Assert.Single(retired.GetProperty("items").EnumerateArray()).GetProperty("productId").GetGuid());

        using var clone = await SendDraft(scenario, false, Guid.NewGuid());
        var draftId = (await DraftBody(clone, HttpStatusCode.Created)).GetProperty("draftId").GetGuid();
        await SetVisibility(writer, MenuData.First, new(Guid.NewGuid(), draftId, 0, "included"));
        Assert.Equal(retired.GetRawText(), (await ReadAvailability(reader)).GetRawText());
        var next = ReviewedPublication(Guid.NewGuid(), await Preview(writer));
        using var restored = await writer.PostAsJsonAsync(Publications, next);
        Assert.Equal(HttpStatusCode.Created, restored.StatusCode);
        var included = await ReadAvailability(reader);
        Assert.Equal(draftId, included.GetProperty("revisionId").GetGuid());
        Assert.Equal(9, included.GetProperty("sequence").GetInt64());
        var item = included.GetProperty("items").EnumerateArray().Single(p => p.GetProperty("productId").GetGuid() == MenuData.First);
        Assert.Equal("Private", item.GetProperty("name").GetString());
        Assert.Equal("soldOut", item.GetProperty("availability").GetString());
        Assert.Equal(3, item.GetProperty("stockVersion").GetInt64());
    }
}
