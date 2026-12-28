using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Authentication;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Operations;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private static Task<HttpResponseMessage> RestoreDraft(HttpClient client, Guid operationId, Guid sourceRevisionId) =>
        client.PostAsJsonAsync(DraftPath, new { operationId, sourceRevisionId });

    private static async Task<Guid> HistoricalSource(OperationScenario scenario)
    {
        var history = await ReadHistory(scenario.Client);
        return Assert.Single(history.GetProperty("items").EnumerateArray()).GetProperty("revisionId").GetGuid();
    }

    private static async Task<Guid> PrepareRestoration(OperationScenario scenario)
    {
        var source = await HistoricalSource(scenario);
        using var discard = await SendDraft(scenario, true, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NoContent, discard.StatusCode);
        return source;
    }

    private static async Task<JsonElement> ConfirmRestore(OperationScenario scenario, Guid source, Guid current)
    {
        using var response = await RestoreDraft(scenario.Client, scenario.Id, source);
        var result = await DraftBody(response, HttpStatusCode.Created);
        var draftId = result.GetProperty("draftId").GetGuid();
        Assert.NotEqual(Guid.Empty, draftId);
        Assert.NotEqual(source, draftId);
        Assert.NotEqual(current, draftId);
        Assert.True(JsonElement.DeepEquals(JsonSerializer.SerializeToElement(new
        {
            draftId,
            draftVersion = 0,
            baseRevisionId = current
        }), result));
        return result;
    }

    private static async Task CheckRestoreReceipt(OperationScenario scenario, Guid source, JsonElement result)
    {
        using var replay = await scenario.Client.PostAsJsonAsync(DraftPath, new
        {
            sourceRevisionId = source.ToString("D").ToUpperInvariant(),
            operationId = scenario.Id
        });
        Assert.Equal(result.GetRawText(), (await DraftBody(replay, HttpStatusCode.Created)).GetRawText());
        using var lookup = await scenario.Client.GetAsync(scenario.Path);
        var receipt = await DraftBody(lookup);
        Assert.Equal(scenario.Id, receipt.GetProperty("operationId").GetGuid());
        Assert.Equal(201, receipt.GetProperty("status").GetInt32());
        Assert.Equal(result.GetRawText(), receipt.GetProperty("result").GetRawText());
    }

    [Fact]
    public async Task DraftRestoreUsesHistoricalContentAndCurrentBaseUntilExplicitPublication()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true, firstStockVersion: 4);
        var client = scenario.Client;
        using var visitor = scenario.NewClient();
        var hours = EditBody(scenario, ReplaceSchedule, 3, Guid.NewGuid());
        hours["weeklyHours"]![2]!["opens"] = "08:30";
        using var scheduled = await SendEdit(client, ReplaceSchedule, hours);
        Assert.Equal(HttpStatusCode.OK, scheduled.StatusCode);
        var original = await ReadEditedDraft(scenario);
        var source = scenario.DraftId;
        using var first = await client.PostAsJsonAsync(Publications, ReviewedPublication(Guid.NewGuid(), await Preview(client)));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var batch = SingleBatch(scenario, 4) with { OperationId = Guid.NewGuid(), RevisionId = source };
        var confirmed = await ConfirmBatch(client, batch, 9);
        using var clone = await SendDraft(scenario, false, Guid.NewGuid());
        var current = (await DraftBody(clone, HttpStatusCode.Created)).GetProperty("draftId").GetGuid();
        await SetVisibility(client, MenuData.First, new(Guid.NewGuid(), current, 0, "retired"));
        var add = EditBody(scenario, AddProduct, 1, Guid.NewGuid());
        add["draftId"] = current;
        add["product"]!["priceCop"] = 900;
        using var added = await SendEdit(client, AddProduct, add);
        var later = (await DraftBody(added, HttpStatusCode.Created)).GetProperty("productId").GetGuid();
        var replace = EditBody(scenario, ReplaceProduct, 2, Guid.NewGuid());
        replace["draftId"] = current;
        replace["product"]!["priceCop"] = 700;
        using var edited = await SendEdit(client, ReplaceProduct, replace, MenuData.Second);
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        var schedule = EditBody(scenario, ReplaceSchedule, 3, Guid.NewGuid());
        schedule["draftId"] = current;
        schedule["exceptions"] = new JsonArray();
        using var changed = await SendEdit(client, ReplaceSchedule, schedule);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        using var second = await client.PostAsJsonAsync(Publications, ReviewedPublication(Guid.NewGuid(), await Preview(client)));
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var outOfStock = new AvailabilityBatchInput(Guid.NewGuid(), current, "soldOut", [new(MenuData.Second, 0)]);
        var sold = await ConfirmBatch(client, outOfStock, 11);
        var before = await PublicStock(visitor);
        var history = await ReadHistory(client);
        var available = await ReadAvailability(client);

        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        async Task<string> StoredStock() => JsonSerializer.Serialize(await db.Set<Stock>().AsNoTracking().OrderBy(s => s.ProductId).ToArrayAsync());
        var stock = await StoredStock();
        var restored = await ConfirmRestore(scenario, source, current);
        var id = restored.GetProperty("draftId").GetGuid();
        var draft = await ReadEditedDraft(scenario);
        var preview = await Preview(client);
        foreach (var field in new[] { "products", "schedule" })
        {
            Assert.Equal(original.GetProperty(field).GetRawText(), draft.GetProperty(field).GetRawText());
            Assert.Equal(draft.GetProperty(field).GetRawText(), preview.GetProperty(field).GetRawText());
        }
        Assert.Equal(current, preview.GetProperty("baseRevisionId").GetGuid());
        var diff = preview.GetProperty("changes").EnumerateArray().ToDictionary(e => e.GetProperty("path").GetString()!);
        Assert.Equal("retired", diff[$"products[{MenuData.First}].visibility"].GetProperty("oldValue").GetString());
        Assert.Equal("included", diff[$"products[{MenuData.First}].visibility"].GetProperty("newValue").GetString());
        Assert.Equal(700, diff[$"products[{MenuData.Second}].priceCop"].GetProperty("oldValue").GetInt32());
        Assert.Equal(5, diff[$"products[{MenuData.Second}].priceCop"].GetProperty("newValue").GetInt32());
        Assert.Equal(JsonValueKind.Null, diff[$"products[{later}]"].GetProperty("newValue").ValueKind);
        Assert.Equal("08:30", diff["schedule.weeklyHours[2].opens"].GetProperty("newValue").GetString());
        Assert.True(diff["schedule.exceptions[2026-12-25]"].GetProperty("newValue").GetProperty("closed").GetBoolean());
        var state = await db.Set<SiteState>().AsNoTracking().SingleAsync();
        Assert.Equal(id, state.DraftRevisionId);
        Assert.Equal(current, state.PublishedRevisionId);
        Assert.Equal(11, state.Sequence);
        var copy = await db.Set<Revision>().AsNoTracking().SingleAsync(r => r.Id == id);
        Assert.Equal(source, copy.RestoredFromId);
        Assert.Equal(current, copy.BaseRevisionId);
        Assert.Equal(Account, copy.AuthorId);
        Assert.Null(copy.PublishedAtUtc);
        Assert.Equal(0, copy.DraftVersion);
        Assert.Equal(history.GetRawText(), (await ReadHistory(client)).GetRawText());
        Assert.Equal(available.GetRawText(), (await ReadAvailability(client)).GetRawText());
        var during = await PublicStock(visitor);
        foreach (var field in new[] { "products", "revisionId", "sequence" })
            Assert.Equal(before.GetProperty(field).GetRawText(), during.GetProperty(field).GetRawText());
        Assert.Equal(stock, await StoredStock());
        Assert.False(await db.Set<ProductEntryRow>().AnyAsync(e => e.RevisionId == id && e.ProductId == later));
        Assert.True(await db.Set<Product>().AnyAsync(p => p.Id == later));
        Assert.True(await db.Set<Stock>().AnyAsync(s => s.ProductId == later && s.Status == StockStatus.SoldOut));

        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { Id = "publisher-id", UserName = "publisher", IsActive = true };
        Assert.True((await users.CreateAsync(user, TestPassword)).Succeeded);
        foreach (var permission in new[] { "edit", "publish" })
            Assert.True((await users.AddClaimAsync(user, new Claim(EditorialIdentity.PermissionClaim, permission))).Succeeded);
        using var publisher = scenario.NewClient();
        using var login = await Submit(publisher, await RequestToken(publisher), name: user.UserName);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        publisher.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(publisher));
        using var hidden = await publisher.GetAsync(scenario.Path);
        await CheckProblem(hidden, 404, "not_found");
        using var published = await publisher.PostAsJsonAsync(Publications, ReviewedPublication(Guid.NewGuid(), preview));
        var result = await DraftBody(published, HttpStatusCode.Created);
        Assert.Equal(id, result.GetProperty("revisionId").GetGuid());
        Assert.Equal(12, result.GetProperty("sequence").GetInt64());
        await CheckRestoreReceipt(scenario, source, restored);
        var menu = await PublicStock(visitor);
        var admin = await ReadAvailability(client);
        CheckPublicStock(admin, menu, id, 12);
        var items = admin.GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());
        Assert.Equal(MenuData.First, items[0].GetProperty("productId").GetGuid());
        Assert.Equal("available", items[0].GetProperty("availability").GetString());
        Assert.Equal(5, items[0].GetProperty("stockVersion").GetInt64());
        Assert.Equal(MenuData.Second, items[1].GetProperty("productId").GetGuid());
        Assert.Equal("soldOut", items[1].GetProperty("availability").GetString());
        Assert.Equal(1, items[1].GetProperty("stockVersion").GetInt64());
        Assert.Equal(stock, await StoredStock());
        var sealedCopy = await db.Set<Revision>().AsNoTracking().SingleAsync(r => r.Id == id);
        Assert.Equal(user.Id, sealedCopy.AuthorId);
        Assert.Equal(source, sealedCopy.RestoredFromId);
        Assert.Equal(current, sealedCopy.BaseRevisionId);
        Assert.Equal(4, await db.Set<Product>().CountAsync());
        Assert.True(await db.Set<ProductEntryRow>().AnyAsync(e => e.ProductId == later && e.RevisionId == current));
        Assert.Equal(2, await db.Set<ProductEntryRow>().CountAsync(e => e.ProductId == MenuData.First &&
            (e.RevisionId == source || e.RevisionId == id) && e.PhotoId == MenuData.PhotoId));
        await CheckBatchHistory(db, batch, confirmed);
        await CheckBatchHistory(db, outOfStock, sold);
        await VerifyGuards(db);
        Assert.Equal("ok", await db.Database.SqlQueryRaw<string>("SELECT integrity_check AS Value FROM pragma_integrity_check").SingleAsync());
    }
}
