using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    [Fact]
    public async Task OperationJournalRecoversAfterLostResponseWithoutRepeatingEffect()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this);
        await Assert.ThrowsAnyAsync<HttpRequestException>(() => scenario.Post("disconnect", """{"a":"private-input","b":1}"""));
        using var recovered = await scenario.Client.GetAsync(scenario.Path);
        Assert.Equal(HttpStatusCode.OK, recovered.StatusCode);
        Assert.True(recovered.Headers.CacheControl?.NoStore);
        var body = await recovered.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(scenario.Id, body.GetProperty("operationId").GetGuid());
        Assert.Equal(201, body.GetProperty("status").GetInt32());
        var original = body.GetProperty("result").GetRawText();
        using var replay = await scenario.Post(json: """{ "b": 1, "a": "private-input" }""");
        Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
        Assert.Equal(original, await replay.Content.ReadAsStringAsync());
        using var conflict = await scenario.Post(json: """{"a":"private-input","b":2}""");
        await CheckProblem(conflict, 409, "operation_conflict");
        await scenario.AssertRows(1);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var row = await db.Set<Operation>().SingleAsync();
        Assert.Equal(original, row.ResultJson);
        Assert.DoesNotContain("private-input", row.ResultJson);
        Assert.Equal(32, row.Fingerprint!.Length);
        Assert.Equal(1, row.NormalizationVersion);
    }

    [Fact]
    public async Task OperationJournalInsertFailureRollsBackPriorSyntheticEffect()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER reject_operation BEFORE INSERT ON Operations
            WHEN EXISTS (SELECT 1 FROM SyntheticEffects)
            BEGIN SELECT RAISE(ABORT, 'synthetic'); END;
            CREATE TRIGGER reject_effect AFTER INSERT ON SyntheticEffects
            WHEN EXISTS (SELECT 1 FROM Operations)
            BEGIN SELECT RAISE(ABORT, 'synthetic'); END;
            """);
        using var failure = await scenario.Post();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failure.StatusCode);
        await scenario.AssertRows(0);
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER reject_operation; DROP TRIGGER reject_effect");
        using var retry = await scenario.Post();
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        await scenario.AssertRows(1);
    }

    [Fact]
    public async Task OperationJournalNoContentAndRollback()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this);
        using var rolledBack = await scenario.Post("rollback");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, rolledBack.StatusCode);
        await scenario.AssertRows(0);
        await scenario.SeedDraft();
        for (var i = 0; i < 2; i++)
        {
            using var response = await scenario.Post("discard");
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Empty(await response.Content.ReadAsByteArrayAsync());
        }
        var receipt = await scenario.Client.GetFromJsonAsync<JsonElement>(scenario.Path);
        Assert.Equal(204, receipt.GetProperty("status").GetInt32());
        Assert.Equal(JsonValueKind.Null, receipt.GetProperty("result").ValueKind);
        using var differentType = await scenario.Post();
        await CheckProblem(differentType, 409, "operation_conflict");
        await scenario.AssertRows(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OperationJournalSerializesTwoIndependentRequests(bool equivalent)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this);
        var first = scenario.Post("pause");
        await scenario.FirstSaved.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var second = scenario.Post(json: equivalent ? "{ }" : """{"sourceRevisionId":"other"}""");
        try
        {
            await scenario.WaitForSecondWriter();
            Assert.False(second.IsCompleted);
        }
        finally
        {
            scenario.Release.TrySetResult();
        }
        using var a = await first;
        using var b = await second;
        Assert.Equal(HttpStatusCode.Created, a.StatusCode);
        if (equivalent)
        {
            Assert.Equal(a.StatusCode, b.StatusCode);
            Assert.Equal(await a.Content.ReadAsStringAsync(), await b.Content.ReadAsStringAsync());
        }
        else
            await CheckProblem(b, 409, "operation_conflict");
        await scenario.AssertRows(1);
    }

    [Fact]
    public async Task OperationJournalExpirationBeforeAndAfterBoundedCleanup()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this);
        using var created = await scenario.Post();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        scenario.Advance(TimeSpan.FromDays(7) - TimeSpan.FromTicks(1));
        Assert.Equal(0, await scenario.Sweep());
        using var valid = await scenario.Client.GetAsync(scenario.Path);
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
        scenario.Advance(TimeSpan.FromTicks(1));
        using var expired = await scenario.Client.GetAsync(scenario.Path);
        await CheckProblem(expired, 404, "not_found");
        using var retry = await scenario.Post();
        await CheckProblem(retry, 409, "operation_conflict");
        Assert.Equal(1, await scenario.Sweep());
        Assert.Equal(0, await scenario.Sweep());
        using var cleared = await scenario.Client.GetAsync(scenario.Path);
        await CheckProblem(cleared, 404, "not_found");
        using var reuse = await scenario.Post();
        await CheckProblem(reuse, 409, "operation_conflict");
        await scenario.AssertRows(1);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var marker = await db.Set<Operation>().AsNoTracking().SingleAsync();
        Assert.Equal(marker.ExpiresAtUtc, marker.ClearedAtUtc);
        Assert.Null(marker.Fingerprint);
        Assert.Null(marker.ResultJson);
        Assert.Null(marker.StatusCode);
        Assert.Null(marker.Kind);
        Assert.Null(marker.NormalizationVersion);
        Assert.Null(marker.ConfirmedAtUtc);
    }
}
