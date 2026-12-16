using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Data.Configurations;

internal static class IdentityConfiguration
{
    public static void Configure(ModelBuilder model)
    {
        model.Entity<ApplicationUser>().Property(user => user.CreatedAtUtc)
            .HasConversion(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));

        model.Entity<IdentityUserClaim<string>>().HasIndex(claim => claim.UserId);
        model.Entity<IdentityUserLogin<string>>().HasIndex(login => login.UserId);

        var revision = model.Entity<Revision>();
        revision.HasOne<ApplicationUser>().WithMany().HasForeignKey(row => row.AuthorId)
            .OnDelete(DeleteBehavior.ClientNoAction);
        revision.HasIndex(row => row.AuthorId);
    }
}
