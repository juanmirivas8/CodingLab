using MenuLab.Identity.Auth;
using MenuLab.SharedKernel.Auditing;

namespace MenuLab.Api.Endpoints;

/// <summary>Which external providers are configured, and the staff external sign-in round trip.</summary>
internal static class ExternalLoginEndpoints
{
    public static IEndpointRouteBuilder MapExternalLoginEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // Lets the UI show only the buttons of configured providers.
        endpoints.MapGet("/api/auth/providers", (IExternalProviderCatalog catalog) =>
            Results.Ok(new { staff = catalog.For(Audience.Staff), guest = catalog.For(Audience.Guest) }));

        // ?invitation={token} accepts a staff invitation as a new user linked to this provider.
        // ?intent=signup starts an Organization sign-up with this provider.
        endpoints.MapGet("/api/auth/staff/external/{provider}", (string provider, string? invitation, string? intent, IExternalProviderCatalog catalog, IStaffExternalLogin external) =>
        {
            if (!catalog.IsConfigured(provider, Audience.Staff))
                return Results.NotFound();
            var items = new Dictionary<string, string?>();
            if (!string.IsNullOrEmpty(invitation))
                items["menulab.invitation"] = invitation;
            if (intent == "signup")
                items["menulab.intent"] = "signup";
            var properties = external.Challenge(provider, "/api/auth/staff/external/callback", items);
            return Results.Challenge(properties, [provider]);
        });

        endpoints.MapGet("/api/auth/staff/external/callback", async (IStaffExternalLogin external, CancellationToken ct) =>
            await external.CompleteSignInAsync(ct) switch
            {
                ExternalSignInOutcome.SignedIn or ExternalSignInOutcome.InvitationAccepted => Results.Redirect("/admin"),
                ExternalSignInOutcome.SignupPending => Results.Redirect("/signup?external=1"),
                ExternalSignInOutcome.InvitationInvalid => Results.Redirect("/admin/signin?error=invitation_invalid"),
                ExternalSignInOutcome.NoStaffAccount => Results.Redirect("/admin/signin?error=no_staff_account"),
                ExternalSignInOutcome.OrganizationSuspended => Results.Redirect("/admin/signin?error=organization_suspended"),
                _ => Results.Redirect("/admin/signin?error=external_failed"),
            });

        return endpoints;
    }
}
