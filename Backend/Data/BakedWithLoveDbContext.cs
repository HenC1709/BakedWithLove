using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using BakedWithLove.Api.Data.Configurations;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace BakedWithLove.Api.Data;

public sealed class BakedWithLoveDbContext(DbContextOptions<BakedWithLoveDbContext> options)
    : IdentityUserContext<ApplicationUser>(options)
{
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Las claves compuestas cubren varias FK y SiteState solo admite una fila.
        configurationBuilder.Conventions.Remove(typeof(ForeignKeyIndexConvention));
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        IdentityConfiguration.Configure(modelBuilder);
        RevisionConfiguration.Configure(modelBuilder);
        CatalogConfiguration.Configure(modelBuilder);
        ScheduleConfiguration.Configure(modelBuilder);
        CommercialConfiguration.Configure(modelBuilder);
    }
}
