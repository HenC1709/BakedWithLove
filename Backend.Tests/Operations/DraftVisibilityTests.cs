using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Publishing;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private sealed record VisibilityInput(Guid OperationId, Guid DraftId, long DraftVersion, string Visibility);

    private static string VisibilityPath(Guid id) => $"{DraftPath}/products/{id}/visibility";

    private static async Task<string> SetVisibility(HttpClient client, Guid id, VisibilityInput input)
    {
        using var response = await client.PatchAsJsonAsync(VisibilityPath(id), input);
        var result = await DraftBody(response);
        Assert.Equal(2, result.EnumerateObject().Count());
        Assert.Equal(input.DraftId, result.GetProperty("draftId").GetGuid());
        Assert.Equal(input.DraftVersion + 1, result.GetProperty("draftVersion").GetInt64());
        return result.GetRawText();
    }

    [Fact]
    public async Task DraftVisibilityOnlyChangesTheRequestedEntryAndDraftVersion()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        var before = await ReadEditedDraft(scenario);
        var expected = JsonNode.Parse(before.GetRawText())!;
        var products = expected["products"]!.AsArray();
        var first = products.Single(p => p!["id"]!.GetValue<Guid>() == MenuData.First)!;
        var archived = products.Single(p => p!["visibility"]!.GetValue<string>() == "retired")!["id"]!.GetValue<Guid>();
        var retire = new VisibilityInput(scenario.Id, scenario.DraftId, 3, "retired");
        await SetVisibility(client, MenuData.First, retire);
        first["visibility"] = "retired";
        expected["draftVersion"] = 4;
        Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse((await ReadEditedDraft(scenario)).GetRawText())));
        var preview = await Preview(client);
        var change = preview.GetProperty("changes").EnumerateArray().Single(c =>
            c.GetProperty("path").GetString() == $"products[{MenuData.First}].visibility");
        Assert.Equal("included", change.GetProperty("oldValue").GetString());
        Assert.Equal("retired", change.GetProperty("newValue").GetString());

        await SetVisibility(client, archived, new(Guid.NewGuid(), scenario.DraftId, 4, "included"));
        var updated = await Preview(client);
        var restored = updated.GetProperty("changes").EnumerateArray().Single(c =>
            c.GetProperty("path").GetString() == $"products[{archived}].visibility");
        Assert.Equal("retired", restored.GetProperty("oldValue").GetString());
        Assert.Equal("included", restored.GetProperty("newValue").GetString());
        using var visitor = scenario.NewClient();
        using var menu = await visitor.GetAsync("/api/menu");
        var live = await DraftBody(menu);
        Assert.Equal(scenario.RevisionId, live.GetProperty("revisionId").GetGuid());
        var visible = live.GetProperty("products").EnumerateArray().ToDictionary(p => p.GetProperty("id").GetGuid());
        Assert.Equal("soldOut", visible[MenuData.First].GetProperty("availability").GetString());
        Assert.False(visible.ContainsKey(archived));

        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var state = await db.Set<SiteState>().SingleAsync();
        Assert.Equal(7, state.Sequence);
        Assert.Equal(scenario.RevisionId, state.PublishedRevisionId);
        Assert.Equal(scenario.DraftId, state.DraftRevisionId);
        var entries = await db.Set<ProductEntryRow>().Where(e => e.ProductId == MenuData.First).ToListAsync();
        Assert.Equal(3, entries.Count);
        Assert.All(entries, e =>
        {
            Assert.Equal(MenuData.PhotoId, e.PhotoId);
            Assert.Equal(e.RevisionId == scenario.DraftId ? Visibility.Retired : Visibility.Included, e.Visibility);
        });
        Assert.Equal(3, await db.Set<Product>().CountAsync());
        Assert.Equal(3, await db.Set<Revision>().CountAsync());
        var stock = await db.Set<Stock>().ToDictionaryAsync(s => s.ProductId);
        Assert.Equal(3, stock.Count);
        Assert.Equal(StockStatus.SoldOut, stock[MenuData.First].Status);
        Assert.Equal(StockStatus.Available, stock[archived].Status);
        Assert.All(stock.Values, s => Assert.Equal(0, s.StockVersion));
        await VerifyGuards(db);
    }

    [Fact]
    public async Task DraftVisibilityDistinguishesRetryRedundancyAndConflicts()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var input = new VisibilityInput(scenario.Id, scenario.DraftId, 3, "retired");
        var path = VisibilityPath(MenuData.First);
        var receipt = await SetVisibility(scenario.Client, MenuData.First, input);
        using var redundant = await scenario.Client.PatchAsJsonAsync(path, input with { OperationId = Guid.NewGuid(), DraftVersion = 4 });
        await CheckProblem(redundant, 422, "invalid_product");
        var include = new VisibilityInput(Guid.NewGuid(), scenario.DraftId, 4, "included");
        await SetVisibility(scenario.Client, MenuData.First, include);
        using var redundantAgain = await scenario.Client.PatchAsJsonAsync(path, include with { OperationId = Guid.NewGuid(), DraftVersion = 5 });
        await CheckProblem(redundantAgain, 422, "invalid_product");
        var equivalentPath = $"{DraftPath}/products/{MenuData.First.ToString().ToUpperInvariant()}/visibility";
        using var replay = await scenario.Client.PatchAsJsonAsync(equivalentPath, new
        {
            input.Visibility,
            draftId = scenario.DraftId.ToString().ToUpperInvariant(),
            input.OperationId,
            input.DraftVersion
        });
        Assert.Equal(receipt, (await DraftBody(replay)).GetRawText());
        using var incompatible = await scenario.Client.PatchAsJsonAsync(path, input with { Visibility = "included" });
        await CheckProblem(incompatible, 409, "operation_conflict");
        using var another = await scenario.Client.PatchAsJsonAsync(VisibilityPath(MenuData.Second), input);
        await CheckProblem(another, 409, "operation_conflict");
        var draft = await ReadEditedDraft(scenario);
        Assert.Equal(5, draft.GetProperty("draftVersion").GetInt64());
        var first = draft.GetProperty("products").EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == MenuData.First);
        Assert.Equal("included", first.GetProperty("visibility").GetString());
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var rows = await db.Set<Operation>().ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal("product.visibility", r.Kind));
        Assert.Equal(receipt, rows.Single(r => r.OperationId == input.OperationId).ResultJson);
        Assert.Equal(7, (await db.Set<SiteState>().SingleAsync()).Sequence);
    }

    [Fact]
    public async Task DraftVisibilityRejectsMalformedTargetsAndStaleDrafts()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var input = new VisibilityInput(scenario.Id, scenario.DraftId, 3, "retired");
        var path = VisibilityPath(MenuData.First);
        var client = scenario.Client;
        var before = await ReadEditedDraft(scenario);
        var json = JsonSerializer.Serialize(input, JsonSerializerOptions.Web);
        foreach (var body in new[] { "{", "{}", json.Replace(",\"visibility\":\"retired\"", ""),
            json.Replace("\"retired\"", "1"), json.Replace("retired", "Retired"),
            json[..^1] + ",\"visibility\":\"included\"}", json[..^1] + ",\"initialAvailability\":\"soldOut\"}" })
        {
            using var failed = await client.PatchAsync(path, new StringContent(body, Encoding.UTF8, "application/json"));
            await CheckProblem(failed, 400, "invalid_request");
        }
        foreach (var bad in new[] { input with { OperationId = Guid.Empty }, input with { DraftId = Guid.Empty },
            input with { DraftVersion = -1 } })
        {
            using var invalid = await client.PatchAsJsonAsync(path, bad);
            await CheckProblem(invalid, 400, "invalid_request");
        }
        using var empty = await client.PatchAsJsonAsync(VisibilityPath(Guid.Empty), input);
        await CheckProblem(empty, 400, "invalid_request");
        using var missing = await client.PatchAsJsonAsync(VisibilityPath(Guid.NewGuid()), input);
        await CheckProblem(missing, 404, "not_found");
        foreach (var stale in new[] { input with { DraftId = Guid.NewGuid() }, input with { DraftVersion = 2 } })
        {
            using var conflict = await client.PatchAsJsonAsync(path, stale);
            await CheckProblem(conflict, 409, "draft_conflict");
        }
        var stock = JsonSerializer.SerializeToNode(input, JsonSerializerOptions.Web)!;
        stock["availability"] = "available";
        using var forbidden = await client.PatchAsJsonAsync(path, stock);
        await CheckProblem(forbidden, 422, "invalid_product");
        Assert.Equal(before.GetRawText(), (await ReadEditedDraft(scenario)).GetRawText());
        await scenario.AssertRows(0, 7);
    }

    [Fact]
    public async Task DraftVisibilityRequiresEditAndSessionToken()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var input = new VisibilityInput(scenario.Id, scenario.DraftId, 3, "retired");
        var path = VisibilityPath(MenuData.First);
        using var anonymous = scenario.NewClient();
        anonymous.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(anonymous));
        using var challenge = await anonymous.PatchAsJsonAsync(path, input);
        await CheckProblem(challenge, 401, "unauthenticated");
        using var browser = scenario.NewClient();
        await LoginAsEditor(browser);
        using var missing = await browser.PatchAsJsonAsync(path, input);
        await CheckProblem(missing, 400, "invalid_csrf");
        await RevokeOperationAccess(scenario, "permission", "edit");
        using var restricted = scenario.NewClient();
        await LoginAsEditor(restricted);
        restricted.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(restricted));
        using var denied = await restricted.PatchAsJsonAsync(path, input);
        await CheckProblem(denied, 403, "forbidden");
        await scenario.AssertRows(0, 7);
    }
}
