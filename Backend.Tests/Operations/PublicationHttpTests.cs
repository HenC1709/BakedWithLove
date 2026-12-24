using System.Net;
using System.Net.Http.Json;
using System.Text;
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
    private const string Publications = "/api/admin/publications";
    private sealed record PublicationInput(Guid OperationId, Guid DraftId, long DraftVersion, Guid? BaseRevisionId);

    private static async Task CheckPublicationReceipt(HttpClient client, PublicationInput input, string original)
    {
        using var replay = await client.PostAsJsonAsync(Publications, new
        {
            input.BaseRevisionId,
            input.DraftVersion,
            draftId = input.DraftId.ToString("D").ToUpperInvariant(),
            input.OperationId
        });
        Assert.Equal(original, (await DraftBody(replay, HttpStatusCode.Created)).GetRawText());
        using var recovered = await client.GetAsync(OperationsPath + input.OperationId);
        var receipt = await DraftBody(recovered);
        Assert.Equal(3, receipt.EnumerateObject().Count());
        Assert.Equal(input.OperationId, receipt.GetProperty("operationId").GetGuid());
        Assert.Equal(201, receipt.GetProperty("status").GetInt32());
        Assert.Equal(original, receipt.GetProperty("result").GetRawText());
    }

    private static async Task CheckPublishedMenu(HttpClient client, Guid revision, int sequence, string name)
    {
        using var response = await client.GetAsync("/api/menu?slot=morning");
        var menu = await DraftBody(response);
        Assert.Equal(revision, menu.GetProperty("revisionId").GetGuid());
        Assert.Equal(sequence, menu.GetProperty("sequence").GetInt64());
        var product = Assert.Single(menu.GetProperty("products").EnumerateArray());
        Assert.Equal(MenuData.First, product.GetProperty("id").GetGuid());
        Assert.Equal(name, product.GetProperty("name").GetString());
        Assert.Equal("soldOut", product.GetProperty("availability").GetString());
    }

    [Fact]
    public async Task PublicationHttpKeepsBothReceiptsAcrossPublications()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true, publisher: true);
        var client = scenario.Client;
        var draft = await SeedPublication(scenario);
        var first = new PublicationInput(scenario.Id, draft.Id, 1, null);
        using var published = await client.PostAsJsonAsync(Publications, first);
        var original = (await DraftBody(published, HttpStatusCode.Created)).GetRawText();
        Assert.Equal(JsonSerializer.Serialize(new { revisionId = draft.Id, sequence = 1 }), original);
        await CheckPublicationReceipt(client, first, original);
        using var visitor = scenario.NewClient();
        await CheckPublishedMenu(visitor, draft.Id, 1, "Prueba");

        using var created = await SendDraft(scenario, false, Guid.NewGuid());
        var next = (await DraftBody(created, HttpStatusCode.Created)).GetProperty("draftId").GetGuid();
        var second = new PublicationInput(Guid.NewGuid(), next, 0, draft.Id);
        using var unchanged = await client.PostAsJsonAsync(Publications, second);
        await CheckProblem(unchanged, 422, "invalid_publication");
        using var missing = await client.GetAsync(OperationsPath + second.OperationId);
        await CheckProblem(missing, 404, "not_found");
        var edit = EditBody(scenario, ReplaceProduct, 0, Guid.NewGuid());
        edit["draftId"] = next;
        edit["product"]!["priceCop"] = 100;
        using var saved = await SendEdit(client, ReplaceProduct, edit);
        second = second with { DraftVersion = (await DraftBody(saved)).GetProperty("draftVersion").GetInt64() };
        using var later = await client.PostAsJsonAsync(Publications, second);
        var result = (await DraftBody(later, HttpStatusCode.Created)).GetRawText();
        Assert.Equal(JsonSerializer.Serialize(new { revisionId = next, sequence = 2 }), result);
        await CheckPublicationReceipt(client, second, result);
        await CheckPublicationReceipt(client, first, original);
        using var mismatch = await client.PostAsJsonAsync(Publications, second with { OperationId = first.OperationId });
        await CheckProblem(mismatch, 409, "operation_conflict");
        await CheckPublishedMenu(visitor, next, 2, "Editado");

        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await VerifyGuards(db);
        Assert.Equal(2, await db.Set<Operation>().CountAsync(o => o.Kind == "publication.create" && o.AuthorId == Account));
        Assert.Equal(2, await db.Set<Revision>().CountAsync(r => r.PublishedAtUtc != null && r.AuthorId == Account));
        var stock = await db.Set<Stock>().SingleAsync();
        Assert.Equal(StockStatus.SoldOut, stock.Status);
        Assert.Equal(0, stock.StockVersion);
        Assert.Null((await db.Set<SiteState>().SingleAsync()).DraftRevisionId);
        scenario.Advance(TimeSpan.FromDays(7));
        using var expired = await client.GetAsync(scenario.Path);
        await CheckProblem(expired, 404, "not_found");
        using var reused = await client.PostAsJsonAsync(Publications, first);
        await CheckProblem(reused, 409, "operation_conflict");
    }

    [Fact]
    public async Task PublicationHttpRequiresStrictReviewedInput()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true, publisher: true);
        var draft = await SeedPublication(scenario);
        var input = new PublicationInput(scenario.Id, draft.Id, 1, null);
        var json = JsonSerializer.Serialize(input, JsonSerializerOptions.Web);
        foreach (var body in new[] { "{", "null", "{}", json.Replace(",\"baseRevisionId\":null", ""),
            json[..^1] + ",\"extra\":1}", json[..^1] + ",\"draftVersion\":1}" })
        {
            using var invalid = await scenario.Client.PostAsync(Publications, new StringContent(body, Encoding.UTF8, "application/json"));
            await CheckProblem(invalid, 400, "invalid_request");
        }
        using var text = await scenario.Client.PostAsync(Publications, new StringContent(json));
        await CheckProblem(text, 400, "invalid_request");
        foreach (var body in new[] { input with { OperationId = Guid.Empty }, input with { DraftId = Guid.Empty },
            input with { DraftVersion = -1 }, input with { BaseRevisionId = Guid.Empty } })
        {
            using var invalid = await scenario.Client.PostAsJsonAsync(Publications, body);
            await CheckProblem(invalid, 400, "invalid_request");
        }
        foreach (var body in new[] { input with { DraftId = Guid.NewGuid() }, input with { DraftVersion = 0 },
            input with { BaseRevisionId = Guid.NewGuid() } })
        {
            using var conflict = await scenario.Client.PostAsJsonAsync(Publications, body);
            await CheckProblem(conflict, 409, body.BaseRevisionId == null ? "draft_conflict" : "revision_conflict");
        }
        await CheckPublicationState(scenario, draft.Id, false);
    }

    [Theory]
    [InlineData(true, "invalid_publication")]
    [InlineData(false, "invalid_product")]
    public async Task PublicationHttpRejectsUnpublishableMenu(bool empty, string code)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true, publisher: true);
        var draft = await SeedPublication(scenario, empty, null);
        var input = new PublicationInput(scenario.Id, draft.Id, draft.DraftVersion, null);
        using var response = await scenario.Client.PostAsJsonAsync(Publications, input);
        await CheckProblem(response, 422, code);
        await CheckPublicationState(scenario, draft.Id, false);
    }
}
