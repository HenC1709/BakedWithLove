using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    [Fact]
    public async Task DraftVisibilityRetiredNewItemRemainsEditableWithoutEffectiveChanges()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        using var discard = await SendDraft(scenario, true);
        Assert.Equal(HttpStatusCode.NoContent, discard.StatusCode);
        using var clone = await SendDraft(scenario, false, Guid.NewGuid());
        var draft = (await DraftBody(clone, HttpStatusCode.Created)).GetProperty("draftId").GetGuid();
        var add = EditBody(scenario, AddProduct, 0, Guid.NewGuid());
        add["draftId"] = draft;
        using var created = await SendEdit(scenario.Client, AddProduct, add);
        var id = (await DraftBody(created, HttpStatusCode.Created)).GetProperty("productId").GetGuid();
        await SetVisibility(scenario.Client, id, new(Guid.NewGuid(), draft, 1, "retired"));
        var preview = await Preview(scenario.Client);
        Assert.Empty(preview.GetProperty("changes").EnumerateArray());
        var retired = preview.GetProperty("products").EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == id);
        Assert.Equal("retired", retired.GetProperty("visibility").GetString());
        Assert.Equal("soldOut", retired.GetProperty("initialAvailability").GetString());
        Assert.Equal(JsonValueKind.Null, retired.GetProperty("priceCop").ValueKind);

        var edit = EditBody(scenario, ReplaceProduct, 2, Guid.NewGuid());
        edit["draftId"] = draft;
        edit["product"]!["name"] = "Nueva ficha";
        edit["product"]!["priceCop"] = 20;
        edit["initialAvailability"] = "soldOut";
        using var saved = await SendEdit(scenario.Client, ReplaceProduct, edit, id);
        Assert.Equal(3, (await DraftBody(saved)).GetProperty("draftVersion").GetInt64());

        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await db.Database.OpenConnectionAsync();
        await using var observer = db.Database.GetDbConnection().CreateCommand();
        observer.CommandText = "PRAGMA data_version";
        var before = await observer.ExecuteScalarAsync();
        Assert.NotNull(before);
        var updated = await Preview(scenario.Client);
        Assert.Equal(updated.GetRawText(), (await Preview(scenario.Client)).GetRawText());
        Assert.Empty(updated.GetProperty("changes").EnumerateArray());
        var admin = await ReadEditedDraft(scenario);
        Assert.Equal(admin.GetProperty("products").GetRawText(), updated.GetProperty("products").GetRawText());
        Assert.Equal(before, await observer.ExecuteScalarAsync());
        var item = admin.GetProperty("products").EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == id);
        Assert.Equal("Nueva ficha", item.GetProperty("name").GetString());
        Assert.Equal("retired", item.GetProperty("visibility").GetString());
        Assert.Equal("soldOut", item.GetProperty("initialAvailability").GetString());
        using var unchanged = await scenario.Client.PostAsJsonAsync(Publications, ReviewedPublication(Guid.NewGuid(), updated));
        await CheckProblem(unchanged, 422, "invalid_publication");

        await SetVisibility(scenario.Client, id, new(Guid.NewGuid(), draft, 3, "included"));
        var included = await Preview(scenario.Client);
        var change = Assert.Single(included.GetProperty("changes").EnumerateArray());
        Assert.Equal($"products[{id}]", change.GetProperty("path").GetString());
        Assert.Equal("soldOut", change.GetProperty("newValue").GetProperty("initialAvailability").GetString());
        Assert.False(await db.Set<Stock>().AnyAsync(s => s.ProductId == id));
        Assert.Equal(7, (await db.Set<SiteState>().SingleAsync()).Sequence);
    }

    [Fact]
    public async Task DraftVisibilityLastProductCanBeRetiredButEmptyMenuCannotPublish()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true, publisher: true);
        var draft = await SeedPublication(scenario);
        await SetVisibility(scenario.Client, MenuData.First, new(scenario.Id, draft.Id, 1, "retired"));
        var preview = await Preview(scenario.Client);
        Assert.Equal("retired", Assert.Single(preview.GetProperty("products").EnumerateArray())
            .GetProperty("visibility").GetString());
        Assert.DoesNotContain(preview.GetProperty("changes").EnumerateArray(),
            c => c.GetProperty("path").GetString()!.StartsWith("products", StringComparison.Ordinal));
        var publish = new PublicationInput(Guid.NewGuid(), draft.Id, 2, null);
        using var rejected = await scenario.Client.PostAsJsonAsync(Publications, publish);
        await CheckProblem(rejected, 422, "invalid_publication");
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var state = await db.Set<SiteState>().SingleAsync();
        Assert.Equal(draft.Id, state.DraftRevisionId);
        Assert.Null(state.PublishedRevisionId);
        Assert.Equal(0, state.Sequence);
        Assert.Equal(2, (await db.Set<Revision>().SingleAsync()).DraftVersion);
        Assert.False(await db.Set<Stock>().AnyAsync());
        Assert.Equal(scenario.Id, (await db.Set<Operation>().SingleAsync()).OperationId);
    }
}
