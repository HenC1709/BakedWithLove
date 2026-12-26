using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BakedWithLove.Api.Features.Operations;

internal sealed partial class OperationJournal(IServiceScopeFactory scopes,
    IOptions<IdentityOptions> identity, IOptionsMonitor<CookieAuthenticationOptions> cookies, TimeProvider clock)
{
    private const long LifetimeSeconds = 7 * 24 * 60 * 60;

    internal delegate Task<(OperationSuccess Result, Product[] Additions)> Change(long? nextSequence,
        CancellationToken cancellation);

    internal Task<IResult> ExecuteAsync(HttpContext context, OperationRequest request, Change change) =>
        RunAsync(context, request.OperationId, request, change, null);

    internal delegate DraftDecision DraftChange(DraftSnapshot? snapshot);

    internal Task<IResult> ExecuteAsync(HttpContext context, OperationRequest request, DraftChange change) =>
        RunAsync(context, request.OperationId, request, null, change);

    internal Task<IResult> RecoverAsync(HttpContext context, Guid operationId) =>
        RunAsync(context, operationId, null, null, null);

    private async Task<IResult> RunAsync(HttpContext context, Guid id, OperationRequest? request, Change? change,
        DraftChange? draftChange)
    {
        var permission = OperationRequest.Permission(request?.Kind);
        if (id == Guid.Empty || request != null && permission == null) return Error(400, "invalid_request");
        var undo = request?.Kind == "availability.undo" && request.Resource.StartsWith(BatchResource + "/", StringComparison.Ordinal);
        if ((undo || request?.Kind == "publication.create" || request is { Kind: "availability.batch", Resource: BatchResource })
            && (change != null || draftChange != null))
            return Error(400, "invalid_request");

        var token = context.RequestAborted;
        var ticket = await context.AuthenticateAsync(EditorialAuthentication.Scheme);
        var options = cookies.Get(EditorialAuthentication.Scheme);
        var ticketClock = options.TimeProvider!;
        if (!ticket.Succeeded || ticket.Principal is not { } principal || ticket.Properties?.ExpiresUtc is not { } expiry
            || principal.FindFirstValue(identity.Value.ClaimsIdentity.UserIdClaimType) is not { } author)
            return Error(401, "unauthenticated");

        // Ningún delegado recibe el contexto privado ni controla la confirmación.
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var validator = scope.ServiceProvider.GetRequiredService<EditorialSessionValidator>();
        try
        {
            if (!File.Exists(db.Database.GetDbConnection().DataSource)) return Unavailable();

            // Microsoft.Data.Sqlite abre BEGIN IMMEDIATE por defecto. El validador comparte el contexto scoped.
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            if (!await validator.IsCurrentAsync(principal, expiry, ticketClock, token))
                return RejectSession(context, options);
            if (permission != null && !principal.HasClaim(EditorialIdentity.PermissionClaim, permission))
                return Error(403, "forbidden");

            var row = await db.Set<Operation>().AsNoTracking()
                .SingleOrDefaultAsync(o => o.AuthorId == author && o.OperationId == id, token);
            var expired = row != null && IsExpired(row, clock.GetUtcNow());
            if (row != null && !expired)
            {
                var originalPermission = OperationRequest.Permission(row.Kind);
                if (originalPermission == null || !principal.HasClaim(EditorialIdentity.PermissionClaim, originalPermission))
                    return Error(403, "forbidden");
            }

            if (request == null)
            {
                if (expiry <= ticketClock.GetUtcNow()) return RejectSession(context, options);
                return row == null || expired ? Error(404, "not_found") : OperationSuccess.FromStored(row).Recovery(id);
            }
            if (row != null && (expired || row.Kind != request.Kind ||
                row.NormalizationVersion == null || row.Fingerprint == null)) return Conflict();

            var version = row?.NormalizationVersion ?? OperationFingerprint.CurrentVersion;
            byte[] fingerprint;
            try
            {
                fingerprint = OperationFingerprint.Compute(request, version);
            }
            catch (NotSupportedException) when (row != null)
            {
                return Conflict();
            }
            catch (JsonException) when (request.Kind == "availability.batch" && OperationVersions.HasDuplicateProducts(request.Content))
            {
                return row == null ? Error(422, "invalid_batch") : Conflict();
            }
            catch (JsonException)
            {
                return Error(400, "invalid_request");
            }

            if (row != null)
            {
                if (expiry <= ticketClock.GetUtcNow()) return RejectSession(context, options);
                return CryptographicOperations.FixedTimeEquals(fingerprint, row.Fingerprint!)
                    ? OperationSuccess.FromStored(row).Replay() : Conflict();
            }

            var state = await db.Set<SiteState>().SingleOrDefaultAsync(s => s.Id == 1, token);
            if (state == null || state.Sequence < 0) return Unavailable();
            StockChange[]? original = null;
            IResult? failure;
            if (undo)
                (original, failure) = await ReadOriginalAsync(db, state, request, author, token);
            else
                failure = await OperationVersions.CheckAsync(db, state, request, token);
            if (failure != null) return failure;

            // La reserva es local. Solo se avanza el contador tras guardar los cambios del delegado.
            long? next = request.Kind is "publication.create" or "availability.batch" or "availability.undo"
                ? checked(state.Sequence + 1) : null;
            OperationSuccess success;
            long? batchTime = null;
            if (request.Kind == "publication.create")
            {
                var rejection = await SealPublicationAsync(db, state, request, author, token);
                if (rejection != null) return rejection;
                success = OperationSuccess.Publication(state.PublishedRevisionId!.Value, next!.Value);
            }
            else if (undo || request is { Kind: "availability.batch", Resource: BatchResource })
            {
                var outcome = await StageBatchAsync(db, state, request, author, next!.Value, original, token);
                if (outcome.Error != null) return outcome.Error;
                success = outcome.Success!;
                batchTime = outcome.CreatedAt;
            }
            else if (draftChange != null)
            {
                var outcome = await StageDraftAsync(db, state, request, author, draftChange, token);
                if (outcome.Error != null) return outcome.Error;
                success = outcome.Success!;
            }
            else
            {
                var result = await change!(next, token);
                db.AddRange(result.Additions);
                success = result.Result;
            }
            // EF ordena el alta de la operación antes de los lotes que la referencien.
            var confirmed = batchTime ?? clock.GetUtcNow().ToUnixTimeSeconds();
            db.Add(new Operation
            {
                AuthorId = author,
                OperationId = id,
                Kind = request.Kind,
                NormalizationVersion = version,
                Fingerprint = fingerprint,
                StatusCode = success.Status,
                ResultJson = success.Json,
                ConfirmedAtUtc = confirmed,
                ExpiresAtUtc = checked(confirmed + LifetimeSeconds)
            });
            await db.SaveChangesAsync(token);
            if (next != null && db.IncrementPublicSequence() != next) return Unavailable();
            if (expiry <= ticketClock.GetUtcNow()) return RejectSession(context, options);
            await transaction.CommitAsync(token);
            return success.Replay();
        }
        catch (DbUpdateConcurrencyException) when (request != null)
        {
            return OperationVersions.Conflict(request.Kind);
        }
        catch (Exception error) when (error is SqliteException or DbUpdateException or IOException
            or UnauthorizedAccessException or TimeoutException or OverflowException)
        {
            return Unavailable();
        }
        finally
        {
            // Un rollback también invalida las versiones originales y entidades rastreadas por EF.
            db.ChangeTracker.Clear();
        }
    }

    private static IResult RejectSession(HttpContext context, CookieAuthenticationOptions options)
    {
        options.CookieManager.DeleteCookie(context, options.Cookie.Name!, options.Cookie.Build(context));
        return Error(401, "unauthenticated");
    }

    private static bool IsExpired(Operation row, DateTimeOffset now) =>
        row.ClearedAtUtc != null || row.ExpiresAtUtc <= now.ToUnixTimeSeconds();

    private static IResult Unavailable() => Error(503, "authentication_unavailable");
    private static IResult Conflict() => Error(409, "operation_conflict");
    internal static IResult Error(int status, string code) =>
        Results.Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });
}
