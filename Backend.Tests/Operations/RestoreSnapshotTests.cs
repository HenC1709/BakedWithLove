using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    [Fact]
    public async Task RestoreRaceReadersCrossRestorationAndPublicationWithoutMixingRevisions()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        using var reader = await RestoreDevice(scenario);
        using var visitor = scenario.NewClient();
        var later = await PublishRetirementAndLaterProduct(scenario);
        var current = scenario.DraftId;
        var history = await ReadHistory(reader);
        var source = history.GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("revisionId").GetGuid() == scenario.RevisionId).GetProperty("revisionId").GetGuid();
        var menu = await PublicStock(visitor);
        var availability = await ReadAvailability(reader);
        CheckPublicStock(availability, menu, current, 8);
        var prior = menu.GetProperty("products").GetRawText();
        Assert.Contains(later.ToString(), prior);
        Assert.DoesNotContain(MenuData.First.ToString(), prior);

        scenario.Probe.BeforeCommit = async () =>
        {
            scenario.FirstSaved.TrySetResult();
            await scenario.Release.Task.WaitAsync(TimeSpan.FromSeconds(20));
        };
        var restoring = ConfirmRestore(scenario, source, current);
        try
        {
            await scenario.FirstSaved.Task.WaitAsync(TimeSpan.FromSeconds(10));
            using var absent = await reader.GetAsync(DraftPath);
            await CheckProblem(absent, 404, "not_found");
            Assert.Equal(history.GetRawText(), (await ReadHistory(reader)).GetRawText());
            Assert.Equal(prior, (await PublicStock(visitor)).GetProperty("products").GetRawText());
            Assert.False(restoring.IsCompleted);
        }
        finally { scenario.Release.TrySetResult(); }
        var restored = await restoring;
        var id = restored.GetProperty("draftId").GetGuid();
        var preview = await Preview(client);
        Assert.Equal(id, preview.GetProperty("draftId").GetGuid());
        Assert.Equal(current, preview.GetProperty("baseRevisionId").GetGuid());
        var changes = preview.GetProperty("changes").EnumerateArray().ToDictionary(c => c.GetProperty("path").GetString()!);
        Assert.Equal("included", changes[$"products[{MenuData.First}].visibility"].GetProperty("newValue").GetString());
        Assert.Equal(JsonValueKind.Null, changes[$"products[{later}]"].GetProperty("newValue").ValueKind);
        Assert.Equal(history.GetRawText(), (await ReadHistory(reader)).GetRawText());
        Assert.Equal(prior, (await PublicStock(visitor)).GetProperty("products").GetRawText());

        var historyBarrier = new MenuBarrier { PauseBefore = "FROM \"Revisions\"" };
        var publicBarrier = new MenuBarrier { PauseBefore = "FROM \"ProductSlots\"" };
        var previewBarrier = new MenuBarrier { PauseBefore = "FROM \"ProductSlots\"" };
        scenario.Probe.ReadBarrier = historyBarrier;
        var historyRead = ReadHistory(reader);
        Task<JsonElement> publicRead;
        Task<JsonElement> previewRead;
        try
        {
            await historyBarrier.Paused.Task.WaitAsync(TimeSpan.FromSeconds(10));
            scenario.Probe.ReadBarrier = publicBarrier;
            publicRead = PublicStock(visitor);
            await publicBarrier.Paused.Task.WaitAsync(TimeSpan.FromSeconds(10));
            scenario.Probe.ReadBarrier = previewBarrier;
            previewRead = Preview(reader);
            await previewBarrier.Paused.Task.WaitAsync(TimeSpan.FromSeconds(10));
            using var published = await client.PostAsJsonAsync(Publications, ReviewedPublication(Guid.NewGuid(), preview));
            var result = await DraftBody(published, HttpStatusCode.Created);
            Assert.Equal(id, result.GetProperty("revisionId").GetGuid());
            Assert.Equal(9, result.GetProperty("sequence").GetInt64());
            Assert.False(historyRead.IsCompleted);
            Assert.False(publicRead.IsCompleted);
            Assert.False(previewRead.IsCompleted);
        }
        finally
        {
            historyBarrier.Resume.TrySetResult();
            publicBarrier.Resume.TrySetResult();
            previewBarrier.Resume.TrySetResult();
        }

        Assert.Equal(history.GetRawText(), (await historyRead).GetRawText());
        Assert.Equal(preview.GetRawText(), (await previewRead).GetRawText());
        var old = await publicRead;
        Assert.Equal(prior, old.GetProperty("products").GetRawText());
        CheckPublicStock(availability, old, current, 8);
        using var noDraft = await reader.GetAsync(PreviewPath);
        await CheckProblem(noDraft, 404, "not_found");
        var after = (await ReadHistory(reader)).GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(3, after.Length);
        foreach (var initial in history.GetProperty("items").EnumerateArray())
            Assert.Contains(after, item => JsonElement.DeepEquals(initial, item));
        Assert.Equal(Account, Assert.Single(after, i => i.GetProperty("revisionId").GetGuid() == current)
            .GetProperty("authorId").GetString());
        Assert.DoesNotContain(after, i => i.GetProperty("revisionId").GetGuid() == id);
        var live = await PublicStock(visitor);
        CheckPublicStock(await ReadAvailability(reader), live, id, 9);
        var products = live.GetProperty("products").EnumerateArray().ToDictionary(i => i.GetProperty("id").GetGuid());
        Assert.False(products.ContainsKey(later));
        Assert.Equal("A", products[MenuData.First].GetProperty("name").GetString());
        Assert.Equal("soldOut", products[MenuData.First].GetProperty("availability").GetString());
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var copy = await db.Set<Revision>().SingleAsync(r => r.Id == id);
        Assert.Equal(Account, copy.AuthorId);
        Assert.Equal(source, copy.RestoredFromId);
        Assert.Equal(current, copy.BaseRevisionId);
        Assert.Equal(0, copy.DraftVersion);
        Assert.NotNull(copy.PublishedAtUtc);
        var entries = await db.Set<ProductEntryRow>().Where(e => e.ProductId == MenuData.First).ToArrayAsync();
        Assert.Equal(4, entries.Length);
        Assert.All(entries, e => Assert.Equal(MenuData.PhotoId, e.PhotoId));
        Assert.Equal("A", entries.Single(e => e.RevisionId == source).Name);
        Assert.Equal("A", entries.Single(e => e.RevisionId == id).Name);
        await VerifyGuards(db);
    }
}
