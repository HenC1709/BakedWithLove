using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Operations;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private const string OperationsPath = "/api/admin/operations/";

    [Fact]
    public void DraftRecoveryRejectsIncompleteStoredSuccess()
    {
        var row = new Operation
        {
            AuthorId = Account,
            OperationId = Guid.NewGuid(),
            StatusCode = 201,
            ExpiresAtUtc = 604800
        };
        Assert.Throws<InvalidDataException>(() => OperationSuccess.FromStored(row));
    }

    [Fact]
    public async Task DraftRecoveryFiveWritersKeepOriginalReceiptsAfterDiscardAndRecreation()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        using var initial = await SendDraft(scenario, true);
        Assert.Equal(HttpStatusCode.NoContent, initial.StatusCode);
        var confirmed = new List<(Guid Id, Func<Task<HttpResponseMessage>> Send, int Status, string Body)>();
        async Task<string> Record(Guid id, Func<Task<HttpResponseMessage>> send, HttpStatusCode status)
        {
            using var response = await send();
            Assert.Equal(status, response.StatusCode);
            var text = await response.Content.ReadAsStringAsync();
            confirmed.Add((id, send, (int)status, text));
            return text;
        }

        var create = Guid.NewGuid();
        var created = await Record(create, () => SendDraft(scenario, false, create), HttpStatusCode.Created);
        var draftId = JsonSerializer.Deserialize<JsonElement>(created).GetProperty("draftId").GetGuid();
        var version = 0L;
        foreach (var kind in Edits)
        {
            var key = Guid.NewGuid();
            var input = EditBody(scenario, kind, version, key);
            input["draftId"] = draftId;
            var text = await Record(key, () => SendEdit(client, kind, input), EditStatus(kind));
            var result = JsonSerializer.Deserialize<JsonElement>(text);
            Assert.Equal(draftId, result.GetProperty("draftId").GetGuid());
            Assert.Equal(++version, result.GetProperty("draftVersion").GetInt64());
        }
        var discard = new { operationId = Guid.NewGuid(), draftId, draftVersion = version };
        await Record(discard.operationId, () => client.PostAsJsonAsync(DiscardPath, discard), HttpStatusCode.NoContent);
        using var next = await SendDraft(scenario, false, Guid.NewGuid());
        var active = (await DraftBody(next, HttpStatusCode.Created)).GetProperty("draftId").GetGuid();
        Assert.NotEqual(draftId, active);

        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await db.Database.OpenConnectionAsync();
        await using var observer = db.Database.GetDbConnection().CreateCommand();
        observer.CommandText = "PRAGMA data_version";
        var before = await observer.ExecuteScalarAsync();
        Assert.NotNull(before);
        scenario.Advance(TimeSpan.FromDays(2));
        foreach (var receipt in confirmed)
        {
            using var read = await client.GetAsync(OperationsPath + receipt.Id);
            var body = await DraftBody(read);
            Assert.Equal(3, body.EnumerateObject().Count());
            Assert.Equal(receipt.Id, body.GetProperty("operationId").GetGuid());
            Assert.Equal(receipt.Status, body.GetProperty("status").GetInt32());
            Assert.Equal(receipt.Status == 204 ? "null" : receipt.Body, body.GetProperty("result").GetRawText());
            using var replay = await receipt.Send();
            Assert.Equal(receipt.Status, (int)replay.StatusCode);
            Assert.Equal(receipt.Body, await replay.Content.ReadAsStringAsync());
        }
        Assert.Equal(before, await observer.ExecuteScalarAsync());
        Assert.Equal(7, await db.Set<Operation>().CountAsync());
        var state = await db.Set<SiteState>().SingleAsync();
        Assert.Equal(active, state.DraftRevisionId);
        Assert.Equal(scenario.RevisionId, state.PublishedRevisionId);
        Assert.Equal(7, state.Sequence);
        var draft = await db.Set<Revision>().SingleAsync(r => r.PublishedAtUtc == null);
        Assert.Equal(active, draft.Id);
        Assert.Equal(0, draft.DraftVersion);
        Assert.Equal(3, await db.Set<Stock>().CountAsync());
        var first = await db.Set<Stock>().SingleAsync(s => s.ProductId == MenuData.First);
        Assert.Equal(StockStatus.SoldOut, first.Status);
        Assert.Equal(0, first.StockVersion);
    }

    [Fact]
    public async Task DraftRecoveryCannotObserveUncommittedReceiptOrFailedWrite()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true);
        scenario.Probe.BeforeCommit = async () =>
        {
            scenario.Probe.Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            scenario.FirstSaved.TrySetResult();
            await scenario.Release.Task.WaitAsync(TimeSpan.FromSeconds(15));
            throw new IOException("Fallo antes de confirmar.");
        };
        var pending = SendDraft(scenario, false);
        await scenario.FirstSaved.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var lookup = scenario.Client.GetAsync(scenario.Path);
        try
        {
            await scenario.WaitForSecondWriter();
            Assert.False(lookup.IsCompleted);
        }
        finally { scenario.Release.TrySetResult(); }
        using var failed = await pending;
        await CheckProblem(failed, 503, "authentication_unavailable");
        using var missing = await lookup;
        await CheckProblem(missing, 404, "not_found");
        await CheckDraftEffects(scenario, false, false);
        using var retry = await SendDraft(scenario, false);
        var original = await DraftBody(retry, HttpStatusCode.Created);
        using var recovered = await scenario.Client.GetAsync(scenario.Path);
        Assert.Equal(original.GetRawText(), (await DraftBody(recovered)).GetProperty("result").GetRawText());
    }

    [Fact]
    public async Task DraftRecoveryDoesNotExtendRetentionOrRemovePermanentMarker()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        using var saved = await SendDraft(scenario, true);
        Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);
        scenario.Advance(TimeSpan.FromDays(7) - TimeSpan.FromTicks(1));
        using var last = await scenario.Client.GetAsync(scenario.Path);
        var receipt = await DraftBody(last);
        Assert.Equal(204, receipt.GetProperty("status").GetInt32());
        Assert.Equal(JsonValueKind.Null, receipt.GetProperty("result").ValueKind);
        scenario.Advance(TimeSpan.FromTicks(1));
        using var expired = await scenario.Client.GetAsync(scenario.Path);
        await CheckProblem(expired, 404, "not_found");
        Assert.Equal(1, await scenario.Sweep());
        using var cleared = await scenario.Client.GetAsync(scenario.Path);
        await CheckProblem(cleared, 404, "not_found");
        using var reuse = await SendDraft(scenario, true);
        await CheckProblem(reuse, 409, "operation_conflict");
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var marker = await db.Set<Operation>().SingleAsync();
        Assert.Equal(scenario.Id, marker.OperationId);
        Assert.Equal(marker.ExpiresAtUtc, marker.ClearedAtUtc);
        Assert.Null(marker.ResultJson);
        Assert.Null(marker.Kind);
    }

    [Theory]
    [InlineData("bad-id")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task DraftRecoveryRejectsInvalidOperationIds(string id)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true);
        using var response = await scenario.Client.GetAsync(OperationsPath + id);
        await CheckProblem(response, 400, "invalid_request");
    }

    [Theory]
    [MemberData(nameof(DraftRevocations))]
    public async Task DraftRecoverySerializesReadWithRevocation(bool readFirst, string method)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true);
        using var created = await SendDraft(scenario, false);
        var original = await DraftBody(created, HttpStatusCode.Created);
        async Task Pause()
        {
            if (readFirst) scenario.Probe.Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            scenario.FirstSaved.TrySetResult();
            await scenario.Release.Task.WaitAsync(TimeSpan.FromSeconds(15));
        }
        if (readFirst) scenario.Probe.AfterBegin = Pause;
        else scenario.Probe.BeforeBegin = Pause;
        var lookup = scenario.Client.GetAsync(scenario.Path);
        await scenario.FirstSaved.Task.WaitAsync(TimeSpan.FromSeconds(10));
        scenario.Probe.BeforeBegin = null;
        var revoke = Task.Run(() => RevokeOperationAccess(scenario, method, "edit"));
        try
        {
            if (readFirst)
            {
                await scenario.WaitForSecondWriter();
                Assert.False(revoke.IsCompleted);
            }
            else await revoke;
        }
        finally { scenario.Release.TrySetResult(); }
        using var result = await lookup;
        await revoke;
        if (readFirst)
        {
            var read = await DraftBody(result);
            Assert.Equal(original.GetRawText(), read.GetProperty("result").GetRawText());
        }
        else
        {
            await CheckProblem(result, 401, "unauthenticated");
            Assert.DoesNotContain("draftId", await result.Content.ReadAsStringAsync());
        }
        using var denied = await scenario.Client.GetAsync(scenario.Path);
        await CheckProblem(denied, 401, "unauthenticated");
        if (method == "permission")
        {
            using var fresh = scenario.NewClient();
            await LoginAsEditor(fresh);
            using var forbidden = await fresh.GetAsync(scenario.Path);
            await CheckProblem(forbidden, 403, "forbidden");
        }
        await CheckDraftEffects(scenario, false, true);
    }
}
