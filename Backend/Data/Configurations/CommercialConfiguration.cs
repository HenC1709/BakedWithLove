using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Data.Configurations;

internal static class CommercialConfiguration
{
    public static void Configure(ModelBuilder model)
    {
        var operation = model.Entity<Operation>();
        operation.ToTable("Operations", table =>
        {
            table.HasCheckConstraint("CK_Operations_Id", ValidGuid("OperationId"));
            table.HasCheckConstraint("CK_Operations_Author", "length(trim(AuthorId)) > 0");
            table.HasCheckConstraint("CK_Operations_Expiry",
                "typeof(ExpiresAtUtc) = 'integer' AND ExpiresAtUtc BETWEEN 604800 AND 253402300799");
            // Dos formas completas. Evitar que el NULL lógico de SQLite admita resultados parciales.
            table.HasCheckConstraint("CK_Operations_Result", """
                (ClearedAtUtc IS NULL
                 AND typeof(ConfirmedAtUtc) = 'integer' AND ConfirmedAtUtc = ExpiresAtUtc - 604800
                 AND typeof(Kind) = 'text' AND length(trim(Kind)) > 0
                 AND typeof(NormalizationVersion) = 'integer' AND NormalizationVersion BETWEEN 1 AND 2147483647
                 AND typeof(Fingerprint) = 'blob' AND length(Fingerprint) = 32
                 AND typeof(StatusCode) = 'integer'
                 AND ((StatusCode = 204 AND ResultJson IS NULL)
                      OR (StatusCode IN (200,201) AND typeof(ResultJson) = 'text'
                          AND CASE WHEN json_valid(ResultJson) THEN json_type(ResultJson) = 'object' ELSE 0 END)))
                OR
                (typeof(ClearedAtUtc) = 'integer' AND ClearedAtUtc BETWEEN ExpiresAtUtc AND 253402300799
                 AND ConfirmedAtUtc IS NULL AND Kind IS NULL AND NormalizationVersion IS NULL
                 AND Fingerprint IS NULL AND StatusCode IS NULL AND ResultJson IS NULL)
                """);
        });
        operation.HasKey(o => new { o.AuthorId, o.OperationId });
        operation.HasOne<ApplicationUser>().WithMany().HasForeignKey(o => o.AuthorId)
            .OnDelete(DeleteBehavior.ClientNoAction);
        operation.HasIndex(o => o.ExpiresAtUtc).HasFilter("ClearedAtUtc IS NULL");

        var batch = model.Entity<StockBatch>();
        batch.ToTable("StockBatches", table =>
        {
            table.HasCheckConstraint("CK_StockBatches_Id", ValidGuid("Id"));
            table.HasCheckConstraint("CK_StockBatches_Sequence", "typeof(Sequence) = 'integer' AND Sequence > 0");
            table.HasCheckConstraint("CK_StockBatches_Date",
                "typeof(CreatedAtUtc) = 'integer' AND CreatedAtUtc BETWEEN 0 AND 253402300799");
            table.HasCheckConstraint("CK_StockBatches_Reversal", "ReversesBatchId IS NULL OR Id <> ReversesBatchId");
        });
        batch.HasKey(b => b.Id);
        batch.Property(b => b.Id).ValueGeneratedNever();
        batch.HasOne<Operation>().WithMany().HasForeignKey(b => new { b.AuthorId, b.OperationId })
            .OnDelete(DeleteBehavior.ClientNoAction);
        batch.HasOne<Revision>().WithMany().HasForeignKey(b => b.RevisionId).OnDelete(DeleteBehavior.ClientNoAction);
        batch.HasOne<StockBatch>().WithMany().HasForeignKey(b => b.ReversesBatchId).OnDelete(DeleteBehavior.ClientNoAction);
        batch.HasIndex(b => new { b.AuthorId, b.OperationId }).IsUnique();
        batch.HasIndex(b => new { b.AuthorId, b.CreatedAtUtc });
        batch.HasIndex(b => b.RevisionId);
        batch.HasIndex(b => b.Sequence).IsUnique();
        batch.HasIndex(b => b.ReversesBatchId).IsUnique().HasFilter("ReversesBatchId IS NOT NULL");

        var change = model.Entity<StockChange>();
        change.ToTable("StockChanges", table =>
        {
            table.HasCheckConstraint("CK_StockChanges_States",
                "PreviousStatus IN ('Available','SoldOut') AND NewStatus IN ('Available','SoldOut')");
            table.HasCheckConstraint("CK_StockChanges_Version",
                "typeof(ResultingVersion) = 'integer' AND ResultingVersion > 0");
        });
        change.HasKey(c => new { c.BatchId, c.ProductId });
        change.Property(c => c.PreviousStatus).HasConversion<string>();
        change.Property(c => c.NewStatus).HasConversion<string>();
        change.HasOne<StockBatch>().WithMany().HasForeignKey(c => c.BatchId).OnDelete(DeleteBehavior.ClientNoAction);
        change.HasOne<Product>().WithMany().HasForeignKey(c => c.ProductId).OnDelete(DeleteBehavior.ClientNoAction);
        change.HasIndex(c => new { c.ProductId, c.ResultingVersion }).IsUnique();
    }

    // El proveedor escribe Guid en formato D mayúsculo. Una variante textual no debe duplicar la clave.
    private static string ValidGuid(string column) => $"""
        length(CAST({column} AS BLOB)) = 36 AND length(replace({column}, '-', '')) = 32
        AND {column} GLOB '????????-????-????-????-????????????'
        AND {column} NOT GLOB '*[^0-9A-F-]*' AND {column} <> '00000000-0000-0000-0000-000000000000'
        """;
}
