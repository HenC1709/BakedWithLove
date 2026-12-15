using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using BakedWithLove.Api.Data.Configurations;

namespace BakedWithLove.Api.Data;

public sealed class BakedWithLoveDbContext(DbContextOptions<BakedWithLoveDbContext> options)
    : DbContext(options)
{
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Las claves compuestas cubren varias FK y SiteState solo admite una fila.
        configurationBuilder.Conventions.Remove(typeof(ForeignKeyIndexConvention));
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        RevisionConfiguration.Configure(modelBuilder);
        CatalogConfiguration.Configure(modelBuilder);
        ScheduleConfiguration.Configure(modelBuilder);
    }
}
