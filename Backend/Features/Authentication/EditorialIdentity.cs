using BakedWithLove.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection.Extensions;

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
        services.AddSingleton<AdministrativeRecovery>();
        services.AddScoped<RecoveryTokenProvider>();
        services.AddScoped<EditorialLogin>();
        services.AddLogging(logging => logging.AddFilter("Microsoft.AspNetCore.Identity", LogLevel.Warning));
        services.AddSingleton<SyntheticPassword>();
        services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.Password.RequiredLength = EditorialPassword.Minimum;
            options.Password.RequireDigit = false;
            options.Password.RequireLowercase = false;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
            options.Password.RequiredUniqueChars = 0;
            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            options.Tokens.PasswordResetTokenProvider = RecoveryTokenProvider.Name;
            options.Tokens.ProviderMap[RecoveryTokenProvider.Name] = new TokenProviderDescriptor(typeof(RecoveryTokenProvider));
        })
            .AddEntityFrameworkStores<BakedWithLoveDbContext>()
            .AddSignInManager();
        services.Replace(ServiceDescriptor.Scoped<IPasswordValidator<ApplicationUser>, EditorialPassword>());

        var policies = services.AddAuthorizationBuilder();
        foreach (var permission in new[] { Edit, Publish, Availability })
        {
            policies.AddPolicy(permission, policy => policy
                .RequireAuthenticatedUser()
                .RequireClaim(PermissionClaim, permission));
        }
    }
}
