using BakedWithLove.Api.Data;
using Microsoft.AspNetCore.Identity;

namespace BakedWithLove.Api.Features.Authentication;

public static class EditorialIdentity
{
    public const string PermissionClaim = "bwl:permission";
    public const string Edit = "edit";
    public const string Publish = "publish";
    public const string Availability = "availability";

    internal static bool IsPermission(string value) => value is Edit or Publish or Availability;

    public static void AddEditorialIdentity(this IServiceCollection services)
    {
        services.AddScoped<EditorialSessionValidator>();
        services.AddSingleton<EditorialSecurityChanges>();
        services.AddIdentityCore<ApplicationUser>()
            .AddEntityFrameworkStores<BakedWithLoveDbContext>()
            .AddSignInManager();

        var policies = services.AddAuthorizationBuilder();
        foreach (var permission in new[] { Edit, Publish, Availability })
        {
            policies.AddPolicy(permission, policy => policy
                .RequireAuthenticatedUser()
                .RequireClaim(PermissionClaim, permission));
        }
    }
}
