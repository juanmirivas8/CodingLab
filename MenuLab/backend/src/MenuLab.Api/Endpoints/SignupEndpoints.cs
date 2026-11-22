using System.Security.Claims;
using MenuLab.Identity.Auth;
using MenuLab.Identity.Domain;
using MenuLab.SharedKernel.Http;
using MenuLab.Tenancy.Domain;
using MenuLab.Tenancy.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace MenuLab.Api.Endpoints;

public sealed record SignupRequest(
    string? OrganizationName,
    bool SingleVenue,
    string? BrandName,
    string? LocationName,
    LocationType? LocationType,
    string? Slug,
    LocaleSettings? Locale,
    string? OwnerEmail,
    string? OwnerPassword,
    bool UseExternalLogin = false);

/// <summary>Self-service Organization sign-up (organization-onboarding spec).</summary>
internal static class SignupEndpoints
{
    public static IEndpointRouteBuilder MapSignupEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // The Google/Microsoft login waiting to be used by sign-up (after /api/auth/staff/external/{provider}?intent=signup).
        endpoints.MapGet("/api/signup/external", async (SignInManager<StaffUser> signIn) =>
            await signIn.GetExternalLoginInfoAsync() is { } info
                ? Results.Ok(new { provider = info.LoginProvider, email = info.Principal.FindFirstValue(ClaimTypes.Email), emailVerified = ExternalClaims.IsEmailVerified(info.Principal) })
                : Results.NotFound());

        endpoints.MapPost("/api/signup", async (SignupRequest request, HttpContext http, IOrganizationOnboarding onboarding, SignInManager<StaffUser> signIn, CancellationToken ct) =>
        {
            OwnerAccountInput owner;
            if (request.UseExternalLogin)
            {
                var info = await signIn.GetExternalLoginInfoAsync();
                if (info is null)
                    return Results.ValidationProblem(new Dictionary<string, string[]> { ["owner"] = ["Sign in with Google or Microsoft again to continue."] });
                owner = new OwnerAccountInput(info.Principal.FindFirstValue(ClaimTypes.Email), null,
                    new ExternalOwnerLogin(info.LoginProvider, info.ProviderKey, info.ProviderDisplayName, ExternalClaims.IsEmailVerified(info.Principal)));
            }
            else
            {
                owner = new OwnerAccountInput(request.OwnerEmail, request.OwnerPassword);
            }

            var result = await onboarding.SignUpAsync(new SignupInput(request.OrganizationName, request.SingleVenue, request.BrandName, request.LocationName,
                request.LocationType, request.Slug, request.Locale, owner), ct);
            if (!result.IsSuccess)
                return result.Error!.ToProblem();

            // The owner may use the back office straight away, before verifying their email.
            if (request.UseExternalLogin)
                await http.SignOutAsync(IdentityConstants.ExternalScheme);
            await signIn.SignInAsync((await signIn.UserManager.FindByIdAsync(result.Value.OwnerId.ToString()))!, isPersistent: false);
            return Results.Created($"/api/orgs/{result.Value.OrganizationId}", result.Value);
        });

        return endpoints;
    }
}
