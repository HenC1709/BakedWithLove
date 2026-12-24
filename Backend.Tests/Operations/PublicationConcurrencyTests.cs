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
    [Theory]
    [MemberData(nameof(DraftRevocations))]
    public async Task PublicationPreviewRevocationUsesAuthorizedSnapshot(bool readFirst, string method)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var expected = await Preview(scenario.Client);
        var barrier = new MenuBarrier { PauseBefore = readFirst ? "FROM \"ProductSlots\"" : "AdministrativeSessions" };
        scenario.Probe.ReadBarrier = barrier;
        var pending = scenario.Client.GetAsync(PreviewPath);
        try
        {
            await barrier.Paused.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await RevokeOperationAccess(scenario, method, "edit");
            Assert.False(pending.IsCompleted);
        }
        finally { barrier.Resume.TrySetResult(); }

        using var response = await pending;
        if (readFirst)
            Assert.Equal(expected.GetRawText(), (await DraftBody(response)).GetRawText());
        else
        {
            await CheckProblem(response, 401, "unauthenticated");
            Assert.DoesNotContain("Private", await response.Content.ReadAsStringAsync());
            Assert.DoesNotContain("changes", await response.Content.ReadAsStringAsync());
        }
        using var next = await scenario.Client.GetAsync(PreviewPath);
        await CheckProblem(next, 401, "unauthenticated");
        await scenario.AssertRows(0, 7);
    }

    private static PublicationInput ReviewedPublication(Guid operationId, JsonElement review) =>
        new(operationId, review.GetProperty("draftId").GetGuid(), review.GetProperty("draftVersion").GetInt64(),
            review.GetProperty("baseRevisionId").GetGuid());

    [Theory]
    [InlineData("editFirst")]
    [InlineData("publishFirst")]
    [InlineData("differentKey")]
    [InlineData("sameKey")]
    public async Task PublicationWritersSerializeReviewedIntent(string order)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        using var other = scenario.NewClient();
        await LoginAsEditor(other);
        other.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(other));
        var input = ReviewedPublication(scenario.Id, await Preview(scenario.Client));
        var otherKey = Guid.NewGuid();
        var edit = EditBody(scenario, ReplaceSchedule, input.DraftVersion, otherKey);
        var editFirst = order == "editFirst";
        scenario.Probe.BeforeCommit = async () =>
        {
            scenario.Probe.Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            scenario.FirstSaved.TrySetResult();
            await scenario.Release.Task.WaitAsync(TimeSpan.FromSeconds(20));
        };
        var winner = editFirst ? SendEdit(other, ReplaceSchedule, edit)
            : scenario.Client.PostAsJsonAsync(Publications, input);
        await scenario.FirstSaved.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var contender = order switch
        {
            "editFirst" => scenario.Client.PostAsJsonAsync(Publications, input),
            "publishFirst" => SendEdit(other, ReplaceSchedule, edit),
            "differentKey" => other.PostAsJsonAsync(Publications, input with { OperationId = otherKey }),
            _ => other.PostAsJsonAsync(Publications, input)
        };
        try
        {
            await scenario.WaitForSecondWriter();
            Assert.False(contender.IsCompleted);
            await scenario.AssertRows(0, 7);
        }
        finally { scenario.Release.TrySetResult(); }

        using var first = await winner;
        using var second = await contender;
        var result = await DraftBody(first, editFirst ? HttpStatusCode.OK : HttpStatusCode.Created);
        if (order == "sameKey")
            Assert.Equal(result.GetRawText(), (await DraftBody(second, HttpStatusCode.Created)).GetRawText());
        else
            await CheckProblem(second, 409, "draft_conflict");

        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var receipt = await db.Set<Operation>().SingleAsync();
        Assert.Equal(editFirst ? otherKey : input.OperationId, receipt.OperationId);
        Assert.Equal(result.GetRawText(), receipt.ResultJson);
        var state = await db.Set<SiteState>().SingleAsync();
        var row = await db.Set<Revision>().SingleAsync(r => r.Id == input.DraftId);
        Assert.Equal(input.BaseRevisionId, row.BaseRevisionId);
        if (editFirst)
        {
            Assert.Equal(7, state.Sequence);
            Assert.Equal(input.DraftId, state.DraftRevisionId);
            Assert.Equal(input.BaseRevisionId, state.PublishedRevisionId);
            Assert.Null(row.PublishedAtUtc);
            Assert.Equal(input.DraftVersion + 1, row.DraftVersion);
            using var missing = await scenario.Client.GetAsync(scenario.Path);
            await CheckProblem(missing, 404, "not_found");
            var updated = await Preview(scenario.Client);
            Assert.Equal(row.DraftVersion, updated.GetProperty("draftVersion").GetInt64());
            Assert.Equal("12:00", updated.GetProperty("schedule").GetProperty("middayStarts").GetString());
        }
        else
        {
            Assert.Equal(8, state.Sequence);
            Assert.Null(state.DraftRevisionId);
            Assert.Equal(input.DraftId, state.PublishedRevisionId);
            Assert.NotNull(row.PublishedAtUtc);
            Assert.Equal(input.DraftVersion, row.DraftVersion);
            Assert.Equal(690, row.MiddayStarts);
            Assert.Equal(row.Id, result.GetProperty("revisionId").GetGuid());
            Assert.Equal(state.Sequence, result.GetProperty("sequence").GetInt64());
            await CheckPublicationReceipt(other, input, result.GetRawText());
        }
    }
}
