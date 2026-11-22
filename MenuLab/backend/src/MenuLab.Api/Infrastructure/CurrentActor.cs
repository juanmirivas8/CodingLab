using System.Security.Claims;
using MenuLab.Identity.Auth;
using MenuLab.SharedKernel.Auditing;

namespace MenuLab.Api.Infrastructure;

/// <summary>Reads the acting user from the principal set by the endpoint's authorization policy.</summary>
internal sealed class HttpCurrentActor(IHttpContextAccessor accessor) : ICurrentActor
{
    private ClaimsPrincipal? User => accessor.HttpContext?.User;

    public Audience Audience => User?.FindFirstValue(AuthSchemes.AudienceClaim) switch
    {
        "staff" => Audience.Staff,
        "guest" => Audience.Guest,
        _ => Audience.Anonymous,
    };

    public Guid? UserId => Guid.TryParse(User?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
}

internal static class PrincipalExtensions
{
    public static Guid? StaffUserId(this ClaimsPrincipal user) =>
        user.FindFirstValue(AuthSchemes.AudienceClaim) == "staff" && Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public static Guid? GuestUserId(this ClaimsPrincipal user) =>
        user.FindFirstValue(AuthSchemes.AudienceClaim) == "guest" && Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
}
