using System.Data.Common;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Authentication;
using BakedWithLove.Api.Features.Operations;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private sealed class OperationProbe : DbTransactionInterceptor, ISaveChangesInterceptor, IDbCommandInterceptor
    {
        internal MenuBarrier? ReadBarrier;

        public ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData data, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            // Excluir la autenticación previa del middleware y detener una sola consulta transaccional.
            if (command.Transaction != null && ReadBarrier is { PauseBefore: { } sql } barrier &&
                command.CommandText.Contains(sql) && Interlocked.Exchange(ref ReadBarrier, null) != null)
                return barrier.ReaderExecutingAsync(command, data, result, cancellationToken);
            return ValueTask.FromResult(result);
        }

        internal TaskCompletionSource? Started;
        internal Func<Task>? BeforeCommit;
        internal Func<Task>? BeforeBegin;
        internal Func<Task>? AfterBegin;
        internal Func<DbContext, Task>? AfterSave;

        public async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData data, int result,
            CancellationToken cancellationToken = default)
        {
            if (AfterSave is { } inspect) await inspect(data.Context!);
            return result;
        }

        public override async ValueTask<DbTransaction> TransactionStartedAsync(
            DbConnection connection, TransactionEndEventData eventData, DbTransaction result,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.Exchange(ref AfterBegin, null) is { } wait) await wait();
            return result;
        }

        public override async ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
            DbConnection connection, TransactionStartingEventData eventData,
            InterceptionResult<DbTransaction> result, CancellationToken cancellationToken = default)
        {
            Started?.TrySetResult();
            if (BeforeBegin is { } wait) await wait();
            return result;
        }

        public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction, TransactionEventData eventData, InterceptionResult result,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.Exchange(ref BeforeCommit, null) is { } wait) await wait();
            return result;
        }
    }

    private sealed class OperationScenario : IAsyncDisposable
    {
        private readonly X509Certificate2 certificate = LoopbackCertificate();
        private readonly TicketClock clock = new();
        internal TimeProvider? ResultClock { get; set; }
        internal OperationJournal.DraftChange? DraftProbe { get; set; }
        internal readonly OperationProbe Probe = new();
        internal readonly CookieContainer Cookies = new();
        internal readonly TaskCompletionSource FirstSaved = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal WebApplication App { get; private set; } = null!;
        internal HttpClient Client { get; private set; } = null!;
        internal Guid Id { get; } = Guid.NewGuid();
        internal Guid DraftId { get; private set; }
        internal Guid RevisionId { get; private set; }
        internal string Path => $"/api/admin/operations/{Id}";
        internal HttpClient NewClient() => HttpsClient(App, certificate, new CookieContainer());

        internal async Task Start(DataProtectionTests owner, bool catalog = false, bool lifecycle = false,
            bool publisher = false, long firstStockVersion = 0)
        {
            App = await owner.StartAuthentication(certificate, interceptor: Probe,
                operationClock: () => ResultClock ?? clock, testRoutes: app =>
                {
                    if (lifecycle) return;
                    app.MapPost("/api/admin/synthetic/{id:guid}", Execute).RequireAuthorization();
                });
            await using var scope = App.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TABLE SyntheticEffects (Id INTEGER PRIMARY KEY);
                CREATE TRIGGER synthetic_effect AFTER INSERT ON Products
                WHEN NEW.Id GLOB 'D06D0000-*'
                BEGIN INSERT INTO SyntheticEffects VALUES (NULL); END;
                """);
            if (publisher && !catalog)
            {
                var changes = App.Services.GetRequiredService<EditorialSecurityChanges>();
                Assert.True((await changes.SetPermissionAsync(Account, "publish", true, default)).Succeeded);
            }
            if (catalog)
            {
                var changes = App.Services.GetRequiredService<EditorialSecurityChanges>();
                foreach (var permission in new[] { "availability", "publish" })
                    Assert.True((await changes.SetPermissionAsync(Account, permission, true, default)).Succeeded);
                await SeedDraft(firstStockVersion);
            }
            Client = HttpsClient(App, certificate, Cookies);
            await LoginAsEditor(Client);
            Client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(Client));
        }

        internal async Task SeedDraft(long firstStockVersion = 0)
        {
            await using var scope = App.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
            await MenuData.Seed(db, firstStockVersion);
            var state = await db.Set<SiteState>().SingleAsync();
            DraftId = state.DraftRevisionId!.Value;
            RevisionId = state.PublishedRevisionId!.Value;
            await db.Set<Revision>().Where(r => r.Id == DraftId)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.BaseRevisionId, RevisionId));
        }

        private static OperationJournal Journal(HttpContext http) =>
            http.RequestServices.GetRequiredService<OperationJournal>();

        private async Task<IResult> Execute(HttpContext http, Guid id)
        {
            var mode = http.Request.Query["mode"].ToString();
            var kind = mode switch
            {
                "discard" => "draft.discard",
                "edit" => "schedule.replace",
                "batch" or "batchPause" or "batchRollback" or "earlyCommit" => "availability.batch",
                "undo" => "availability.undo",
                _ => "draft.create"
            };
            var content = await http.Request.ReadFromJsonAsync<JsonElement>(http.RequestAborted);
            if (DraftProbe is { } probe)
            {
                var target = http.Request.Query["batch"].ToString();
                var command = new OperationRequest(id, mode, target.Length == 0 ? "synthetic" : target, content);
                return await Journal(http).ExecuteAsync(http, command, probe);
            }
            var resource = kind == "availability.undo" ? http.Request.Query["batch"].ToString() : "synthetic";
            var request = new OperationRequest(id, kind, resource, content);
            var result = await Journal(http).ExecuteAsync(http, request, async (next, token) =>
            {
                if (mode == "earlyCommit")
                {
                    var captured = http.RequestServices.GetRequiredService<BakedWithLoveDbContext>();
                    if (captured.Database.CurrentTransaction is { } exposed)
                        await exposed.CommitAsync(token);
                    throw new IOException("Interrupción sintética del delegado.");
                }
                if (mode is "rollback" or "batchRollback")
                    Probe.BeforeCommit = () => throw new IOException("Fallo sintético antes de confirmar.");
                if (mode is "pause" or "batchPause")
                    Probe.BeforeCommit = async () =>
                    {
                        Probe.Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
                        FirstSaved.TrySetResult();
                        await Release.Task.WaitAsync(TimeSpan.FromSeconds(15));
                    };
                var success = kind switch
                {
                    "availability.batch" or "availability.undo" =>
                        OperationSuccess.Batch(Guid.NewGuid(), RevisionId, next!.Value, []),
                    "draft.discard" => OperationSuccess.NoContent(),
                    "schedule.replace" => OperationSuccess.Draft(DraftId, checked(content.GetProperty("draftVersion").GetInt64() + 1)),
                    _ => OperationSuccess.CreatedDraft(Guid.NewGuid(), 0, null)
                };
                var effect = Guid.Parse("d06d0000" + Guid.NewGuid().ToString("D")[8..]);
                return (success, [new Product(effect)]);
            });
            if (mode == "disconnect") http.Abort();
            return result;
        }

        internal Task<HttpResponseMessage> Post(string mode = "", string json = "{}", HttpClient? client = null,
            Guid? id = null, Guid? batch = null)
        {
            if (mode == "discard" && json == "{}") json = JsonSerializer.Serialize(new { draftId = DraftId, draftVersion = 3 });
            return (client ?? Client).PostAsync($"/api/admin/synthetic/{id ?? Id}?mode={mode}&batch={batch}",
                new StringContent(json, System.Text.Encoding.UTF8, "application/json"));
        }

        internal Task WaitForSecondWriter() => Probe.Started!.Task.WaitAsync(TimeSpan.FromSeconds(10));

        internal async Task AssertRows(int expected, long? sequence = null)
        {
            await using var scope = App.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
            Assert.Equal(expected, await db.Set<Operation>().CountAsync());
            Assert.Equal(expected, await db.Database.SqlQueryRaw<int>("SELECT count(*) AS Value FROM SyntheticEffects").SingleAsync());
            if (sequence != null) Assert.Equal(sequence.Value, (await db.Set<SiteState>().SingleAsync()).Sequence);
        }

        internal void Advance(TimeSpan elapsed) => clock.Now += elapsed;
        internal Task<int> Sweep() =>
            new OperationCleanup(App.Configuration, clock, NullLogger<OperationCleanup>.Instance).SweepAsync(default);

        public async ValueTask DisposeAsync()
        {
            Release.TrySetResult();
            Client?.Dispose();
            if (App != null) await App.DisposeAsync();
            certificate.Dispose();
        }
    }
}
