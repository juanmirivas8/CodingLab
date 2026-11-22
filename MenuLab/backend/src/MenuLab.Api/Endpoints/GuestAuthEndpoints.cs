using MenuLab.Api.Infrastructure;
using MenuLab.Identity.Auth;
using MenuLab.Identity.Domain;
using MenuLab.Identity.Guests;
using MenuLab.SharedKernel.Auditing;
using MenuLab.SharedKernel.Http;
using MenuLab.SharedKernel.Tenancy;
using MenuLab.Tenancy.Services;
using Microsoft.AspNetCore.Identity;

namespace MenuLab.Api.Endpoints;

/// <summary><paramref name="Slug"/>: the Location the guest is at, so their anonymous session is upgraded in place.</summary>
public sealed record GuestRegisterRequest(string Email, string Password, string? Slug = null);
public sealed record GuestSignInRequest(string Email, string Password, string? Slug = null);
public sealed record ConfirmEmailRequest(Guid UserId, string Token);

internal static class GuestAuthEndpoints
{
    public static IEndpointRouteBuilder MapGuestAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/auth/guest");

        group.MapPost("/register", async (GuestRegisterRequest request, HttpContext http, IGuestAuthentication auth, CancellationToken ct) =>
        {
            if (await LocationAccessAsync(http, request.Slug, ct) is { AllowsEmailPassword: false })
                return GuestEndpoints.MethodNotAllowed();
            var registered = await auth.RegisterAsync(request.Email, request.Password, ct);
            if (!registered.IsSuccess)
                return registered.Error!.ToProblem();
            await UpgradeSessionAsync(http, request.Slug, registered.Value, ct);
            return Results.Ok(new { id = registered.Value, emailConfirmed = false });
        });

        group.MapPost("/signin", async (GuestSignInRequest request, HttpContext http, IGuestAuthentication auth, CancellationToken ct) =>
        {
            if (await LocationAccessAsync(http, request.Slug, ct) is { AllowsEmailPassword: false })
                return GuestEndpoints.MethodNotAllowed();
            if (await auth.PasswordSignInAsync(request.Email, request.Password, ct) != SignInOutcome.Succeeded)
                return StaffAuthEndpoints.SignInFailed();
            await UpgradeSessionAsync(http, request.Slug, (await auth.FindIdByEmailAsync(request.Email))!.Value, ct);
            return Results.Ok(new { status = "signedIn" });
        });

        group.MapPost("/email/confirm", async (ConfirmEmailRequest request, IGuestAuthentication auth, CancellationToken ct) =>
            (await auth.ConfirmEmailAsync(request.UserId, request.Token, ct)).ToHttp());

        group.MapPost("/password/forgot", async (EmailRequest request, IGuestAuthentication auth, CancellationToken ct) =>
        {
            await auth.RequestPasswordResetAsync(request.Email, ct);
            return Results.Accepted();
        });

        group.MapPost("/password/reset", async (ResetPasswordRequest request, IGuestAuthentication auth, CancellationToken ct) =>
            (await auth.ResetPasswordAsync(request.UserId, request.Token, request.NewPassword, ct)).ToHttp());

        group.MapPost("/signout", async (IGuestAuthentication auth) =>
        {
            await auth.SignOutAsync();
            return Results.NoContent();
        });

        group.MapGet("/me", async (HttpContext http, UserManager<GuestUser> users) =>
        {
            var user = await users.FindByIdAsync(http.User.GuestUserId()!.Value.ToString());
            return user is null ? Results.Unauthorized() : Results.Ok(new
            {
                id = user.Id,
                email = user.Email,
                emailConfirmed = user.EmailConfirmed,
                logins = (await users.GetLoginsAsync(user)).Select(l => l.LoginProvider),
            });
        }).RequireAuthorization(AuthPolicies.Guest);

        group.MapDelete("/me", async (HttpContext http, IGuestAuthentication auth, CancellationToken ct) =>
            (await auth.DeleteAccountAsync(http.User.GuestUserId()!.Value, ct)).ToHttp())
            .RequireAuthorization(AuthPolicies.Guest);

        // Social sign-in from a Location's guest page: ?slug=&table= bring the guest back to where they were.
        group.MapGet("/external/{provider}", async (string provider, string? slug, string? table, HttpContext http, IExternalProviderCatalog catalog, IGuestExternalLogin external, CancellationToken ct) =>
        {
            if (!catalog.IsConfigured(provider, Audience.Guest))
                return Results.NotFound();
            if (await LocationAccessAsync(http, slug, ct) is { } access && IsGovernedProvider(provider) && !access.AllowsProvider(provider))
                return GuestEndpoints.MethodNotAllowed();
            var properties = external.Challenge(provider, "/api/auth/guest/external/callback",
                new Dictionary<string, string?> { ["menulab.slug"] = slug, ["menulab.table"] = table });
            return Results.Challenge(properties, [provider]);
        });

        group.MapGet("/external/callback", async (HttpContext http, IGuestExternalLogin external, CancellationToken ct) =>
        {
            var result = await external.CompleteAsync(ct);
            var slug = result.Items.TryGetValue("menulab.slug", out var s) ? s : null;
            var table = result.Items.TryGetValue("menulab.table", out var t) ? t : null;
            var back = string.IsNullOrEmpty(slug) ? "/" : string.IsNullOrEmpty(table) ? GuestPaths.ForLocation(slug) : GuestPaths.ForTable(slug, table);
            if (!result.Succeeded)
                return Results.Redirect($"{back}?error=external_failed");
            await UpgradeSessionAsync(http, slug, result.GuestUserId!.Value, ct);
            return Results.Redirect(back);
        });

        return endpoints;
    }

    /// <summary>The effective guest options of the Location behind <paramref name="slug"/>, or null without a (reachable) Location.</summary>
    private static async Task<GuestAccessOptions?> LocationAccessAsync(HttpContext http, string? slug, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(slug))
            return null;
        var lookup = await http.RequestServices.GetRequiredService<IGuestDirectory>().FindAsync(slug, null, ct);
        if (!lookup.IsAvailable)
            return null;
        http.RequestServices.GetRequiredService<ITenantContext>().SetTenant(lookup.Entry!.OrganizationId, lookup.Entry.BrandId, lookup.Entry.LocationId);
        return await http.RequestServices.GetRequiredService<GuestAccess>().ForAsync(lookup.Entry, ct);
    }

    /// <summary>Providers that have a guest capability in the catalog (Google, Facebook, Apple).</summary>
    private static bool IsGovernedProvider(string provider) => MenuLab.Governance.Domain.CapabilityCatalog.ForProvider(provider) is not null;

    /// <summary>Attaches the guest account to this browser's anonymous session at the Location, keeping its table.</summary>
    internal static async Task UpgradeSessionAsync(HttpContext http, string? slug, Guid guestUserId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(slug))
            return;
        var lookup = await http.RequestServices.GetRequiredService<IGuestDirectory>().FindAsync(slug, null, ct);
        if (!lookup.IsAvailable)
            return;
        http.RequestServices.GetRequiredService<ITenantContext>().SetTenant(lookup.Entry!.OrganizationId, lookup.Entry.BrandId, lookup.Entry.LocationId);
        var sessions = http.RequestServices.GetRequiredService<IGuestSessions>();
        if (await sessions.CurrentAsync(lookup.Entry.LocationId, ct) is { } session)
            await sessions.AttachGuestAsync(session.Id, guestUserId, ct);
    }
}
