namespace BakedWithLove.Api.Data.Entities;

internal sealed class AdministrativeSession
{
    public required string Id { get; init; }
    public required string UserId { get; init; }
    public required long CreatedAtUtc { get; init; }
    public required long ExpiresAtUtc { get; init; }
    public long? RevokedAtUtc { get; set; }
}
