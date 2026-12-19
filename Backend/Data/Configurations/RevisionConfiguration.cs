using BakedWithLove.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Data.Configurations;

internal static class RevisionConfiguration
{
    public static void Configure(ModelBuilder model)
    {
        var state = model.Entity<SiteState>();
        state.ToTable("SiteState", table =>
        {
            table.HasCheckConstraint("CK_State_One", "Id = 1");
            table.HasCheckConstraint("CK_State_Sequence", "typeof(Sequence) = 'integer' AND Sequence >= 0");
            table.HasCheckConstraint("CK_State_Distinct", "PublishedRevisionId <> DraftRevisionId");
        });
        state.HasKey(x => x.Id);
        state.Property(x => x.Id).ValueGeneratedNever();
        state.Property(x => x.Sequence).IsConcurrencyToken();
        // EF no debe poner a null los punteros cargados para permitir un borrado.
        state.HasOne<Revision>().WithMany().HasForeignKey(x => x.PublishedRevisionId).OnDelete(DeleteBehavior.ClientNoAction);
        state.HasOne<Revision>().WithMany().HasForeignKey(x => x.DraftRevisionId).OnDelete(DeleteBehavior.ClientNoAction);
        state.HasData(new SiteState());

        var revision = model.Entity<Revision>();
        revision.ToTable("Revisions", table =>
        {
            table.HasCheckConstraint("CK_Revision_Version", "typeof(DraftVersion) = 'integer' AND DraftVersion >= 0");
            table.HasCheckConstraint("CK_Revision_Author", "length(trim(AuthorId)) > 0");
            table.HasCheckConstraint("CK_Revision_Date", "PublishedAtUtc >= CreatedAtUtc");
            table.HasCheckConstraint("CK_Revision_Cuts",
                "typeof(MiddayStarts) = 'integer' AND typeof(AfternoonStarts) = 'integer' AND " +
                "MiddayStarts >= 0 AND MiddayStarts < AfternoonStarts AND AfternoonStarts < 1440");
            table.HasCheckConstraint("CK_Revision_Source", "Id <> BaseRevisionId AND Id <> RestoredFromId");
        });
        revision.HasKey(x => x.Id);
        revision.Property(x => x.Id).ValueGeneratedNever();
        revision.Property(x => x.DraftVersion).IsConcurrencyToken();
        // SQLite conserva el instante escrito, pero no la marca DateTimeKind.
        revision.Property(x => x.CreatedAtUtc).HasConversion(
            value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
        revision.Property(x => x.PublishedAtUtc).IsConcurrencyToken().HasConversion<DateTime?>(
            value => value, value => value.HasValue ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc) : null);
        revision.HasOne<Revision>().WithMany().HasForeignKey(x => x.BaseRevisionId).OnDelete(DeleteBehavior.ClientNoAction);
        revision.HasOne<Revision>().WithMany().HasForeignKey(x => x.RestoredFromId).OnDelete(DeleteBehavior.ClientNoAction);
        revision.HasIndex(x => x.BaseRevisionId);
        revision.HasIndex(x => x.RestoredFromId);
        revision.HasIndex(x => x.PublishedAtUtc).HasFilter("PublishedAtUtc IS NOT NULL");
        // Un índice único sobre NULL admite múltiples filas en SQLite. Se indexa una constante calculada.
        revision.Property<int?>("DraftKey").HasComputedColumnSql("CASE WHEN PublishedAtUtc IS NULL THEN 1 END");
        revision.HasIndex("DraftKey").IsUnique().HasFilter("DraftKey IS NOT NULL");
    }
}
