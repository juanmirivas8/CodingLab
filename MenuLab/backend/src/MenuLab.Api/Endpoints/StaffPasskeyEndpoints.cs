using MenuLab.Api.Infrastructure;
using MenuLab.Identity.Auth;
using MenuLab.Identity.Domain;
using MenuLab.SharedKernel.Observability;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace MenuLab.Api.Endpoints;

public sealed record PasskeyCredentialRequest(string CredentialJson, string? Name = null);

/// <summary>
/// Staff passkeys (.NET 10 Identity): register, list and remove passkeys on the signed-in account, and sign in with one.
/// The WebAuthn ceremony state lives in a short-lived Identity cookie between the options call and the credential call.
/// </summary>
internal static class StaffPasskeyEndpoints
{
    public static IEndpointRouteBuilder MapStaffPasskeyEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var manage = endpoints.MapGroup("/api/auth/staff/passkeys").RequireAuthorization(AuthPolicies.Staff);

        manage.MapPost("/creation-options", async (HttpContext http, SignInManager<StaffUser> signIn) =>
        {
            var user = await CurrentAsync(http, signIn.UserManager);
            var options = await signIn.MakePasskeyCreationOptionsAsync(new PasskeyUserEntity { Id = user.Id.ToString(), Name = user.Email!, DisplayName = user.Email! });
            return Results.Content(options, "application/json");
        });

        manage.MapPost("", async (PasskeyCredentialRequest request, HttpContext http, SignInManager<StaffUser> signIn) =>
        {
            var user = await CurrentAsync(http, signIn.UserManager);
            var attestation = await signIn.PerformPasskeyAttestationAsync(request.CredentialJson);
            if (!attestation.Succeeded)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["credential"] = [attestation.Failure?.Message ?? "The passkey could not be registered."] });

            attestation.Passkey.Name = string.IsNullOrWhiteSpace(request.Name) ? "Passkey" : request.Name.Trim();
            var saved = await signIn.UserManager.AddOrUpdatePasskeyAsync(user, attestation.Passkey);
            return saved.Succeeded
                ? Results.Created($"/api/auth/staff/passkeys/{WebEncoders.Base64UrlEncode(attestation.Passkey.CredentialId)}", Describe(attestation.Passkey))
                : Results.ValidationProblem(new Dictionary<string, string[]> { ["credential"] = saved.Errors.Select(e => e.Description).ToArray() });
        });

        manage.MapGet("", async (HttpContext http, UserManager<StaffUser> users) =>
        {
            var user = await CurrentAsync(http, users);
            return Results.Ok((await users.GetPasskeysAsync(user)).Select(Describe));
        });

        manage.MapDelete("/{credentialId}", async (string credentialId, HttpContext http, UserManager<StaffUser> users) =>
        {
            var user = await CurrentAsync(http, users);
            byte[] id;
            try { id = WebEncoders.Base64UrlDecode(credentialId); }
            catch (FormatException) { return Results.NotFound(); }
            if (await users.GetPasskeyAsync(user, id) is null)
                return Results.NotFound();
            await users.RemovePasskeyAsync(user, id);
            return Results.NoContent();
        });

        var signInGroup = endpoints.MapGroup("/api/auth/staff/passkey");

        signInGroup.MapPost("/request-options", async (SignInManager<StaffUser> signIn) =>
            Results.Content(await signIn.MakePasskeyRequestOptionsAsync(null), "application/json"));

        signInGroup.MapPost("/signin", async (PasskeyCredentialRequest request, SignInManager<StaffUser> signIn, IStaffAuthentication staffAuth, MenuLabMetrics metrics, CancellationToken ct) =>
        {
            var assertion = await signIn.PerformPasskeyAssertionAsync(request.CredentialJson);
            if (!assertion.Succeeded || await signIn.UserManager.IsLockedOutAsync(assertion.User))
            {
                metrics.SignInAttempt("staff", SignInOutcomes.Failed, "passkey");
                return StaffAuthEndpoints.SignInFailed();
            }
            if (await staffAuth.IsBlockedBySuspensionAsync(assertion.User.Id, ct))
            {
                metrics.SignInAttempt("staff", SignInOutcomes.Suspended, "passkey");
                return StaffAuthEndpoints.Suspended();
            }
            metrics.SignInAttempt("staff", SignInOutcomes.Succeeded, "passkey");

            await signIn.UserManager.AddOrUpdatePasskeyAsync(assertion.User, assertion.Passkey); // updated sign count
            await signIn.SignInAsync(assertion.User, isPersistent: false, authenticationMethod: "passkey");
            return Results.Ok(new { status = "signedIn" });
        });

        return endpoints;
    }

    private static object Describe(UserPasskeyInfo p) => new
    {
        id = WebEncoders.Base64UrlEncode(p.CredentialId),
        name = p.Name,
        createdAt = p.CreatedAt,
    };

    private static async Task<StaffUser> CurrentAsync(HttpContext http, UserManager<StaffUser> users) =>
        await users.FindByIdAsync(http.User.StaffUserId()!.Value.ToString()) ?? throw new InvalidOperationException("Signed-in staff user not found.");
}
