using Microsoft.AspNetCore.Antiforgery;

namespace BakedWithLove.Api.Features.Authentication;

internal sealed class SessionAntiforgery : IAntiforgeryAdditionalDataProvider
{
    public string GetAdditionalData(HttpContext context) =>
        context.User.Identity?.IsAuthenticated == true
            ? EditorialSessions.Id(context.User) ?? throw new InvalidEditorialIdentityException()
            : string.Empty;

    public bool ValidateAdditionalData(HttpContext context, string additionalData) =>
        context.User.Identity?.IsAuthenticated == true
            ? EditorialSessions.Id(context.User) is { } id && id == additionalData
            : additionalData.Length == 0;
}
