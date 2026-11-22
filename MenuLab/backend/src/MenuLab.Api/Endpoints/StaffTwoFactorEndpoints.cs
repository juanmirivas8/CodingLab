using System.Text.Encodings.Web;
using MenuLab.Api.Infrastructure;
using MenuLab.Identity.Auth;
using MenuLab.Identity.Domain;
using Microsoft.AspNetCore.Identity;

namespace MenuLab.Api.Endpoints;

public sealed record EnableTwoFactorRequest(string Code);

/// <summary>Authenticator-app (TOTP) two-factor authentication for staff, with recovery codes.</summary>
internal static class StaffTwoFactorEndpoints
{
    private const int RecoveryCodeCount = 10;

    public static IEndpointRouteBuilder MapStaffTwoFactorEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/auth/staff/2fa").RequireAuthorization(AuthPolicies.Staff);

        // Status plus the shared key and otpauth:// URI to show as a QR code while setting up.
        group.MapGet("", async (HttpContext http, UserManager<StaffUser> users) =>
        {
            var user = await CurrentAsync(http, users);
            var key = await users.GetAuthenticatorKeyAsync(user);
            if (string.IsNullOrEmpty(key))
            {
                await users.ResetAuthenticatorKeyAsync(user);
                key = await users.GetAuthenticatorKeyAsync(user);
            }
            return Results.Ok(new
            {
                enabled = user.TwoFactorEnabled,
                sharedKey = key,
                authenticatorUri = $"otpauth://totp/{UrlEncoder.Default.Encode("MenuLab")}:{UrlEncoder.Default.Encode(user.Email!)}?secret={key}&issuer=MenuLab&digits=6",
                recoveryCodesLeft = await users.CountRecoveryCodesAsync(user),
            });
        });

        group.MapPost("/enable", async (EnableTwoFactorRequest request, HttpContext http, UserManager<StaffUser> users) =>
        {
            var user = await CurrentAsync(http, users);
            var code = (request.Code ?? "").Replace(" ", "").Replace("-", "");
            if (!await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, code))
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["code"] = ["The code is not valid. Check the time on your device and try again."] });

            await users.SetTwoFactorEnabledAsync(user, true);
            var recoveryCodes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, RecoveryCodeCount);
            return Results.Ok(new { recoveryCodes });
        });

        group.MapPost("/recovery-codes", async (HttpContext http, UserManager<StaffUser> users) =>
        {
            var user = await CurrentAsync(http, users);
            if (!user.TwoFactorEnabled)
                return Results.Conflict();
            return Results.Ok(new { recoveryCodes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, RecoveryCodeCount) });
        });

        group.MapPost("/disable", async (HttpContext http, UserManager<StaffUser> users) =>
        {
            var user = await CurrentAsync(http, users);
            await users.SetTwoFactorEnabledAsync(user, false);
            await users.ResetAuthenticatorKeyAsync(user);
            return Results.NoContent();
        });

        return endpoints;
    }

    private static async Task<StaffUser> CurrentAsync(HttpContext http, UserManager<StaffUser> users) =>
        await users.FindByIdAsync(http.User.StaffUserId()!.Value.ToString()) ?? throw new InvalidOperationException("Signed-in staff user not found.");
}
