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

        var sessions = model.Entity<AdministrativeSession>();
        sessions.ToTable("AdministrativeSessions", table =>
        {
            table.HasCheckConstraint("CK_Sessions_Id",
                "typeof(Id) = 'text' AND length(Id) = 64 AND length(CAST(Id AS BLOB)) = 64 AND Id NOT GLOB '*[^0-9a-f]*'");
            table.HasCheckConstraint("CK_Sessions_Lifetime",
                "typeof(CreatedAtUtc) = 'integer' AND typeof(ExpiresAtUtc) = 'integer' AND ExpiresAtUtc > CreatedAtUtc");
            table.HasCheckConstraint("CK_Sessions_Revocation",
                "RevokedAtUtc IS NULL OR (typeof(RevokedAtUtc) = 'integer' AND RevokedAtUtc >= CreatedAtUtc)");
        });
        sessions.HasKey(session => session.Id);
        sessions.HasOne<ApplicationUser>().WithMany().HasForeignKey(session => session.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        sessions.HasIndex(session => session.UserId);
        sessions.HasIndex(session => session.ExpiresAtUtc);

        var revision = model.Entity<Revision>();
        revision.HasOne<ApplicationUser>().WithMany().HasForeignKey(row => row.AuthorId)
            .OnDelete(DeleteBehavior.ClientNoAction);
        revision.HasIndex(row => row.AuthorId);
    }
}
