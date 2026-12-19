using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace BakedWithLove.Api.Features.Authentication;

internal sealed class EditorialPassword : IPasswordValidator<ApplicationUser>
{
    internal const int Minimum = 15;
    private const int Maximum = 128;

    internal static bool ValidLength(string password)
    {
        var count = 0;
        foreach (var _ in password.EnumerateRunes())
            if (++count > Maximum)
                return false;
        return count >= Minimum;
    }

    public Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user, string? password) =>
        Task.FromResult(password != null && ValidLength(password)
            ? IdentityResult.Success
            : IdentityResult.Failed(new IdentityError
            {
                Code = "password_length",
                Description = "La contraseña debe tener entre 15 y 128 caracteres."
            }));
}

// Mismo formato y coste que Identity. El hash de relleno solo existe en memoria.
internal sealed class SyntheticPassword(IOptions<PasswordHasherOptions> options)
{
    private readonly ApplicationUser placeholder = new();
    private readonly string hash = new PasswordHasher<ApplicationUser>(options)
        .HashPassword(new ApplicationUser(), Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));

    internal void Verify(IPasswordHasher<ApplicationUser> hasher, string password) =>
        hasher.VerifyHashedPassword(placeholder, hash, password);
}
