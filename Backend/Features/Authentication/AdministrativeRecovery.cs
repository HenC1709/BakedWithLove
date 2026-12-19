using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using static BakedWithLove.Api.Features.Authentication.RecoveryTokenProvider;

namespace BakedWithLove.Api.Features.Authentication;

internal sealed class AdministrativeRecovery(IServiceScopeFactory scopes, TimeProvider? time = null)
{
    private readonly TimeProvider clock = time ?? TimeProvider.System;
    private enum Operation { Issue, Revoke, Reset }
    private sealed record State(byte[] Fingerprint, DateTimeOffset Issued, int Failures)
    {
        internal bool Current(DateTimeOffset now) => Fingerprint is { Length: 32 }
            && Failures is >= 0 and < 5 && now >= Issued && now - Issued < TimeSpan.FromMinutes(15);
    }

    internal async Task<string?> IssueAsync(string id, CancellationToken cancellation = default) =>
        (await RunAsync(Operation.Issue, id, null, null, cancellation)).Code;

    internal async Task<bool> RevokeAsync(string id, CancellationToken cancellation = default) =>
        (await RunAsync(Operation.Revoke, id, null, null, cancellation)).Confirmed;

    internal async Task<bool> ResetAsync(string id, string code, string password, CancellationToken cancellation = default) =>
        (await RunAsync(Operation.Reset, id, code, password, cancellation)).Confirmed;

    private async Task<(bool Confirmed, string? Code)> RunAsync(Operation operation, string id, string? code,
        string? password, CancellationToken cancellation)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var services = scope.ServiceProvider;
            var availability = services.GetRequiredService<KeyRingAvailability>();
            availability.Refresh();
            availability.RequireAvailable();
            var db = services.GetRequiredService<BakedWithLoveDbContext>();
            if (!File.Exists(db.Database.GetDbConnection().DataSource))
                return default;

            var users = services.GetRequiredService<UserManager<ApplicationUser>>();
            var provider = services.GetRequiredService<RecoveryTokenProvider>();
            var protection = services.GetRequiredService<IDataProtectionProvider>();
            // SQLite toma el bloqueo de escritura antes de leer el contador y el sello.
            await using var transaction = await db.Database.BeginTransactionAsync(cancellation);
            var user = await db.Users.SingleOrDefaultAsync(u => u.Id == id, cancellation);
            if (user == null || string.IsNullOrEmpty(user.SecurityStamp))
                return default;

            var row = await db.UserTokens.FindAsync([id, Name, Purpose], cancellation);
            var protector = protection.CreateProtector(Name, Purpose, id, user.SecurityStamp);
            provider.Owner = user;
            string? issued = null;
            State? consumed = null;
            var confirmed = true;
            if (operation == Operation.Issue)
            {
                issued = await users.GeneratePasswordResetTokenAsync(user);
                if (row == null)
                {
                    row = new IdentityUserToken<string> { UserId = id, LoginProvider = Name, Name = Purpose };
                    db.UserTokens.Add(row);
                }
                var state = new State(provider.Fingerprint!, clock.GetUtcNow(), 0);
                row.Value = protector.Protect(JsonSerializer.Serialize(state));
            }
            else if (row == null)
                return default;
            else if (operation == Operation.Revoke)
                db.UserTokens.Remove(row);
            else
            {
                var state = JsonSerializer.Deserialize<State>(protector.Unprotect(row.Value!))!;
                if (!state.Current(clock.GetUtcNow()))
                {
                    db.UserTokens.Remove(row);
                    confirmed = false;
                }
                else
                {
                    provider.Fingerprint = state.Fingerprint;
                    var previousHash = user.PasswordHash;
                    var result = await users.ResetPasswordAsync(user, code!, password!);
                    if (provider.Matched == false)
                    {
                        confirmed = false;
                        if (state.Failures == 4)
                            db.UserTokens.Remove(row);
                        else
                            row.Value = protector.Protect(JsonSerializer.Serialize(state with { Failures = state.Failures + 1 }));
                    }
                    else
                    {
                        if (!result.Succeeded || provider.Matched != true)
                            return default;
                        if (previousHash != null && users.PasswordHasher.VerifyHashedPassword(
                            user, previousHash, password!) != PasswordVerificationResult.Failed)
                            return default;
                        consumed = state;
                        await ConsumeAsync(db, user, row, cancellation);
                    }
                }
            }

            await db.SaveChangesAsync(cancellation);
            availability.RequireAvailable();
            if (consumed != null && !consumed.Current(clock.GetUtcNow()))
                return default;
            await transaction.CommitAsync(cancellation);
            return (confirmed, issued);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Sin detalles de Identity, datos de entrada ni excepciones de almacenamiento.
            return default;
        }
    }

    private async Task ConsumeAsync(BakedWithLoveDbContext db, ApplicationUser user,
        IdentityUserToken<string> row, CancellationToken cancellation)
    {
        db.UserTokens.Remove(row);
        user.AccessFailedCount = 0;
        user.LockoutEnd = null;
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        await db.Set<AdministrativeSession>()
            .Where(s => s.UserId == user.Id && s.RevokedAtUtc == null)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.RevokedAtUtc,
                s => s.CreatedAtUtc > now ? s.CreatedAtUtc : now), cancellation);
    }
}
