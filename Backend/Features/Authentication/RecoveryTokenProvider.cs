using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace BakedWithLove.Api.Features.Authentication;

// Solo la operación privada prepara este proveedor en su propio ámbito de Identity.
internal sealed class RecoveryTokenProvider : IUserTwoFactorTokenProvider<ApplicationUser>
{
    internal const string Name = "BakedWithLove.Recovery.v1";
    internal const string Purpose = UserManager<ApplicationUser>.ResetPasswordTokenPurpose;
    internal ApplicationUser? Owner { private get; set; }
    internal byte[]? Fingerprint { get; set; }
    internal bool? Matched { get; private set; }

    public Task<bool> CanGenerateTwoFactorTokenAsync(UserManager<ApplicationUser> manager, ApplicationUser user) =>
        Task.FromResult(false);

    public Task<string> GenerateAsync(string purpose, UserManager<ApplicationUser> manager, ApplicationUser user)
    {
        if (purpose != Purpose || !ReferenceEquals(Owner, user) || Fingerprint != null)
            throw new InvalidOperationException("Emisión no autorizada.");

        var code = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(16));
        Fingerprint = SHA256.HashData(Encoding.UTF8.GetBytes(code));
        return Task.FromResult(code);
    }

    public Task<bool> ValidateAsync(string purpose, string token, UserManager<ApplicationUser> manager, ApplicationUser user)
    {
        if (purpose != Purpose || !ReferenceEquals(Owner, user) || Fingerprint == null || Matched != null)
            return Task.FromResult(false);

        var valid = token is { Length: 22 } && CryptographicOperations.FixedTimeEquals(
            Fingerprint, SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        Matched = valid;
        return Task.FromResult(valid);
    }
}
