using System.Data.Common;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Authentication;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Catalog;
using BakedWithLove.Api.Features.Publishing;
using BakedWithLove.Api.Features.Scheduling;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Stock = BakedWithLove.Api.Features.Availability.Availability;
using static BakedWithLove.Api.Features.Catalog.TimeSlot;

namespace BakedWithLove.Api.Tests.Catalog;

internal sealed class PublicMenuHost : IAsyncDisposable
{
    private readonly DirectoryInfo temp = Directory.CreateTempSubdirectory("bwl-public-");
    private readonly WebApplication app;
    private readonly DbContextOptions<BakedWithLoveDbContext> options;
    internal readonly MenuBarrier Barrier = new();
    internal readonly MenuClock Clock = new();
    internal string? OverridePath { get; set; }
    internal string PathName => Path.Combine(temp.FullName, "menu.db");
    internal HttpClient Client { get; private set; } = null!;
    internal BakedWithLoveDbContext Database() => new(options);

    internal PublicMenuHost()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.Logging.ClearProviders();
        builder.Services.AddEditorialDataProtection(null);
        builder.Services.AddEditorialIdentity();
        builder.Services.AddEditorialAuthentication(builder.Configuration);
        builder.Services.AddSingleton<TimeProvider>(Clock);
        builder.Services.AddDbContext<BakedWithLoveDbContext>(b =>
        {
            SqliteStorage.Configure(b, OverridePath ?? PathName);
            b.AddInterceptors(Barrier);
        });
        app = builder.Build();
        app.UseEditorialAuthentication();
        app.MapPublicMenu();
        app.MapEditorialAuthentication();
        app.Urls.Add("http://127.0.0.1:0");
        var settings = new DbContextOptionsBuilder<BakedWithLoveDbContext>();
        SqliteStorage.Configure(settings, PathName);
        options = settings.Options;
    }

    internal async Task Start(bool seed = true)
    {
        await using var db = Database();
        await db.Database.EnsureCreatedAsync();
        if (seed)
        {
            db.Add(new ApplicationUser { Id = "synthetic-id", UserName = "private" });
            await MenuData.Seed(db);
        }
        await app.StartAsync();
        Client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(app.Urls.Single())
        };
    }

    public async ValueTask DisposeAsync()
    {
        Barrier.Resume.TrySetResult();
        Client?.Dispose();
        await app.DisposeAsync();
        temp.Delete(true);
    }
}

internal sealed class MenuClock : TimeProvider
{
    public DateTimeOffset Instant { get; set; } = new(2026, 12, 15, 16, 29, 55, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Instant;
}

internal sealed class MenuBarrier : DbCommandInterceptor
{
    internal readonly TaskCompletionSource Paused = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal readonly TaskCompletionSource Resume = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal bool SimulateBusy { get; set; }
    internal string? PauseBefore { get; set; }
    internal readonly List<string> Queries = [];

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Queries.Add(command.CommandText);
        if (SimulateBusy) throw new Microsoft.Data.Sqlite.SqliteException("Simulated timeout", 5);
        if (PauseBefore != null && command.CommandText.Contains(PauseBefore) && Paused.TrySetResult())
        {
            Assert.NotNull(command.Transaction);
            await Resume.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
        }
        return result;
    }
}

internal static class MenuData
{
    internal static readonly Guid First = Guid.Parse("aaaa0000-0000-0000-0000-000000000001");
    internal static readonly Guid Second = Guid.Parse("bbbb0000-0000-0000-0000-000000000002");
    internal static readonly Guid PhotoId = Guid.NewGuid();
    private static readonly Guid Hidden = Guid.NewGuid();
    private static readonly DateTime Created = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    internal static async Task Seed(BakedWithLoveDbContext db, long firstStockVersion = 0)
    {
        var first = new Stock(First, StockStatus.SoldOut);
        db.AddRange(new Product(First), new Product(Second), new Product(Hidden),
            first, new Stock(Second, StockStatus.Available),
            new Stock(Hidden, StockStatus.Available), new Photo(PhotoId, "secret-key", "webp", 100, 100, 500, true));
        db.Entry(first).Property(s => s.StockVersion).CurrentValue = firstStockVersion;
        await db.SaveChangesAsync();
        var state = await db.Set<SiteState>().SingleAsync();
        state.PublishedRevisionId = await AddVersion(db, "A");
        state.Sequence = 7;
        await db.SaveChangesAsync();
        await AddVersion(db, "History");
        state.DraftRevisionId = await AddVersion(db, "Private", false);
        await db.SaveChangesAsync();
    }

    internal static async Task<Guid> AddVersion(BakedWithLoveDbContext db, string name, bool publish = true)
    {
        var stock = await db.Set<Stock>().ToDictionaryAsync(s => s.ProductId);
        var draft = new MenuDraft();
        var first = new ProductEntry(First, name, "Desc", ProductCategory.Drinks, 0, [Midday, Morning])
        {
            PhotoId = PhotoId,
            Alt = "Test",
            Vegan = false
        };
        var second = new ProductEntry(Second, "Lunch", "Desc", ProductCategory.Lunch, 5, [Midday]);
        var retired = new ProductEntry(Hidden, "Hidden", "Desc", ProductCategory.Breakfast, 3, [Afternoon]);
        draft.Save(new(second, Visibility.Included, null), 0, stock[Second]);
        draft.Save(new(first, Visibility.Included, null), 1, stock[First]);
        draft.Save(new(retired, Visibility.Retired, null), 2, stock[Hidden]);
        var schedule = name == "B" ? BusinessSchedule.Regular([new("2026-12-15", true)]) : BusinessSchedule.Regular();
        var row = db.AddDraft(draft, schedule, "synthetic-id", Created);
        await db.SaveChangesAsync();
        // Empate de posición con orden de inserción inverso al de los identificadores.
        await db.Set<ProductEntryRow>().Where(e => e.RevisionId == row.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.Position, 0));
        if (publish)
        {
            row.PublishedAtUtc = Created.AddHours(1);
            await db.SaveChangesAsync();
        }
        return row.Id;
    }
}
