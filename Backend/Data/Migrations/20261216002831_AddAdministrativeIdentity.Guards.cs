namespace BakedWithLove.Api.Data.Migrations
{
    public partial class AddAdministrativeIdentity
    {
        private static System.Collections.Generic.IEnumerable<(string Name, string Sql)> CatalogGuards()
        {
            yield return Guard("SiteState", "DELETE", "1");
            yield return Guard("SiteState", "INSERT", "EXISTS (SELECT 1 FROM SiteState)");
            yield return Guard("SiteState", "UPDATE", """
                NEW.Sequence < OLD.Sequence
                OR EXISTS (SELECT 1 FROM Revisions WHERE Id = NEW.PublishedRevisionId AND PublishedAtUtc IS NULL)
                OR EXISTS (SELECT 1 FROM Revisions WHERE Id = NEW.DraftRevisionId AND PublishedAtUtc IS NOT NULL)
                """);

            yield return Guard("Revisions", "UPDATE", """
                OLD.PublishedAtUtc IS NOT NULL OR NEW.Id <> OLD.Id
                OR (NEW.PublishedAtUtc IS NOT NULL AND EXISTS (SELECT 1 FROM SiteState WHERE DraftRevisionId = OLD.Id))
                """);
            yield return Guard("Revisions", "DELETE", "OLD.PublishedAtUtc IS NOT NULL");
            yield return Guard("Revisions", "INSERT", "EXISTS (SELECT 1 FROM Revisions WHERE Id = NEW.Id)");

            foreach (var table in new[] { "ProductEntries", "ProductSlots", "WeeklyDays", "SpecialDays" })
            {
                const string wasPublished = "EXISTS (SELECT 1 FROM Revisions WHERE Id = OLD.RevisionId AND PublishedAtUtc IS NOT NULL)";
                const string isPublished = "EXISTS (SELECT 1 FROM Revisions WHERE Id = NEW.RevisionId AND PublishedAtUtc IS NOT NULL)";
                yield return Guard(table, "INSERT", isPublished);
                yield return Guard(table, "UPDATE", wasPublished + " OR " + isPublished);
                yield return Guard(table, "DELETE", wasPublished);
            }

            const string referenced = """
                EXISTS (SELECT 1 FROM ProductEntries e JOIN Revisions r ON r.Id = e.RevisionId
                        WHERE e.PhotoId = OLD.Id AND r.PublishedAtUtc IS NOT NULL)
                """;
            yield return Guard("Photos", "UPDATE", "NEW.Id <> OLD.Id OR " + referenced);
            yield return Guard("Photos", "INSERT", referenced.Replace("OLD.Id", "NEW.Id"));
        }

        private static (string Name, string Sql) Guard(string table, string action, string condition) =>
            ($"guard_{table}_{action}", $"""
            CREATE TRIGGER guard_{table}_{action} BEFORE {action} ON {table}
            WHEN {condition}
            BEGIN
                SELECT RAISE(ABORT, 'protected {table}');
            END;
            """);
    }
}
