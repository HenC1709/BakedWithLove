using System.Security.Claims;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed class EditorialIdentityTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("bwl-identity-");
    private readonly ServiceProvider provider;
    private readonly IServiceScope scope;
    private readonly BakedWithLoveDbContext db;

    public EditorialIdentityTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<BakedWithLoveDbContext>(options =>
            SqliteStorage.Configure(options, Path.Combine(directory.FullName, "model.db")));
        services.AddEditorialIdentity();
        provider = services.BuildServiceProvider(validateScopes: true);
        scope = provider.CreateScope();
        db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
    }

    [Fact]
    public void IdentityUsesClaimsWithoutRolesOrImplicitActivation()
    {
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True(manager.SupportsUserClaim);
        Assert.False(manager.SupportsUserRole);
        Assert.Null(db.Model.FindEntityType(typeof(IdentityRole)));
        var user = new ApplicationUser();
        Assert.False(user.IsActive);
        Assert.Equal(DateTimeKind.Utc, user.CreatedAtUtc.Kind);
        Assert.False(string.IsNullOrWhiteSpace(user.Id));
        Assert.Empty(directory.GetFiles());
    }

    [Fact]
    public void AuthorReferencePreservesTextKeysAndProhibitsCascade()
    {
        var revision = db.Model.FindEntityType(typeof(Revision))!;
        var fk = Assert.Single(revision.GetForeignKeys(), key =>
            key.PrincipalEntityType.ClrType == typeof(ApplicationUser));
        var author = Assert.Single(fk.Properties);
        var id = Assert.Single(fk.PrincipalKey.Properties);
        Assert.Equal(nameof(Revision.AuthorId), author.Name);
        Assert.Equal(nameof(ApplicationUser.Id), id.Name);
        Assert.True(fk.IsRequired);
        Assert.Equal(DeleteBehavior.ClientNoAction, fk.DeleteBehavior);
        foreach (var key in new[] { author, id })
        {
            Assert.Equal(typeof(string), key.ClrType);
            Assert.Equal("TEXT", key.GetColumnType());
        }
        Assert.Contains(revision.GetIndexes(), index => index.Properties.SequenceEqual(fk.Properties));
    }

    [Fact]
    public void IndexesSupportUserLookupAndDependentKeysWithoutDuplicatingTokenKey()
    {
        var users = db.Model.FindEntityType(typeof(ApplicationUser))!;
        var indexes = users.GetIndexes().ToDictionary(i => Assert.Single(i.Properties).Name);
        Assert.Equal(2, indexes.Count);
        Assert.True(indexes[nameof(ApplicationUser.NormalizedUserName)].IsUnique);
        Assert.False(indexes[nameof(ApplicationUser.NormalizedEmail)].IsUnique);
        foreach (var type in new[] { typeof(IdentityUserClaim<string>), typeof(IdentityUserLogin<string>) })
        {
            var index = Assert.Single(db.Model.FindEntityType(type)!.GetIndexes());
            Assert.Equal("UserId", Assert.Single(index.Properties).Name);
            Assert.False(index.IsUnique);
        }

        var tokens = db.Model.FindEntityType(typeof(IdentityUserToken<string>))!;
        Assert.Equal(new[] { "UserId", "LoginProvider", "Name" }, tokens.FindPrimaryKey()!.Properties.Select(p => p.Name));
        Assert.Empty(tokens.GetIndexes());
    }

    [Theory]
    [InlineData("edit")]
    [InlineData("publish")]
    [InlineData("availability")]
    public async Task EachPolicyRequiresItsOwnPermissionAndAuthentication(string granted)
    {
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        var claim = new Claim(EditorialIdentity.PermissionClaim, granted);
        var principal = new ClaimsPrincipal(new ClaimsIdentity([claim], "test"));
        foreach (var policy in new[] { "edit", "publish", "availability" })
        {
            var result = await authorization.AuthorizeAsync(principal, null, policy);
            Assert.Equal(granted == policy, result.Succeeded);
        }

        var anonymous = new ClaimsPrincipal(new ClaimsIdentity([claim]));
        var role = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, granted)], "test"));
        Assert.False((await authorization.AuthorizeAsync(anonymous, null, granted)).Succeeded);
        Assert.False((await authorization.AuthorizeAsync(role, null, granted)).Succeeded);
    }

    public void Dispose()
    {
        scope.Dispose();
        provider.Dispose();
        directory.Delete(recursive: true);
    }
}
