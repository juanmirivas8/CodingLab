using MenuLab.Api.Infrastructure;
using MenuLab.Identity.Auth;
using MenuLab.Identity.Guests;
using Microsoft.AspNetCore.Authentication;
using MenuLab.SharedKernel.Tenancy;
using MenuLab.Tenancy.Services;

namespace MenuLab.Api.Endpoints;

/// <summary>Guest-facing API under <c>/api/guest/{slug}</c>; the tenant comes from the Location slug (D3).</summary>
internal static class GuestEndpoints
{
    public static IResult Unavailable(GuestUnavailableReason reason) => Results.Problem(
        statusCode: StatusCodes.Status404NotFound,
        title: reason == GuestUnavailableReason.NotYetAvailable ? "This location is not yet available." : "This location is unavailable.",
        extensions: new Dictionary<string, object?> { ["code"] = reason == GuestUnavailableReason.NotYetAvailable ? "not_yet_available" : "unavailable" });

    public static IResult SignInRequired(GuestAccessOptions access) => Results.Problem(
        statusCode: StatusCodes.Status401Unauthorized,
        title: "Sign in to continue at this location.",
        extensions: new Dictionary<string, object?> { ["code"] = "sign_in_required", ["signInMethods"] = access.SignInMethods });

    public static IResult MethodNotAllowed() => Results.Problem(
        statusCode: StatusCodes.Status403Forbidden,
        title: "This sign-in method is not available at this location.",
        extensions: new Dictionary<string, object?> { ["code"] = "method_not_allowed" });

    public static object Describe(GuestEntry entry, GuestAccessOptions access) => new
    {
        locationId = entry.LocationId,
        slug = entry.Slug,
        locationName = entry.LocationName,
        brandName = entry.BrandName,
        type = entry.Type,
        locale = entry.Locale,
        table = entry.TableId is null ? null : new { id = entry.TableId, label = entry.TableLabel },
        access = new { anonymousAccess = access.AnonymousAccess, signInMethods = access.SignInMethods, viewMenu = access.ViewMenu },
    };

    public static IEndpointRouteBuilder MapGuestEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/guest/{slug}");

        // Location (and optional table) behind a guest QR address; used by the server-rendered guest page.
        group.MapGet("", async (string slug, string? table, IGuestDirectory directory, ITenantContext tenant, GuestAccess guestAccess, CancellationToken ct) =>
        {
            var lookup = await directory.FindAsync(slug, table, ct);
            if (!lookup.IsAvailable)
                return Unavailable(lookup.Reason!.Value);
            tenant.SetTenant(lookup.Entry!.OrganizationId, lookup.Entry.BrandId, lookup.Entry.LocationId);
            return Results.Ok(Describe(lookup.Entry, await guestAccess.ForAsync(lookup.Entry, ct)));
        });

        // Starts (or resumes) this browser's anonymous session at the Location, bound to the table when given.
        group.MapPost("/session", async (string slug, GuestSessionRequest? request, HttpContext http, IGuestDirectory directory, IGuestSessions sessions,
            ITenantContext tenant, GuestAccess guestAccess, CancellationToken ct) =>
        {
            var lookup = await directory.FindAsync(slug, request?.Table, ct);
            if (!lookup.IsAvailable)
                return Unavailable(lookup.Reason!.Value);
            var entry = lookup.Entry!;
            tenant.SetTenant(entry.OrganizationId, entry.BrandId, entry.LocationId);

            // Without anonymous access, a guest account is required before a session starts.
            var access = await guestAccess.ForAsync(entry, ct);
            var guestId = (await http.AuthenticateAsync(AuthSchemes.Guest)).Principal?.GuestUserId();
            if (!access.AnonymousAccess && guestId is null)
                return SignInRequired(access);

            var session = await sessions.StartOrResumeAsync(entry, ct);
            // A guest already signed in to their account is identified in the session right away.
            if (guestId is not null && session.GuestUserId != guestId)
            {
                await sessions.AttachGuestAsync(session.Id, guestId.Value, ct);
                session = session with { GuestUserId = guestId };
            }
            return Results.Ok(new { session = DescribeSession(session), location = Describe(entry, access) });
        });

        group.MapGet("/session", async (string slug, IGuestDirectory directory, IGuestSessions sessions, ITenantContext tenant, CancellationToken ct) =>
        {
            var lookup = await directory.FindAsync(slug, null, ct);
            if (!lookup.IsAvailable)
                return Unavailable(lookup.Reason!.Value);
            tenant.SetTenant(lookup.Entry!.OrganizationId, lookup.Entry.BrandId, lookup.Entry.LocationId);
            return await sessions.CurrentAsync(lookup.Entry.LocationId, ct) is { } session
                ? Results.Ok(new { session = DescribeSession(session) })
                : Results.NotFound();
        });

        return endpoints;
    }

    private static object DescribeSession(GuestSessionView s) => new
    {
        id = s.Id,
        locationId = s.LocationId,
        tableId = s.TableId,
        isNew = s.IsNew,
        signedIn = s.GuestUserId is not null,
    };
}

public sealed record GuestSessionRequest(string? Table);
