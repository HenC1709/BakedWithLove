using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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
    private static VisibilityInput Retirement(OperationScenario scenario) =>
        new(scenario.Id, scenario.DraftId, 3, "retired");

    private static async Task CheckRetirement(OperationScenario scenario, bool confirmed)
    {
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var state = await db.Set<SiteState>().SingleAsync();
        Assert.Equal(7, state.Sequence);
        Assert.Equal(scenario.RevisionId, state.PublishedRevisionId);
        Assert.Equal(scenario.DraftId, state.DraftRevisionId);
        Assert.Equal(confirmed ? 4 : 3, (await db.Set<Revision>().SingleAsync(r => r.Id == scenario.DraftId)).DraftVersion);
        var entries = await db.Set<ProductEntryRow>().Where(e => e.ProductId == MenuData.First).ToArrayAsync();
        Assert.Equal(3, entries.Length);
        foreach (var entry in entries)
        {
            Assert.Equal(MenuData.PhotoId, entry.PhotoId);
            Assert.Equal(confirmed && entry.RevisionId == scenario.DraftId ? Visibility.Retired : Visibility.Included,
                entry.Visibility);
        }
        var stock = await db.Set<Stock>().SingleAsync(s => s.ProductId == MenuData.First);
        Assert.Equal(StockStatus.SoldOut, stock.Status);
        Assert.Equal(0, stock.StockVersion);
        var operations = await db.Set<Operation>().ToListAsync();
        if (!confirmed) Assert.Empty(operations);
        else
        {
            var saved = Assert.Single(operations);
            Assert.Equal(scenario.Id, saved.OperationId);
            Assert.Equal("product.visibility", saved.Kind);
            Assert.Equal(Account, saved.AuthorId);
            Assert.Equal(200, saved.StatusCode);
            Assert.Equal(4, JsonSerializer.Deserialize<JsonElement>(saved.ResultJson!).GetProperty("draftVersion").GetInt64());
        }
    }

    [Theory]
    [InlineData("edit", true)]
    [InlineData("edit", false)]
    [InlineData("discard", true)]
    [InlineData("discard", false)]
    [InlineData("publish", true)]
    [InlineData("publish", false)]
    [InlineData("different", true)]
    [InlineData("same", true)]
    public async Task VisibilityConcurrencySerializesTwoWriters(string competitor, bool retireFirst)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        using var other = scenario.NewClient();
        await LoginAsEditor(other);
        other.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(other));
        var input = Retirement(scenario);
        var key = Guid.NewGuid();
        var path = VisibilityPath(MenuData.First);
        Task<HttpResponseMessage> Retire() => scenario.Client.PatchAsJsonAsync(path, input);
        Task<HttpResponseMessage> Compete() => competitor switch
        {
            "edit" => SendEdit(other, ReplaceProduct, EditBody(scenario, ReplaceProduct, 3, key)),
            "discard" => other.PostAsJsonAsync(DiscardPath, new { operationId = key, input.DraftId, input.DraftVersion }),
            "publish" => other.PostAsJsonAsync(Publications, new PublicationInput(key, input.DraftId, 3, scenario.RevisionId)),
            "different" => other.PatchAsJsonAsync(VisibilityPath(MenuData.Second), input with { OperationId = key }),
            "same" => other.PatchAsJsonAsync(path, input),
            _ => throw new ArgumentOutOfRangeException(nameof(competitor))
        };

        scenario.Probe.BeforeCommit = async () =>
        {
            scenario.Probe.Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            scenario.FirstSaved.TrySetResult();
            await scenario.Release.Task.WaitAsync(TimeSpan.FromSeconds(20));
        };
        var winner = retireFirst ? Retire() : Compete();
        await scenario.FirstSaved.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var contender = retireFirst ? Compete() : Retire();
        try
        {
            await scenario.WaitForSecondWriter();
            Assert.False(contender.IsCompleted);
            await CheckRetirement(scenario, false);
        }
        finally { scenario.Release.TrySetResult(); }

        using var first = await winner;
        using var second = await contender;
        if (competitor == "same")
        {
            Assert.Equal(HttpStatusCode.OK, second.StatusCode);
            Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        }
        else await CheckProblem(second, 409, "draft_conflict");

        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var receipt = await db.Set<Operation>().SingleAsync();
        Assert.Equal(retireFirst ? scenario.Id : key, receipt.OperationId);
        Assert.Equal((int)first.StatusCode, receipt.StatusCode);
        var state = await db.Set<SiteState>().SingleAsync();
        Assert.Equal(!retireFirst && competitor == "publish" ? 8 : 7, state.Sequence);
        var entry = await db.Set<ProductEntryRow>().SingleOrDefaultAsync(e =>
            e.ProductId == MenuData.First && e.RevisionId == scenario.DraftId);
        if (retireFirst)
        {
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
            await CheckRetirement(scenario, true);
            Assert.Equal("Private", entry!.Name);
            Assert.Equal(Visibility.Included, (await db.Set<ProductEntryRow>().SingleAsync(e =>
                e.ProductId == MenuData.Second && e.RevisionId == scenario.DraftId)).Visibility);
        }
        else if (competitor == "discard")
        {
            Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
            Assert.Null(state.DraftRevisionId);
            Assert.Null(entry);
            Assert.False(await db.Set<Revision>().AnyAsync(r => r.Id == scenario.DraftId));
        }
        else
        {
            var published = competitor == "publish";
            Assert.Equal(published ? HttpStatusCode.Created : HttpStatusCode.OK, first.StatusCode);
            Assert.Equal(published ? null : (Guid?)scenario.DraftId, state.DraftRevisionId);
            Assert.Equal(Visibility.Included, entry!.Visibility);
            Assert.Equal(published ? "Private" : "Editado", entry.Name);
            var revision = await db.Set<Revision>().SingleAsync(r => r.Id == scenario.DraftId);
            Assert.Equal(published ? 3 : 4, revision.DraftVersion);
            Assert.Equal(published, revision.PublishedAtUtc.HasValue);
        }
        Assert.Equal(!retireFirst && competitor == "publish" ? scenario.DraftId : scenario.RevisionId, state.PublishedRevisionId);
        var old = await db.Set<ProductEntryRow>().Where(e => e.ProductId == MenuData.First &&
            e.RevisionId != scenario.DraftId).ToListAsync();
        Assert.Equal(2, old.Count);
        Assert.All(old, item => Assert.Equal(MenuData.PhotoId, item.PhotoId));
        Assert.Equal(3, await db.Set<Product>().CountAsync());
        var stocks = await db.Set<Stock>().ToListAsync();
        Assert.Equal(3, stocks.Count);
        Assert.All(stocks, item => Assert.Equal(0, item.StockVersion));
        Assert.Equal(StockStatus.SoldOut, stocks.Single(item => item.ProductId == MenuData.First).Status);
    }
}
