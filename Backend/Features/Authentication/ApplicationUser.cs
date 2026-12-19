using Microsoft.AspNetCore.Identity;

namespace BakedWithLove.Api.Features.Authentication;

public sealed class ApplicationUser : IdentityUser
{
    public bool IsActive { get; set; }
    public DateTime CreatedAtUtc { get; init; } = DateTime.UtcNow;
}
