using System.Data.Common;
using System.Net;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private sealed class RecoveryWriters : DbTransactionInterceptor
    {
        internal bool Enabled;
        internal readonly HashSet<DbConnection> Connections = [];
        private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
            DbConnection connection, TransactionStartingEventData eventData,
            InterceptionResult<DbTransaction> result, CancellationToken cancellationToken = default)
        {
            if (Enabled)
            {
                lock (Connections)
                    if (Connections.Add(connection) && Connections.Count == 2)
                        ready.TrySetResult();
                await ready.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
            }
            return result;
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RecoverySerializesIndependentConsumersAndFifthFailure(bool valid)
    {
        using var certificate = LoopbackCertificate();
        var gate = new RecoveryWriters();
        await using var app = await StartAuthentication(certificate, interceptor: gate);
        var recovery = Recovery(app);
        var code = await Issue(recovery);
        var altered = (code[0] == 'a' ? "b" : "a") + code[1..];
        if (!valid)
            for (var i = 0; i < 3; i++)
                Assert.False(await recovery.ResetAsync(Account, altered, NewPassword));

        var input = valid ? code : altered;
        gate.Enabled = true;
        var outcomes = await Task.WhenAll(recovery.ResetAsync(Account, input, NewPassword),
            recovery.ResetAsync(Account, input, WrongPassword));
        gate.Enabled = false;
        Assert.Equal(2, gate.Connections.Count);
        Assert.Equal(valid ? 1 : 0, outcomes.Count(x => x));
        using var db = InitialDb();
        Assert.Empty(db.UserTokens);
        Assert.False(await recovery.ResetAsync(Account, code, NewPassword));
        using var client = HttpsClient(app, certificate, new CookieContainer());
        await LoginAsEditor(client, !valid ? TestPassword : outcomes[0] ? NewPassword : WrongPassword);
    }

    [Fact]
    public async Task RecoverySerializesTwoIssuersAndKeepsOnlyOneUsableCode()
    {
        using var certificate = LoopbackCertificate();
        var gate = new RecoveryWriters();
        await using var app = await StartAuthentication(certificate, interceptor: gate);
        var recovery = Recovery(app);
        gate.Enabled = true;
        var codes = await Task.WhenAll(Issue(recovery), Issue(recovery));
        gate.Enabled = false;
        Assert.Equal(2, gate.Connections.Count);
        Assert.True(codes[0] != codes[1]);
        using var db = InitialDb();
        Assert.Equal(1, await db.UserTokens.CountAsync());
        var first = await recovery.ResetAsync(Account, codes[0], NewPassword);
        var second = await recovery.ResetAsync(Account, codes[1], WrongPassword);
        Assert.NotEqual(first, second);
        Assert.Empty(db.UserTokens);
    }

    [Fact]
    public async Task RecoveryPersistsAcrossHostRestartAndAllowsCorrectFifthAttempt()
    {
        using var certificate = LoopbackCertificate();
        string code;
        await using (var app = await StartAuthentication(certificate))
        {
            var recovery = Recovery(app);
            code = await Issue(recovery);
            for (var i = 0; i < 4; i++)
                Assert.False(await recovery.ResetAsync(Account, "invalid", NewPassword));
            await app.StopAsync();
        }
        await using var restarted = await StartAuthentication(certificate, initialize: false);
        var service = Recovery(restarted);
        Assert.True(await service.ResetAsync(Account, code, NewPassword));
        Assert.False(await service.ResetAsync(Account, code, WrongPassword));
    }

    [Theory]
    [InlineData("UPDATE ON AspNetUsers")]
    [InlineData("UPDATE ON AdministrativeSessions")]
    [InlineData("DELETE ON AspNetUserTokens")]
    public async Task RecoveryRollsBackAllChangesOnSqliteFailure(string action)
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        using var client = HttpsClient(app, certificate, new CookieContainer());
        await LoginAsEditor(client);
        var recovery = Recovery(app);
        var code = await Issue(recovery);
        using var db = InitialDb();
        await db.Users.Where(u => u.Id == Account).ExecuteUpdateAsync(set => set
            .SetProperty(u => u.AccessFailedCount, 3).SetProperty(u => u.LockoutEnd, DateTimeOffset.UtcNow.AddHours(1)));
        var before = await AccountState(db);
        await db.Database.ExecuteSqlRawAsync(action switch
        {
            "UPDATE ON AspNetUsers" => "CREATE TRIGGER Fault AFTER UPDATE ON AspNetUsers BEGIN SELECT RAISE(ABORT,'test'); END",
            "UPDATE ON AdministrativeSessions" => "CREATE TRIGGER Fault AFTER UPDATE ON AdministrativeSessions BEGIN SELECT RAISE(ABORT,'test'); END",
            _ => "CREATE TRIGGER Fault AFTER DELETE ON AspNetUserTokens BEGIN SELECT RAISE(ABORT,'test'); END"
        });
        Assert.False(await recovery.ResetAsync(Account, code, NewPassword));
        var after = await AccountState(db);
        Assert.True(before.PasswordHash == after.PasswordHash && before.SecurityStamp == after.SecurityStamp);
        Assert.Equal(before.LockoutEnd, after.LockoutEnd);
        Assert.Equal(3, after.AccessFailedCount);
        Assert.Null((await db.Set<AdministrativeSession>().SingleAsync()).RevokedAtUtc);
        Assert.Equal(1, await db.UserTokens.CountAsync());
        Assert.Equal("{\"status\":\"ok\"}", await client.GetStringAsync("/api/health"));
        using var live = await client.GetAsync(SessionPath);
        await CheckSession(live);
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER Fault");
        Assert.True(await recovery.ResetAsync(Account, code, NewPassword));
    }

    [Fact]
    public async Task RecoveryFailedReplacementAndFailureCounterPreservePriorRecord()
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        var recovery = Recovery(app);
        var code = await Issue(recovery);
        using var db = InitialDb();
        await db.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER Fault AFTER UPDATE ON AspNetUserTokens BEGIN SELECT RAISE(ABORT,'test'); END");
        Assert.Null(await recovery.IssueAsync(Account));
        Assert.False(await recovery.ResetAsync(Account, "invalid", NewPassword));
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER Fault");
        for (var i = 0; i < 4; i++)
            Assert.False(await recovery.ResetAsync(Account, "invalid", NewPassword));
        Assert.True(await recovery.ResetAsync(Account, code, NewPassword));
    }

    [Fact]
    public async Task RecoveryRejectsLostProtectionWhilePublicHealthContinues()
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        var recovery = Recovery(app);
        var code = await Issue(recovery);
        File.Delete(Storage().Marker);
        Assert.Null(await recovery.IssueAsync(Account));
        Assert.False(await recovery.ResetAsync(Account, code, NewPassword));
        using var client = HttpsClient(app, certificate, new CookieContainer());
        Assert.Equal("{\"status\":\"ok\"}", await client.GetStringAsync("/api/health"));
        using var db = InitialDb();
        Assert.Equal(1, await db.UserTokens.CountAsync());
    }
}
