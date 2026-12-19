using System.Data.Common;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private const string Holder = "synthetic-holder";
    private const string ExplicitPermissions = "edit publish availability";
    private string InitialPath => Path.Combine(temp.FullName, "synthetic.db");

    private BakedWithLoveDbContext InitialDb()
    {
        var options = new DbContextOptionsBuilder<BakedWithLoveDbContext>();
        SqliteStorage.Configure(options, InitialPath);
        return new BakedWithLoveDbContext(options.Options);
    }

    private WebApplication Provisioner(ProtectionStorage storage, IInterceptor? interceptor = null)
    {
        EditorialDataProtection.Initialize(storage);
        host.Logging.ClearProviders();
        AdministratorProvisioning.Configure(host, storage, InitialPath);
        if (interceptor != null)
            host.Services.ConfigureDbContext<BakedWithLoveDbContext>(options => options.AddInterceptors(interceptor));
        return host.Build();
    }

    private static Func<ConsoleKeyInfo> Keys(params string[] answers)
    {
        var input = new Queue<char>(string.Join('\r', answers) + "\r");
        return () =>
        {
            var value = input.Dequeue();
            var key = value switch
            {
                '\r' => ConsoleKey.Enter,
                '\u001b' => ConsoleKey.Escape,
                '\b' => ConsoleKey.Backspace,
                _ => ConsoleKey.A
            };
            return new ConsoleKeyInfo(value, key, false, false, false);
        };
    }

    private static Func<ConsoleKeyInfo> CorrectInput() =>
        Keys("BakedWithLove.Testing", Holder, Holder, ExplicitPermissions, TestPassword, TestPassword);

    private async Task<bool> Provision(WebApplication app, ProtectionStorage storage, Func<ConsoleKeyInfo> read)
    {
        using var terminal = new StringWriter();
        var result = await AdministratorProvisioning.ExecuteAsync(app.Services, storage, InitialPath, read, terminal);
        var disclosed = new[] { TestPassword, Holder, InitialPath, "Exception" }
            .Any(value => terminal.ToString().Contains(value, StringComparison.Ordinal));
        Assert.False(disclosed);
        return result;
    }

    [Fact]
    public async Task ProvisioningCommitsExactlyThreePermissionsAndRejectsSecondAccount()
    {
        var storage = Storage();
        await using var app = Provisioner(storage);
        using var db = InitialDb();
        await db.Database.MigrateAsync();
        Assert.True(ProvisioningDatabase.Preflight(db, InitialPath));
        Assert.True(await Provision(app, storage, CorrectInput()));
        var original = await db.Users.AsNoTracking().SingleAsync();
        Assert.True(original.IsActive && original.LockoutEnabled);
        Assert.Equal(Holder, original.UserName);
        using var scope = app.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True(await users.CheckPasswordAsync(original, TestPassword));
        var claims = await users.GetClaimsAsync(original);
        Assert.All(claims, claim => Assert.Equal(EditorialIdentity.PermissionClaim, claim.Type));
        Assert.Equal(new[] { "availability", "edit", "publish" }, claims.Select(c => c.Value).Order());
        var prompted = false;
        Assert.False(await Provision(app, storage, () => { prompted = true; return default; }));
        Assert.False(prompted);
        var after = await db.Users.AsNoTracking().SingleAsync();
        Assert.Equal(original.Id, after.Id);
        Assert.True(original.PasswordHash == after.PasswordHash && original.SecurityStamp == after.SecurityStamp);
        Assert.Equal(3, await db.UserClaims.CountAsync());
    }

    private sealed class ProvisionGate : DbTransactionInterceptor
    {
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
            DbConnection connection, TransactionStartingEventData eventData,
            InterceptionResult<DbTransaction> result, CancellationToken cancellationToken = default)
        {
            Entered.TrySetResult();
            await Release.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            return result;
        }
    }

    [Fact]
    public async Task ProvisioningRejectsParallelInvocationBeforeInput()
    {
        var storage = Storage();
        var gate = new ProvisionGate();
        await using var app = Provisioner(storage, gate);
        using var db = InitialDb();
        await db.Database.MigrateAsync();
        var first = Provision(app, storage, CorrectInput());
        await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var prompted = false;
        try
        {
            Assert.False(await Provision(app, storage, () => { prompted = true; return default; }));
            Assert.False(prompted);
        }
        finally
        {
            gate.Release.TrySetResult();
        }
        Assert.True(await first);
        Assert.Single(db.Users);
        Assert.Equal(3, db.UserClaims.Count());
    }

    private sealed class ProvisioningFault(int failAt) : SaveChangesInterceptor
    {
        internal int Saves { get; private set; }

        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
            CancellationToken cancellationToken = default)
        {
            if (++Saves == failAt)
                throw new IOException(TestPassword);
            return ValueTask.FromResult(result);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ProvisioningRollsBackAfterIdentitySaves(int failAt)
    {
        var storage = Storage();
        var failure = new ProvisioningFault(failAt);
        await using var app = Provisioner(storage, failure);
        using var db = InitialDb();
        await db.Database.MigrateAsync();
        Assert.False(await Provision(app, storage, CorrectInput()));
        Assert.Equal(failAt, failure.Saves);
        Assert.Empty(db.Users);
        Assert.Empty(db.UserClaims);
        Assert.True(await Provision(app, storage, CorrectInput()));
    }
}
