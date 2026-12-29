using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Authentication;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Publishing;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Features.Operations;

internal sealed partial class OperationJournal
{
    internal Task<IResult> ReadPublicationsAsync(HttpContext context) =>
        ReadSnapshotAsync(context, EditorialIdentity.Publish, async (db, state, token) =>
        {
            var items = await db.Set<Revision>().AsNoTracking()
                .Where(r => r.PublishedAtUtc != null && r.Id != state.PublishedRevisionId)
                .OrderByDescending(r => r.PublishedAtUtc).ThenBy(r => r.Id)
                .Select(r => new { revisionId = r.Id, publishedAt = r.PublishedAtUtc, authorId = r.AuthorId })
                .ToArrayAsync(token);
            return Results.Ok(new { items });
        });

    internal Task<IResult> ReadAvailabilityAsync(HttpContext context) =>
        ReadSnapshotAsync(context, EditorialIdentity.Availability, async (db, state, token) =>
        {
            var (revision, _, stock) = await db.ReadPublishedSnapshotAsync(state, token);
            var items = revision.VisibleProducts().Select(product =>
            {
                var current = stock[product.ProductId];
                return new
                {
                    productId = product.ProductId,
                    name = product.Name,
                    availability = current.Status switch
                    {
                        StockStatus.Available => "available",
                        StockStatus.SoldOut => "soldOut",
                        _ => throw new InvalidOperationException("Disponibilidad desconocida.")
                    },
                    stockVersion = current.StockVersion
                };
            }).ToArray();
            return Results.Ok(new { revisionId = revision.Id, sequence = state.Sequence, items });
        });

    internal Task<IResult> ReadDraftAsync(HttpContext context, bool preview = false) =>
        ReadSnapshotAsync(context, EditorialIdentity.Edit, async (db, state, token) =>
        {
            if (state.DraftRevisionId is not Guid id) return Error(404, "not_found");
            if (id == Guid.Empty || id == state.PublishedRevisionId) return Unavailable();
            var row = await db.Set<Revision>().AsNoTracking().SingleAsync(r => r.Id == id, token);
            if (row.PublishedAtUtc != null) return Unavailable();
            var draft = DraftDto.From(await SnapshotAsync(db, row, token));
            DraftDto? baseline = null;
            if (preview && row.BaseRevisionId is Guid baseId)
            {
                var source = await db.Set<Revision>().AsNoTracking().SingleAsync(r => r.Id == baseId, token);
                if (source.PublishedAtUtc == null) return Unavailable();
                baseline = DraftDto.From(await SnapshotAsync(db, source, token));
            }
            return preview ? Results.Ok(draft.Preview(baseline)) : Results.Ok(draft);
        });

    private async Task<IResult> ReadSnapshotAsync(HttpContext context, string permission,
        Func<BakedWithLoveDbContext, SiteState, CancellationToken, Task<IResult>> read)
    {
        var token = context.RequestAborted;
        var ticket = await context.AuthenticateAsync(EditorialAuthentication.Scheme);
        var options = cookies.Get(EditorialAuthentication.Scheme);
        if (!ticket.Succeeded || ticket.Principal is not { } principal || ticket.Properties?.ExpiresUtc is not { } expiry)
            return Error(401, "unauthenticated");

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var validator = scope.ServiceProvider.GetRequiredService<EditorialSessionValidator>();
        var readingPublication = false;
        try
        {
            // La validación y todas las consultas ven la misma instantánea WAL sin reservar la escritura.
            var connection = (SqliteConnection)db.Database.GetDbConnection();
            connection.ConnectionString = new SqliteConnectionStringBuilder(connection.ConnectionString)
            {
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();
            await db.Database.OpenConnectionAsync(token);
            await using var transaction = connection.BeginTransaction(deferred: true);
            await using var enlisted = await db.Database.UseTransactionAsync(transaction, token);
            if (!await validator.IsCurrentAsync(principal, expiry, options.TimeProvider!, token))
                return RejectSession(context, options);
            if (!principal.HasClaim(EditorialIdentity.PermissionClaim, permission))
                return Error(403, "forbidden");

            readingPublication = permission == EditorialIdentity.Availability;
            var state = await db.Set<SiteState>().AsNoTracking().SingleAsync(s => s.Id == 1, token);
            var result = await read(db, state, token);
            if (expiry <= options.TimeProvider!.GetUtcNow()) return RejectSession(context, options);
            return result;
        }
        catch (Exception error) when (error is SqliteException or IOException or UnauthorizedAccessException
            or TimeoutException or InvalidOperationException or ArgumentException or FormatException or OverflowException
            or InvalidCastException)
        {
            return readingPublication ? Error(503, "publication_unavailable") : Unavailable();
        }
    }
}
