using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Scheduling;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private const string AddProduct = "product.create";
    private const string ReplaceProduct = "product.replace";
    private const string ReplaceSchedule = "schedule.replace";
    private static readonly string[] Edits = [AddProduct, ReplaceProduct, ReplaceSchedule];

    private static JsonObject EditBody(OperationScenario scenario, string kind, long version = 3, Guid? key = null)
    {
        var body = new JsonObject
        {
            ["operationId"] = key ?? scenario.Id,
            ["draftId"] = scenario.DraftId,
            ["draftVersion"] = version
        };
        if (kind == ReplaceSchedule)
        {
            body["weeklyHours"] = JsonSerializer.SerializeToNode(BusinessSchedule.Regular().WeeklyHours, JsonSerializerOptions.Web);
            body["middayStarts"] = "12:00";
            body["afternoonStarts"] = "16:00";
            body["exceptions"] = new JsonArray(new JsonObject { ["localDate"] = "2026-12-25", ["closed"] = true });
        }
        else
        {
            body["product"] = new JsonObject
            {
                ["name"] = "Editado",
                ["category"] = "morningDesserts",
                ["description"] = "Descripción",
                ["priceCop"] = null,
                ["slots"] = new JsonArray("morning", "afternoon")
            };
            if (kind == AddProduct) body["initialAvailability"] = "soldOut";
        }
        return body;
    }

    private static Task<HttpResponseMessage> SendEdit(HttpClient client, string kind, JsonObject body, Guid? id = null) =>
        kind switch
        {
            AddProduct => client.PostAsJsonAsync(DraftPath + "/products", body),
            ReplaceProduct => client.PutAsJsonAsync($"{DraftPath}/products/{id ?? MenuData.First}", body),
            ReplaceSchedule => client.PutAsJsonAsync(DraftPath + "/schedule", body),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

    private static HttpStatusCode EditStatus(string kind) =>
        kind == AddProduct ? HttpStatusCode.Created : HttpStatusCode.OK;

    private static async Task CheckEditEffects(OperationScenario scenario, string kind, bool committed)
    {
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var state = await db.Set<SiteState>().SingleAsync();
        Assert.Equal(scenario.DraftId, state.DraftRevisionId);
        Assert.Equal(scenario.RevisionId, state.PublishedRevisionId);
        Assert.Equal(7, state.Sequence);
        var row = await db.Set<Revision>().SingleAsync(r => r.Id == scenario.DraftId);
        Assert.Equal(committed ? 4 : 3, row.DraftVersion);
        Assert.Equal(committed && kind == ReplaceSchedule ? 720 : 690, row.MiddayStarts);
        Assert.Equal(committed && kind == ReplaceSchedule ? 1 : 0, await db.Set<SpecialDay>().CountAsync());
        var count = committed && kind == AddProduct ? 4 : 3;
        Assert.Equal(count, await db.Set<Product>().CountAsync());
        Assert.Equal(count, await db.Set<ProductEntryRow>().CountAsync(e => e.RevisionId == scenario.DraftId));
        var edits = await db.Set<ProductEntryRow>().Where(e => e.Name == "Editado").ToArrayAsync();
        if (committed && kind != ReplaceSchedule)
        {
            var edited = Assert.Single(edits);
            Assert.Equal(scenario.DraftId, edited.RevisionId);
            if (kind == ReplaceProduct) Assert.Equal(MenuData.First, edited.ProductId);
            else Assert.Equal(StockStatus.SoldOut, edited.InitialAvailability);
        }
        else Assert.Empty(edits);
        Assert.Equal(3, await db.Set<Stock>().CountAsync());
        var stock = await db.Set<Stock>().SingleAsync(s => s.ProductId == MenuData.First);
        Assert.Equal(StockStatus.SoldOut, stock.Status);
        Assert.Equal(0, stock.StockVersion);
        var receipts = await db.Set<Operation>().ToListAsync();
        if (!committed) Assert.Empty(receipts);
        else
        {
            var receipt = Assert.Single(receipts);
            Assert.Equal(scenario.Id, receipt.OperationId);
            Assert.Equal(kind, receipt.Kind);
            Assert.Equal((int)EditStatus(kind), receipt.StatusCode);
        }
    }

    public static IEnumerable<object[]> EditRevocations()
    {
        foreach (var kind in Edits)
            foreach (var method in new[] { "session", "permission", "inactive", "stamp" })
                foreach (var order in new[] { "new", "replay", "writerFirst" })
                    yield return [kind, method, order];
    }

    [Theory]
    [MemberData(nameof(EditRevocations))]
    public async Task DraftEditAuthorizationDuringRevocation(string kind, string method, string order)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var body = EditBody(scenario, kind);
        if (order == "replay")
        {
            using var original = await SendEdit(scenario.Client, kind, body);
            Assert.Equal(EditStatus(kind), original.StatusCode);
        }

        var writerFirst = order == "writerFirst";
        async Task Pause()
        {
            if (writerFirst) scenario.Probe.Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            scenario.FirstSaved.TrySetResult();
            await scenario.Release.Task.WaitAsync(TimeSpan.FromSeconds(15));
        }
        if (writerFirst) scenario.Probe.BeforeCommit = Pause;
        else scenario.Probe.BeforeBegin = Pause;
        var pending = SendEdit(scenario.Client, kind, body);
        await scenario.FirstSaved.Task.WaitAsync(TimeSpan.FromSeconds(10));
        scenario.Probe.BeforeBegin = null;
        var revocation = Task.Run(() => RevokeOperationAccess(scenario, method, "edit"));
        try
        {
            if (writerFirst)
            {
                await scenario.WaitForSecondWriter();
                Assert.False(revocation.IsCompleted);
            }
            else await revocation;
        }
        finally { scenario.Release.TrySetResult(); }
        using var result = await pending;
        await revocation;
        if (writerFirst)
        {
            Assert.Equal(EditStatus(kind), result.StatusCode);
            using var retry = await SendEdit(scenario.Client, kind, body);
            await CheckProblem(retry, 401, "unauthenticated");
        }
        else
        {
            await CheckProblem(result, 401, "unauthenticated");
            Assert.DoesNotContain("draftId", await result.Content.ReadAsStringAsync());
        }
        await CheckEditEffects(scenario, kind, order != "new");
    }

    [Fact]
    public async Task DraftEditRequiresEditAndSessionTokenOnEveryRoute()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        using var browser = scenario.NewClient();
        await LoginAsEditor(browser);
        foreach (var kind in Edits)
        {
            using var missing = await SendEdit(browser, kind, EditBody(scenario, kind));
            await CheckProblem(missing, 400, "invalid_csrf");
        }
        await RevokeOperationAccess(scenario, "permission", "edit");
        using var restricted = scenario.NewClient();
        await LoginAsEditor(restricted);
        restricted.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(restricted));
        foreach (var kind in Edits)
        {
            using var forbidden = await SendEdit(restricted, kind, EditBody(scenario, kind));
            await CheckProblem(forbidden, 403, "forbidden");
        }
        await CheckEditEffects(scenario, AddProduct, false);
    }

    [Theory]
    [InlineData(AddProduct)]
    [InlineData(ReplaceProduct)]
    [InlineData(ReplaceSchedule)]
    public async Task DraftEditRollbackThenReplay(string kind)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var body = EditBody(scenario, kind);
        scenario.Probe.BeforeCommit = () => throw new IOException("Fallo de confirmación.");
        using var failed = await SendEdit(scenario.Client, kind, body);
        await CheckProblem(failed, 503, "authentication_unavailable");
        await CheckEditEffects(scenario, kind, false);
        using var saved = await SendEdit(scenario.Client, kind, body);
        var receipt = await DraftBody(saved, EditStatus(kind));
        Assert.Equal(4, receipt.GetProperty("draftVersion").GetInt64());
        if (kind != ReplaceSchedule) body["product"]!["slots"] = new JsonArray("afternoon", "morning");
        using var replay = await SendEdit(scenario.Client, kind, body);
        Assert.Equal(receipt.GetRawText(), (await DraftBody(replay, EditStatus(kind))).GetRawText());
        if (kind == ReplaceSchedule) body["afternoonStarts"] = "16:01";
        else body["product"]!["priceCop"] = 0;
        using var mismatch = await SendEdit(scenario.Client, kind, body);
        await CheckProblem(mismatch, 409, "operation_conflict");
        await CheckEditEffects(scenario, kind, true);
    }
}
