using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    [Fact]
    public async Task PublicationReviewedMenuKeepsOneSnapshotAcrossCommit()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        using var visitor = scenario.NewClient();
        async Task<JsonElement> Menu()
        {
            using var response = await visitor.GetAsync("/api/menu");
            return await DraftBody(response);
        }

        var add = EditBody(scenario, AddProduct, 3, Guid.NewGuid());
        add["product"]!["priceCop"] = 100;
        using var created = await SendEdit(client, AddProduct, add);
        var newId = (await DraftBody(created, HttpStatusCode.Created)).GetProperty("productId").GetGuid();
        var hours = EditBody(scenario, ReplaceSchedule, 4, Guid.NewGuid());
        hours["weeklyHours"]![2]!["opens"] = "08:30";
        using var changed = await SendEdit(client, ReplaceSchedule, hours);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);

        var draft = await ReadEditedDraft(scenario);
        var preview = await Preview(client);
        foreach (var field in draft.EnumerateObject())
            Assert.Equal(field.Value.GetRawText(), preview.GetProperty(field.Name).GetRawText());
        var input = ReviewedPublication(scenario.Id, preview);
        Assert.Equal(new PublicationInput(scenario.Id, scenario.DraftId, 5, scenario.RevisionId), input);
        var changes = preview.GetProperty("changes").EnumerateArray().ToDictionary(c => c.GetProperty("path").GetString()!);
        var added = changes[$"products[{newId}]"].GetProperty("newValue");
        Assert.Equal("soldOut", added.GetProperty("initialAvailability").GetString());
        Assert.Equal("08:30", changes["schedule.weeklyHours[2].opens"].GetProperty("newValue").GetString());

        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        // Cambio operativo sintético posterior a la revisión editorial.
        var stock = await db.Set<Stock>().SingleAsync(s => s.ProductId == MenuData.First);
        stock.Change(StockStatus.Available, 0);
        (await db.Set<SiteState>().SingleAsync()).Sequence = 8;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.Equal(preview.GetRawText(), (await Preview(client)).GetRawText());

        var before = await Menu();
        Assert.Equal(scenario.RevisionId, before.GetProperty("revisionId").GetGuid());
        Assert.Equal(8, before.GetProperty("sequence").GetInt64());
        Assert.Equal(2, before.GetProperty("products").GetArrayLength());
        void AssertPrevious(JsonElement menu)
        {
            foreach (var field in new[] { "revisionId", "sequence", "categories", "products" })
                Assert.Equal(before.GetProperty(field).GetRawText(), menu.GetProperty(field).GetRawText());
            Assert.Equal(before.GetProperty("service").GetProperty("weeklyHours").GetRawText(),
                menu.GetProperty("service").GetProperty("weeklyHours").GetRawText());
        }

        var barrier = new MenuBarrier { PauseBefore = "FROM \"Revisions\"" };
        scenario.Probe.ReadBarrier = barrier;
        var pending = Menu();
        JsonElement receipt;
        try
        {
            await barrier.Paused.Task.WaitAsync(TimeSpan.FromSeconds(10));
            var inspected = false;
            scenario.Probe.BeforeCommit = async () =>
            {
                AssertPrevious(await Menu());
                Assert.False(await db.Set<Stock>().AnyAsync(s => s.ProductId == newId));
                Assert.False(await db.Set<Operation>().AnyAsync(o => o.OperationId == scenario.Id));
                Assert.Null((await db.Set<Revision>().AsNoTracking().SingleAsync(r => r.Id == input.DraftId)).PublishedAtUtc);
                inspected = true;
            };
            using var published = await client.PostAsJsonAsync(Publications, input);
            receipt = await DraftBody(published, HttpStatusCode.Created);
            Assert.True(inspected);
            Assert.False(pending.IsCompleted);
        }
        finally { barrier.Resume.TrySetResult(); }
        AssertPrevious(await pending);

        var after = await Menu();
        Assert.Equal(input.DraftId, receipt.GetProperty("revisionId").GetGuid());
        Assert.Equal(9, receipt.GetProperty("sequence").GetInt64());
        Assert.Equal(input.DraftId, after.GetProperty("revisionId").GetGuid());
        Assert.Equal(9, after.GetProperty("sequence").GetInt64());
        Assert.Equal(preview.GetProperty("schedule").GetProperty("weeklyHours").GetRawText(),
            after.GetProperty("service").GetProperty("weeklyHours").GetRawText());
        var products = after.GetProperty("products").EnumerateArray().ToDictionary(p => p.GetProperty("id").GetGuid());
        Assert.Equal(3, products.Count);
        foreach (var field in new[] { "id", "name", "description", "category", "slots", "priceCop" })
            Assert.Equal(added.GetProperty(field).GetRawText(), products[newId].GetProperty(field).GetRawText());
        Assert.Equal("soldOut", products[newId].GetProperty("availability").GetString());
        Assert.Equal("available", products[MenuData.First].GetProperty("availability").GetString());
        Assert.Equal(changes[$"products[{MenuData.First}].name"].GetProperty("newValue").GetString(),
            products[MenuData.First].GetProperty("name").GetString());
        await CheckPublicationReceipt(client, input, receipt.GetRawText());

        var revision = await db.Set<Revision>().SingleAsync(r => r.Id == input.DraftId);
        Assert.Equal(input.BaseRevisionId, revision.BaseRevisionId);
        Assert.Equal(input.DraftVersion, revision.DraftVersion);
        Assert.Equal(Account, revision.AuthorId);
        Assert.NotNull(revision.PublishedAtUtc);
        var stocks = await db.Set<Stock>().ToDictionaryAsync(s => s.ProductId);
        Assert.Equal(4, stocks.Count);
        Assert.Equal(1, stocks[MenuData.First].StockVersion);
        Assert.Equal(0, stocks[newId].StockVersion);
        Assert.Null((await db.Set<ProductEntryRow>().SingleAsync(e => e.ProductId == newId)).InitialAvailability);
        Assert.Equal(9, (await db.Set<SiteState>().SingleAsync()).Sequence);
        Assert.Equal(1, await db.Set<Operation>().CountAsync(o => o.Kind == "publication.create"));
        await VerifyGuards(db);
        Assert.Equal("ok", await db.Database.SqlQueryRaw<string>("SELECT integrity_check AS Value FROM pragma_integrity_check").SingleAsync());
    }
}
