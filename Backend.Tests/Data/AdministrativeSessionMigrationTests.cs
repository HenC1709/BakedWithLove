using BakedWithLove.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Tests.Data;

public sealed partial class IdentityMigrationTests
{
    [Fact]
    public void SessionsUpgradeDownAndReapplyPreserveCatalogIdentityAndGuards()
    {
        Prepare(script: false, up: false);
        var before = OriginalState(up: false);
        var catalog = Contents(Catalog);
        var accounts = Contents(Accounts);
        foreach (var target in new[] { CatalogSchema.Sessions, CatalogSchema.Identity, CatalogSchema.Sessions })
        {
            db.Database.Migrate(target);
            Reopen();
            Verify(true, sessions: target == CatalogSchema.Sessions);
            CheckCatalog(catalog);
            CheckGuards();
            Assert.Equal(accounts, Contents(Accounts));
            if (target == CatalogSchema.Identity)
            {
                Assert.Equal(before, OriginalState(up: false));
                continue;
            }

            Assert.Empty(db.Set<AdministrativeSession>());
            db.Add(new AdministrativeSession
            {
                Id = new string('a', 64),
                UserId = "test-1",
                CreatedAtUtc = 100,
                ExpiresAtUtc = 200,
                RevokedAtUtc = 101
            });
            db.SaveChanges();
            Reopen();
            var saved = Assert.Single(db.Set<AdministrativeSession>());
            Assert.Equal(101L, saved.RevokedAtUtc);
            Assert.Equal("test-1", saved.UserId);
        }
    }

    [Fact]
    public void SessionsEnforceIdentifiersOwnershipLifetimeAndCascade()
    {
        db.Database.Migrate();
        ImportVerifiedAuthors();
        const string insert = "INSERT INTO AdministrativeSessions(Id,UserId,CreatedAtUtc,ExpiresAtUtc,RevokedAtUtc) VALUES";
        var id = new string('a', 64);
        Reject($"{insert}(NULL,'test-1',1,2,NULL)", 1299);
        Reject($"{insert}('short','test-1',1,2,NULL)", 275);
        Reject($"{insert}('{new string('z', 64)}','test-1',1,2,NULL)", 275);
        Reject($"{insert}('{id}',NULL,1,2,NULL)", 1299);
        Reject($"{insert}('{id}','missing',1,2,NULL)", 787);
        Reject($"{insert}('{id}','test-1',1,1,NULL)", 275);
        Reject($"{insert}('{id}','test-1',1,'later',NULL)", 275);
        Reject($"{insert}('{id}','test-1',1,2,0)", 275);
        Reject($"{insert}('{id}','test-1',1,2,1.5)", 275);
        Run($"{insert}('{id}','test-1',1,2,NULL),('{new string('b', 64)}','test-2',1,2,1)");
        Reject($"{insert}('{id}','test-2',1,3,NULL)", 1555);
        Run("DELETE FROM AspNetUsers WHERE Id='test-1'");
        Assert.Equal("test-2", Assert.Single(db.Set<AdministrativeSession>()).UserId);
        Verify(true, sessions: true, commercial: true);
    }
}
