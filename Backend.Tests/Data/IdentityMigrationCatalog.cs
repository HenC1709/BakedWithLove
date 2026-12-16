using BakedWithLove.Api.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Tests.Data;

public sealed partial class IdentityMigrationTests
{
    private const string Published = "00000000-0000-0000-0000-000000000002";
    private const string Draft = "00000000-0000-0000-0000-000000000003";
    private const string PhotoBytes = "R0lGODlhAQABAIAAAAAAAP///ywAAAAAAQABAAACAUwAOw==";
    private string PhotoPath => Path.Combine(directory.FullName, "sample.gif");

    private void SeedHistory()
    {
        db.Database.Migrate(CatalogSchema.Initial);
        File.WriteAllBytes(PhotoPath, Convert.FromBase64String(PhotoBytes));
        Run($"""
            INSERT INTO Photos VALUES ('00000000-0000-0000-0000-000000000004','sample.gif','gif',1,1,{new FileInfo(PhotoPath).Length},1);
            INSERT INTO Products VALUES ('00000000-0000-0000-0000-000000000005');
            INSERT INTO Availabilities SELECT Id,'SoldOut',9 FROM Products;
            """);
        for (var i = 1; i <= 3; i++)
        {
            var id = $"00000000-0000-0000-0000-{i:D12}";
            Run($"""
                INSERT INTO Revisions(Id,BaseRevisionId,RestoredFromId,AuthorId,CreatedAtUtc,DraftVersion,MiddayStarts,AfternoonStarts)
                VALUES ('{id}', (SELECT PublishedRevisionId FROM SiteState),
                  (SELECT Id FROM Revisions WHERE {i}=3 ORDER BY Id LIMIT 1),
                  'test-{(i == 2 ? 2 : 1)}','2026-01-0{i} 09:00:00',{i + 4},690,900);
                INSERT INTO ProductEntries(RevisionId,ProductId,Name,Description,Category,PriceCop,Position,Visibility,PhotoId,Alt)
                SELECT '{id}',p.Id,'Test','Test','Drinks',{i},0,'Included',f.Id,'Test' FROM Products p, Photos f;
                INSERT INTO ProductSlots SELECT '{id}',p.Id,s.Code FROM Products p, Slots s;
                INSERT INTO WeeklyDays(RevisionId,Weekday,Opens,Closes)
                SELECT '{id}',value,480,1140 FROM json_each('[0,1,2,3,4,5,6]');
                INSERT INTO SpecialDays(RevisionId,LocalDate,Closed) VALUES ('{id}','2026-12-25',1);
                """);
            if (i < 3)
                Run($"""
                    UPDATE Revisions SET PublishedAtUtc='2026-01-0{i} 11:00:00' WHERE Id='{id}';
                    UPDATE SiteState SET PublishedRevisionId='{id}';
                    """);
        }
        Run($"UPDATE SiteState SET DraftRevisionId='{Draft}', Sequence=42");
        Verify(false);
    }

    private void ImportVerifiedAuthors()
    {
        // Solo en pruebas, entre la creación de AspNetUsers y el control de autoría de B2.
        Run("""
            INSERT INTO AspNetUsers(Id,IsActive,CreatedAtUtc,EmailConfirmed,PhoneNumberConfirmed,
                TwoFactorEnabled,LockoutEnabled,AccessFailedCount)
            VALUES ('test-1',0,'2025-01-01',0,0,0,0,0),('test-2',0,'2025-01-01',0,0,0,0,0);
            """);
    }

    private void CheckCatalog(string[] expected)
    {
        Assert.Equal(expected, Contents(Catalog));
        Assert.Equal(PhotoBytes, Convert.ToBase64String(File.ReadAllBytes(PhotoPath)));
        Assert.Equal(42L, Scalar("SELECT Sequence FROM SiteState"));
        Assert.Equal(Published, Scalar("SELECT PublishedRevisionId FROM SiteState"));
        Assert.Equal(Draft, Scalar("SELECT Id FROM Revisions WHERE DraftKey=1"));
        Assert.Equal(2L, Scalar("SELECT count(*) FROM Revisions WHERE DraftKey IS NULL"));
        var published = db.ReadPublished(Guid.Parse(Published));
        var draft = db.ReadDraft(Guid.Parse(Draft));
        Assert.Equal(6, published.DraftVersion);
        Assert.Equal(7, draft.DraftVersion);
        Assert.Equal(published.Id, draft.BaseRevisionId);
        Assert.NotNull(published.BaseRevisionId);
        Assert.Equal(published.BaseRevisionId, draft.RestoredFromId);
        Assert.Equal(3, Assert.Single(published.Entries).Product.Slots.Count);
        var schedule = db.ReadSchedule(published.Id);
        Assert.Equal(7, schedule.WeeklyHours.Count);
        Assert.True(Assert.Single(schedule.SpecialDays).Closed);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnknownAuthorRollsBackBeforeCatalogChanges(bool script)
    {
        SeedHistory();
        var before = OriginalState(true);
        var error = Assert.Throws<SqliteException>(() => Apply(script, true));
        Assert.Contains("unknown_author", error.Message);
        VerifyRecovery(true, before);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VerifiedAuthorsAndAllCatalogRowsSurviveBothDirections(bool script)
    {
        SeedHistory();
        var before = Contents(Catalog);
        foreach (var up in new[] { true, false, true })
        {
            Apply(script, up, reconcile: up);
            Verify(up);
            Reopen();
            Verify(up);
            CheckCatalog(before);
            CheckGuards();
            if (up)
            {
                CheckIdentityPlans();
                Assert.Equal(2L, Scalar("SELECT count(*) FROM AspNetUsers WHERE IsActive=0"));
                Reject("DELETE FROM AspNetUsers WHERE Id='test-2'", 787);
                Reject($"UPDATE Revisions SET AuthorId='unknown' WHERE Id='{Draft}'", 787);
                Reject("UPDATE AspNetUsers SET NormalizedUserName='SAME'", 2067);
            }
            CheckCatalog(before);
        }
    }
}
