using BakedWithLove.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BakedWithLove.Api.Data;

public static class PublicSequence
{
    /// <summary>El llamador guarda los cambios antes del incremento y confirma ambos en la misma transacción.</summary>
    public static long IncrementPublicSequence(this BakedWithLoveDbContext db)
    {
        var transaction = db.Database.CurrentTransaction
            ?? throw new InvalidOperationException("Se requiere una transacción explícita.");
        var state = db.ChangeTracker.Entries<SiteState>().SingleOrDefault();
        state?.DetectChanges();
        if (state is not null && state.State != EntityState.Unchanged)
            throw new InvalidOperationException("Guarde primero los cambios de SiteState.");

        using var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = transaction.GetDbTransaction();
        command.CommandText = """
            UPDATE SiteState SET Sequence = Sequence + 1
            WHERE Id = 1 AND Sequence < 9223372036854775807
            RETURNING Sequence;
            """;
        if (command.ExecuteScalar() is not long next)
            throw new InvalidOperationException("No se pudo incrementar la secuencia pública.");

        state?.Reload();
        return next;
    }
}
