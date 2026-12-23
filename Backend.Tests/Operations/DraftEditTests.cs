using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Publishing;
using BakedWithLove.Api.Features.Scheduling;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private static async Task<JsonElement> ReadEditedDraft(OperationScenario scenario)
    {
        using var response = await scenario.Client.GetAsync(DraftPath);
        return await DraftBody(response);
    }

    [Fact]
    public async Task DraftEditNewProductKeepsIdentityAndOrderAcrossPriceAndInitialChoiceChanges()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var before = await ReadEditedDraft(scenario);
        var input = EditBody(scenario, AddProduct);
        using var create = await SendEdit(scenario.Client, AddProduct, input);
        var receipt = await DraftBody(create, HttpStatusCode.Created);
        var id = receipt.GetProperty("productId").GetGuid();
        var draft = await ReadEditedDraft(scenario);
        var products = draft.GetProperty("products");
        Assert.Equal(before.GetProperty("products").EnumerateArray().Select(p => p.GetRawText()),
            products.EnumerateArray().Take(3).Select(p => p.GetRawText()));
        Assert.Equal(id, products[3].GetProperty("id").GetGuid());
        Assert.Equal(JsonValueKind.Null, products[3].GetProperty("priceCop").ValueKind);
        Assert.Equal("soldOut", products[3].GetProperty("initialAvailability").GetString());

        var change = EditBody(scenario, ReplaceProduct, 4, Guid.NewGuid());
        change["product"]!["priceCop"] = 0;
        using var missing = await SendEdit(scenario.Client, ReplaceProduct, change, id);
        await CheckProblem(missing, 422, "invalid_product");
        change["initialAvailability"] = "available";
        using var saved = await SendEdit(scenario.Client, ReplaceProduct, change, id);
        Assert.Equal(5, (await DraftBody(saved)).GetProperty("draftVersion").GetInt64());
        var updated = (await ReadEditedDraft(scenario)).GetProperty("products")[3];
        Assert.Equal(id, updated.GetProperty("id").GetGuid());
        Assert.Equal(0, updated.GetProperty("priceCop").GetInt32());
        Assert.Equal("available", updated.GetProperty("initialAvailability").GetString());
        using var replay = await SendEdit(scenario.Client, AddProduct, input);
        Assert.Equal(receipt.GetRawText(), (await DraftBody(replay, HttpStatusCode.Created)).GetRawText());
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        Assert.Equal(3, await db.Set<BakedWithLove.Api.Features.Availability.Availability>().CountAsync());
        Assert.Equal(4, await db.Set<Product>().CountAsync());
        Assert.Equal(2, await db.Set<Operation>().CountAsync());
    }

    [Fact]
    public async Task DraftEditReplacementPreservesRetirementAndHistoricalPhoto()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var before = await ReadEditedDraft(scenario);
        var retired = before.GetProperty("products").EnumerateArray()
            .Single(p => p.GetProperty("visibility").GetString() == "retired").GetProperty("id").GetGuid();
        var input = EditBody(scenario, ReplaceProduct);
        using var unknown = await SendEdit(scenario.Client, ReplaceProduct, input, Guid.NewGuid());
        await CheckProblem(unknown, 404, "not_found");
        using var saved = await SendEdit(scenario.Client, ReplaceProduct, input);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        using var other = await SendEdit(scenario.Client, ReplaceProduct, input, retired);
        await CheckProblem(other, 409, "operation_conflict");
        var second = EditBody(scenario, ReplaceProduct, 4, Guid.NewGuid());
        second["product"]!["photoId"] = MenuData.PhotoId;
        second["product"]!["alt"] = "Foto";
        second["product"]!["vegan"] = false;
        using var replaced = await SendEdit(scenario.Client, ReplaceProduct, second, retired);
        Assert.Equal(HttpStatusCode.OK, replaced.StatusCode);
        var after = await ReadEditedDraft(scenario);
        var item = after.GetProperty("products").EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == retired);
        Assert.Equal("retired", item.GetProperty("visibility").GetString());
        Assert.Equal(MenuData.PhotoId, item.GetProperty("photoId").GetGuid());
        Assert.False(item.GetProperty("vegan").GetBoolean());
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var history = await db.Set<ProductEntryRow>().Where(e => e.ProductId == MenuData.First
            && e.RevisionId != scenario.DraftId).ToListAsync();
        Assert.Equal(2, history.Count);
        Assert.All(history, e =>
        {
            Assert.Equal(MenuData.PhotoId, e.PhotoId);
            Assert.Equal(0, e.PriceCop);
            Assert.Equal(Visibility.Included, e.Visibility);
        });
    }

    [Fact]
    public async Task DraftEditInvalidProductsLeaveVersionAndKeyIntact()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var original = await ReadEditedDraft(scenario);
        foreach (var (field, value) in new (string, JsonNode?)[]
        {
            ("priceCop", -1), ("name", " "), ("description", null), ("category", "Breakfast"),
            ("slots", new JsonArray()), ("slots", new JsonArray("morning", "morning")),
            ("slots", new JsonArray("night")), ("availability", "available"), ("alt", "sin foto")
        })
        {
            var request = EditBody(scenario, AddProduct);
            request["product"]![field] = value;
            using var rejected = await SendEdit(scenario.Client, AddProduct, request);
            await CheckProblem(rejected, 422, "invalid_product");
        }
        var photo = EditBody(scenario, ReplaceProduct);
        photo["product"]!["photoId"] = Guid.NewGuid();
        photo["product"]!["alt"] = "Inexistente";
        using var absent = await SendEdit(scenario.Client, ReplaceProduct, photo);
        await CheckProblem(absent, 422, "invalid_product");
        var stock = EditBody(scenario, ReplaceProduct);
        stock["initialAvailability"] = "available";
        using var denied = await SendEdit(scenario.Client, ReplaceProduct, stock);
        await CheckProblem(denied, 422, "invalid_product");
        var add = EditBody(scenario, AddProduct);
        add.Remove("initialAvailability");
        using var missing = await SendEdit(scenario.Client, AddProduct, add);
        await CheckProblem(missing, 422, "invalid_product");
        Assert.Equal(original.GetRawText(), (await ReadEditedDraft(scenario)).GetRawText());
        await CheckEditEffects(scenario, AddProduct, false);
        using var valid = await SendEdit(scenario.Client, AddProduct, EditBody(scenario, AddProduct));
        Assert.Equal(HttpStatusCode.Created, valid.StatusCode);
    }

    [Fact]
    public async Task DraftEditRejectsAmbiguousCommandsAndStaleIdentity()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var body = EditBody(scenario, AddProduct).ToJsonString();
        foreach (var json in new[]
        {
            body.Replace("\"priceCop\":null", "\"priceCop\":null,\"priceCop\":1"),
            body.Replace("\"priceCop\":null", "\"priceCop\":0.5"),
            body.Replace("\"priceCop\":null", "\"visibility\":\"retired\",\"priceCop\":null"),
            body.Replace("\"draftVersion\":3", "\"draftVersion\":3,\"draftVersion\":4"),
            body.Replace("\"draftVersion\":3", "\"draftVersion\":-1")
        })
        {
            Assert.NotEqual(body, json);
            using var response = await scenario.Client.PostAsync(DraftPath + "/products",
                new StringContent(json, Encoding.UTF8, "application/json"));
            await CheckProblem(response, 400, "invalid_request");
        }
        foreach (var kind in Edits)
        {
            var stale = EditBody(scenario, kind);
            stale["draftId"] = Guid.NewGuid();
            using var result = await SendEdit(scenario.Client, kind, stale);
            await CheckProblem(result, 409, "draft_conflict");
        }
        await CheckEditEffects(scenario, AddProduct, false);
    }

    [Fact]
    public async Task DraftEditScheduleValidatesPathsAndReplacesExceptions()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var before = await ReadEditedDraft(scenario);
        async Task Invalid(Action<JsonObject> mutate, string path)
        {
            var input = EditBody(scenario, ReplaceSchedule);
            mutate(input);
            using var response = await SendEdit(scenario.Client, ReplaceSchedule, input);
            await CheckProblem(response, 422, "invalid_schedule");
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.True(json.RootElement.GetProperty("errors").TryGetProperty(path, out _));
        }
        await Invalid(b => b["weeklyHours"]!.AsArray().RemoveAt(0), "weeklyHours");
        await Invalid(b => b["weeklyHours"]![1]!["weekday"] = 0, "weeklyHours[1].weekday");
        await Invalid(b => b["weeklyHours"]![2]!["opens"] = "25:00", "weeklyHours[2].opens");
        await Invalid(b => b["middayStarts"] = "16:00", "afternoonStarts");
        await Invalid(b => b["exceptions"]![0]!["localDate"] = "2026-02-29", "exceptions[0].localDate");
        await Invalid(b => b["exceptions"]!.AsArray().Add(b["exceptions"]![0]!.DeepClone()), "exceptions[1].localDate");
        await Invalid(b => b["exceptions"]![0]!["opens"] = "09:00", "exceptions[0]");
        await Invalid(b => b["exceptions"]![0] = JsonNode.Parse(
            """{"localDate":"2026-12-14","closed":false,"middayStarts":"11:00"}"""), "exceptions[0]");
        await Invalid(b => b["exceptions"]![0] = JsonNode.Parse(
            """{"localDate":"2026-12-15","closed":false,"middayStarts":"17:00"}"""), "exceptions[0]");
        Assert.Equal(before.GetRawText(), (await ReadEditedDraft(scenario)).GetRawText());
        var valid = EditBody(scenario, ReplaceSchedule);
        valid["exceptions"]!.AsArray().Add(JsonNode.Parse(
            """{"localDate":"2026-12-14","closed":false,"opens":"09:00","closes":"11:00"}"""));
        using var saved = await SendEdit(scenario.Client, ReplaceSchedule, valid);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var hours = (await ReadEditedDraft(scenario)).GetProperty("schedule");
        Assert.Equal("12:00", hours.GetProperty("middayStarts").GetString());
        Assert.Equal("11:00", hours.GetProperty("exceptions")[0].GetProperty("closes").GetString());
        var clear = EditBody(scenario, ReplaceSchedule, 4, Guid.NewGuid());
        clear["exceptions"] = new JsonArray();
        using var cleared = await SendEdit(scenario.Client, ReplaceSchedule, clear);
        Assert.Equal(5, (await DraftBody(cleared)).GetProperty("draftVersion").GetInt64());
        Assert.Empty((await ReadEditedDraft(scenario)).GetProperty("schedule").GetProperty("exceptions").EnumerateArray());
    }

    [Theory]
    [InlineData(ReplaceProduct, ReplaceSchedule)]
    [InlineData(ReplaceSchedule, AddProduct)]
    public async Task DraftEditCompetingDevicesShareOneVersion(string first, string second)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        using var browser = scenario.NewClient();
        await LoginAsEditor(browser);
        browser.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(browser));
        scenario.Probe.BeforeCommit = async () =>
        {
            scenario.Probe.Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            scenario.FirstSaved.TrySetResult();
            await scenario.Release.Task.WaitAsync(TimeSpan.FromSeconds(15));
        };
        var winner = SendEdit(scenario.Client, first, EditBody(scenario, first));
        await scenario.FirstSaved.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var loser = SendEdit(browser, second, EditBody(scenario, second, 3, Guid.NewGuid()));
        try
        {
            await scenario.WaitForSecondWriter();
            Assert.False(loser.IsCompleted);
        }
        finally { scenario.Release.TrySetResult(); }
        using var success = await winner;
        Assert.Equal(EditStatus(first), success.StatusCode);
        using var conflict = await loser;
        await CheckProblem(conflict, 409, "draft_conflict");
        await CheckEditEffects(scenario, first, true);
    }

    [Fact]
    public void DraftEditInheritedCutFailureIdentifiesException()
    {
        var error = Assert.Throws<ArgumentException>(() => BusinessSchedule.Regular(
            [new("2026-12-15", false, MiddayStarts: "16:00")]));
        Assert.Equal("exceptions[0]", error.ParamName);
    }
}
