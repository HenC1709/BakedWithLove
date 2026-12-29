using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Tests.Data;

public sealed partial class IdentityMigrationTests
{
    private static string InsertOperation(string author, string key, int status = 201, string body = "'{}'") =>
        $"""
        INSERT INTO Operations(AuthorId,OperationId,Kind,NormalizationVersion,Fingerprint,StatusCode,
            ResultJson,ConfirmedAtUtc,ExpiresAtUtc)
        VALUES ('{author}','{key}','synthetic',1,zeroblob(32),{status},{body},100,604900)
        """;

    [Fact]
    public void CommercialResultRequiresSuccessfulStatusMatchingBodyHashAndLifetime()
    {
        db.Database.Migrate();
        ImportVerifiedAuthors();
        Reject(InsertOperation("unknown", Key), 787);
        Reject(InsertOperation("test-1", Guid.Empty.ToString()), 275);
        Reject(InsertOperation("test-1", Key.ToLowerInvariant()), 275);
        Reject(InsertOperation("test-1", Key, 204), 275);
        Reject(InsertOperation("test-1", Key, 201, "NULL"), 275);
        Run(InsertOperation("test-1", Key, 200));
        foreach (var assignment in new[]
        {
            "StatusCode=NULL", "StatusCode=409", "StatusCode=503", "Kind=' '", "Kind=NULL",
            "NormalizationVersion=0", "NormalizationVersion=NULL", "Fingerprint=zeroblob(31)",
            "Fingerprint=zeroblob(33)", "Fingerprint=NULL", "Fingerprint=hex(zeroblob(16))",
            "ResultJson='{'", "ResultJson='null'", "ResultJson='[]'", "ConfirmedAtUtc=NULL",
            "ExpiresAtUtc=604899", "ExpiresAtUtc=604901", "ClearedAtUtc=604900"
        })
            Reject($"UPDATE Operations SET {assignment}", 275);
        Run(InsertOperation("test-2", Key, 204, "NULL"));
        Reject(InsertOperation("test-2", Key), 1555);
        Reject("DELETE FROM AspNetUsers WHERE Id='test-1'", 787);
        Assert.Equal(2L, Scalar("SELECT count(*) FROM Operations"));
        Verify(true, sessions: true, commercial: true);
    }

    [Fact]
    public void CommercialExpiredMarkerRetainsKeyAndBatchWithoutResponse()
    {
        PrepareThird();
        db.Database.Migrate();
        SeedCommercialHistory();
        var history = Contents("StockBatches", "StockChanges");
        const string clear = """
            UPDATE Operations SET Kind=NULL,NormalizationVersion=NULL,Fingerprint=NULL,
                StatusCode=NULL,ResultJson=NULL,ConfirmedAtUtc=NULL,ClearedAtUtc=
            """;
        Reject(clear + "604899", 275);
        Run(clear + "604900");
        Reopen();
        Reject(InsertOperation("test-1", Key), 1555);
        Reject("UPDATE Operations SET ResultJson='{}'", 275);
        Reject("UPDATE Operations SET Fingerprint=zeroblob(32)", 275);
        Reject("UPDATE Operations SET StatusCode=204", 275);
        Reject("DELETE FROM Operations", 787);
        Assert.Equal(1L, Scalar("SELECT count(*) FROM Operations WHERE ClearedAtUtc=ExpiresAtUtc AND ResultJson IS NULL"));
        Assert.Equal(history, Contents("StockBatches", "StockChanges"));
        Verify(true, sessions: true, commercial: true);
    }

    [Fact]
    public void CommercialBatchesProtectOwnershipReferencesVersionsAndSingleUndo()
    {
        PrepareThird();
        db.Database.Migrate();
        SeedCommercialHistory();
        const string undo = "ABCDEF03-0000-0000-0000-000000000003";
        const string third = "ABCDEF04-0000-0000-0000-000000000004";
        static string InsertBatch(string id, string operation, int sequence, string reverses) =>
            $"""
            INSERT INTO StockBatches(Id,AuthorId,OperationId,RevisionId,Sequence,CreatedAtUtc,ReversesBatchId)
            VALUES ('{id}','test-1','{operation}','{Published}',{sequence},101,'{reverses}')
            """;
        Reject(InsertBatch(undo, Key, 43, Batch), 2067);
        Reject("UPDATE StockBatches SET AuthorId='test-2'", 787);
        Reject($"UPDATE StockBatches SET RevisionId='{undo}'", 787);
        Reject("UPDATE StockBatches SET Sequence=0", 275);
        Reject("UPDATE StockBatches SET CreatedAtUtc=-1", 275);
        Run(InsertOperation("test-1", undo));
        Run(InsertOperation("test-1", third));
        Reject(InsertBatch(undo, undo, 43, undo), 275);
        Reject(InsertBatch(undo, undo, 43, third), 787);
        Reject(InsertBatch(undo, undo, 42, Batch), 2067);
        Run(InsertBatch(undo, undo, 43, Batch));
        Reject(InsertBatch(third, third, 44, Batch), 2067);
        Reject("UPDATE StockChanges SET ResultingVersion=0", 275);
        Reject("UPDATE StockChanges SET PreviousStatus='Unknown'", 275);
        Reject("UPDATE StockChanges SET NewStatus='Unknown'", 275);
        Reject($"UPDATE StockChanges SET ProductId='{third}'", 787);
        Reject($"UPDATE StockChanges SET BatchId='{third}'", 787);
        Reject($"INSERT INTO StockChanges VALUES('{Batch}','{ProductKey}','SoldOut','Available',10)", 1555);
        Reject($"INSERT INTO StockChanges VALUES('{undo}','{ProductKey}','SoldOut','Available',9)", 2067);
        Run($"INSERT INTO StockChanges VALUES('{undo}','{ProductKey}','SoldOut','Available',10)");
        Reject($"DELETE FROM StockBatches WHERE Id='{Batch}'", 787);
        Reject($"DELETE FROM StockBatches WHERE Id='{undo}'", 787);
        // El producto publicado ya tiene restricciones RESTRICT. Aislar la FK de StockChanges.
        Run($"INSERT INTO Products(Id) VALUES ('{third}')");
        Run($"INSERT INTO StockChanges VALUES('{Batch}','{third}','Available','SoldOut',1)");
        Reject($"DELETE FROM Products WHERE Id='{third}'", 787);
        Reject("DELETE FROM Operations", 787);
        Verify(true, sessions: true, commercial: true);
        db.Database.Migrate(CatalogSchema.Sessions);
        Reopen();
        Verify(true, sessions: true);
    }
}
