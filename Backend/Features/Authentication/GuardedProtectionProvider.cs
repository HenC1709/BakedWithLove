using Microsoft.AspNetCore.DataProtection;

namespace BakedWithLove.Api.Features.Authentication;

internal sealed class GuardedProtectionProvider(IDataProtectionProvider native, KeyRingAvailability availability)
    : IDataProtectionProvider
{
    public IDataProtector CreateProtector(string purpose) => new Guard(native.CreateProtector(purpose), availability);

    private sealed class Guard(IDataProtector inner, KeyRingAvailability availability) : IDataProtector
    {
        public IDataProtector CreateProtector(string purpose) => new Guard(inner.CreateProtector(purpose), availability);

        public byte[] Protect(byte[] plaintext)
        {
            availability.RequireAvailable();
            var result = inner.Protect(plaintext);
            availability.RequireAllowed(result);
            return result;
        }

        public byte[] Unprotect(byte[] protectedData)
        {
            availability.RequireAllowed(protectedData);
            var result = inner.Unprotect(protectedData);
            availability.RequireAllowed(protectedData);
            return result;
        }
    }
}
