using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.Identity;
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
    private static async Task CheckVisibilityReceipt(HttpClient client, Guid product, VisibilityInput input, string original)
    {
        using var replay = await client.PatchAsJsonAsync(VisibilityPath(product), input);
        Assert.Equal(original, (await DraftBody(replay)).GetRawText());
        using var lookup = await client.GetAsync(OperationsPath + input.OperationId);
        var receipt = await DraftBody(lookup);
        Assert.Equal(input.OperationId, receipt.GetProperty("operationId").GetGuid());
        Assert.Equal(200, receipt.GetProperty("status").GetInt32());
        Assert.Equal(original, receipt.GetProperty("result").GetRawText());
    }

    [Fact]
    public async Task VisibilityHistorySurvivesEditsAndDiscardUntilRetentionExpires()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        var input = Retirement(scenario);
        var original = await SetVisibility(client, MenuData.First, input);
        await SetVisibility(client, MenuData.First, new(Guid.NewGuid(), input.DraftId, 4, "included"));
        await CheckVisibilityReceipt(client, MenuData.First, input, original);
        using var discard = await client.PostAsJsonAsync(DiscardPath, new
        {
            operationId = Guid.NewGuid(),
            input.DraftId,
            draftVersion = 5
        });
        Assert.Equal(HttpStatusCode.NoContent, discard.StatusCode);

        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { Id = "other-id", UserName = "another", IsActive = true };
        Assert.True((await users.CreateAsync(user, TestPassword)).Succeeded);
        Assert.True((await users.AddClaimAsync(user, new Claim(EditorialIdentity.PermissionClaim, "edit"))).Succeeded);
        using var other = scenario.NewClient();
        using var login = await Submit(other, await RequestToken(other), name: "another");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var hidden = await other.GetAsync(scenario.Path);
        await CheckProblem(hidden, 404, "not_found");

        scenario.Advance(TimeSpan.FromDays(7) - TimeSpan.FromTicks(1));
        await CheckVisibilityReceipt(client, MenuData.First, input, original);
        scenario.Advance(TimeSpan.FromTicks(1));
        using var expired = await client.GetAsync(scenario.Path);
        await CheckProblem(expired, 404, "not_found");
        Assert.Equal(3, await scenario.Sweep());
        using var reuse = await client.PatchAsJsonAsync(VisibilityPath(MenuData.First), input);
        await CheckProblem(reuse, 409, "operation_conflict");
        Assert.Equal(3, await db.Set<Operation>().CountAsync(o => o.ClearedAtUtc != null));
        var state = await db.Set<SiteState>().SingleAsync();
        Assert.Null(state.DraftRevisionId);
        Assert.Equal(7, state.Sequence);
        Assert.False(await db.Set<Revision>().AnyAsync(r => r.Id == input.DraftId));
    }

    [Fact]
    public async Task VisibilityPublicationRetiresAndReincludesSoldOutProductWithoutResettingStock()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        using var visitor = scenario.NewClient();
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        // Antecedente operativo sintético con versión distinta de cero.
        var initial = await db.Set<Stock>().SingleAsync(s => s.ProductId == MenuData.First);
        initial.Change(StockStatus.Available, 0);
        initial.Change(StockStatus.SoldOut, 1);
        (await db.Set<SiteState>().SingleAsync()).Sequence = 9;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        async Task CheckMenu(Guid revisionId, long sequence, string? name)
        {
            using var response = await visitor.GetAsync("/api/menu");
            var menu = await DraftBody(response);
            Assert.Equal(revisionId, menu.GetProperty("revisionId").GetGuid());
            Assert.Equal(sequence, menu.GetProperty("sequence").GetInt64());
            var products = menu.GetProperty("products").EnumerateArray().ToDictionary(p => p.GetProperty("id").GetGuid());
            Assert.True(products.ContainsKey(MenuData.Second));
            Assert.Equal(name == null ? 1 : 2, products.Count);
            if (name == null) Assert.False(products.ContainsKey(MenuData.First));
            else
            {
                var item = products[MenuData.First];
                Assert.Equal(name, item.GetProperty("name").GetString());
                Assert.Equal("soldOut", item.GetProperty("availability").GetString());
                Assert.Equal(MenuData.PhotoId, item.GetProperty("photo").GetProperty("id").GetGuid());
            }
            var stock = await db.Set<Stock>().AsNoTracking().SingleAsync(s => s.ProductId == MenuData.First);
            Assert.Equal(2, stock.StockVersion);
            Assert.Equal(StockStatus.SoldOut, stock.Status);
        }

        var retire = Retirement(scenario);
        var original = await SetVisibility(client, MenuData.First, retire);
        var add = EditBody(scenario, AddProduct, 4, Guid.NewGuid());
        using var added = await SendEdit(client, AddProduct, add);
        var newId = (await DraftBody(added, HttpStatusCode.Created)).GetProperty("productId").GetGuid();
        var withdraw = new VisibilityInput(Guid.NewGuid(), scenario.DraftId, 5, "retired");
        var withdrawn = await SetVisibility(client, newId, withdraw);
        var preview = await Preview(client);
        Assert.Equal((await ReadEditedDraft(scenario)).GetProperty("products").GetRawText(),
            preview.GetProperty("products").GetRawText());
        var pending = preview.GetProperty("products").EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == newId);
        Assert.Equal("retired", pending.GetProperty("visibility").GetString());
        Assert.Equal("soldOut", pending.GetProperty("initialAvailability").GetString());
        var changes = preview.GetProperty("changes");
        Assert.DoesNotContain(newId.ToString(), changes.GetRawText());
        Assert.Contains(changes.EnumerateArray(), c => c.GetProperty("path").GetString() == $"products[{MenuData.First}].visibility"
            && c.GetProperty("newValue").GetString() == "retired");
        await CheckMenu(scenario.RevisionId, 9, "A");
        using var published = await client.PostAsJsonAsync(Publications, ReviewedPublication(Guid.NewGuid(), preview));
        var result = await DraftBody(published, HttpStatusCode.Created);
        Assert.Equal(scenario.DraftId, result.GetProperty("revisionId").GetGuid());
        Assert.Equal(10, result.GetProperty("sequence").GetInt64());
        await CheckMenu(scenario.DraftId, 10, null);
        Assert.True(await db.Set<Product>().AnyAsync(p => p.Id == newId));
        Assert.False(await db.Set<ProductEntryRow>().AnyAsync(e => e.ProductId == newId));
        Assert.False(await db.Set<ProductSlot>().AnyAsync(s => s.ProductId == newId));
        Assert.False(await db.Set<Stock>().AnyAsync(s => s.ProductId == newId));
        await CheckVisibilityReceipt(client, newId, withdraw, withdrawn);

        using var clone = await SendDraft(scenario, false, Guid.NewGuid());
        var draftId = (await DraftBody(clone, HttpStatusCode.Created)).GetProperty("draftId").GetGuid();
        var include = new VisibilityInput(Guid.NewGuid(), draftId, 0, "included");
        var included = await SetVisibility(client, MenuData.First, include);
        var next = await Preview(client);
        var change = Assert.Single(next.GetProperty("changes").EnumerateArray());
        Assert.Equal($"products[{MenuData.First}].visibility", change.GetProperty("path").GetString());
        Assert.Equal("retired", change.GetProperty("oldValue").GetString());
        Assert.Equal("included", change.GetProperty("newValue").GetString());
        await CheckMenu(scenario.DraftId, 10, null);
        using var republished = await client.PostAsJsonAsync(Publications, ReviewedPublication(Guid.NewGuid(), next));
        var final = await DraftBody(republished, HttpStatusCode.Created);
        Assert.Equal(draftId, final.GetProperty("revisionId").GetGuid());
        Assert.Equal(11, final.GetProperty("sequence").GetInt64());
        await CheckVisibilityReceipt(client, MenuData.First, retire, original);
        await CheckVisibilityReceipt(client, MenuData.First, include, included);
        await CheckMenu(draftId, 11, "Private");
        var history = await db.Set<ProductEntryRow>().Where(e => e.ProductId == MenuData.First).ToArrayAsync();
        Assert.Equal(4, history.Length);
        Assert.All(history, e =>
        {
            Assert.Equal(MenuData.PhotoId, e.PhotoId);
            Assert.Equal(e.RevisionId == scenario.DraftId ? Visibility.Retired : Visibility.Included, e.Visibility);
        });
        Assert.Equal(4, await db.Set<Revision>().CountAsync(r => r.PublishedAtUtc != null));
        Assert.Equal(3, await db.Set<Operation>().CountAsync(o => o.Kind == "product.visibility"));
        Assert.Equal(3, await db.Set<Stock>().CountAsync());
        await VerifyGuards(db);
        Assert.Equal("ok", await db.Database.SqlQueryRaw<string>("SELECT integrity_check AS Value FROM pragma_integrity_check").SingleAsync());
    }
}
