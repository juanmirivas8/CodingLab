using System.Net;
using System.Text;
using MenuLab.Identity.Access;
using MenuLab.Identity.Domain;
using MenuLab.SharedKernel.Email;
using MenuLab.SharedKernel.Observability;
using MenuLab.SharedKernel.Results;
using MenuLab.Tenancy.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace MenuLab.Identity.Auth;

public enum SignInOutcome
{
    Succeeded,
    RequiresTwoFactor,
    Failed,
    LockedOut,
    OrganizationSuspended,
    NotAllowed,
}

/// <summary>Staff sign-in and password recovery. Failure responses never reveal whether an email exists.</summary>
public interface IStaffAuthentication
{
    Task<SignInOutcome> PasswordSignInAsync(string email, string password, bool rememberMe, CancellationToken ct = default);
    Task<SignInOutcome> TwoFactorSignInAsync(string code, bool isRecoveryCode, bool rememberMe, CancellationToken ct = default);
    Task SignOutAsync();

    /// <summary>Emails a single-use, time-limited reset link when the account exists; does nothing otherwise.</summary>
    Task RequestPasswordResetAsync(string email, CancellationToken ct = default);
    Task<Result> ResetPasswordAsync(Guid userId, string token, string newPassword, CancellationToken ct = default);

    /// <summary>Confirms the staff email; an Org Owner's Organizations then become reachable by guests.</summary>
    Task<Result> ConfirmEmailAsync(Guid userId, string token, CancellationToken ct = default);

    /// <summary>Whether all of the staff member's Organizations are suspended (Platform Admins are never blocked).</summary>
    Task<bool> IsBlockedBySuspensionAsync(Guid staffUserId, CancellationToken ct = default);
}

internal sealed class StaffAuthentication(
    SignInManager<StaffUser> signInManager,
    UserManager<StaffUser> users,
    IStaffAccess access,
    IPlatformOrganizations organizations,
    IEmailSender email,
    IOptions<AppOptions> app,
    MenuLabMetrics metrics,
    Microsoft.Extensions.Logging.ILogger<StaffAuthentication> logger) : IStaffAuthentication
{

    public async Task<SignInOutcome> PasswordSignInAsync(string email, string password, bool rememberMe, CancellationToken ct = default)
    {
        var user = await users.FindByEmailAsync(email ?? "");
        if (user is null)
            return Report(SignInOutcome.Failed, "password");

        var result = await signInManager.PasswordSignInAsync(user, password ?? "", rememberMe, lockoutOnFailure: true);
        return Report(await AfterPasswordAsync(user, result, ct), "password");
    }

    public async Task<SignInOutcome> TwoFactorSignInAsync(string code, bool isRecoveryCode, bool rememberMe, CancellationToken ct = default)
    {
        var user = await signInManager.GetTwoFactorAuthenticationUserAsync();
        if (user is null)
            return Report(SignInOutcome.Failed, "two_factor");

        // Recovery codes are stored as "xxxxx-xxxxx"; authenticator codes are 6 digits users may type with spaces or hyphens.
        var trimmed = (code ?? "").Replace(" ", "");
        var result = isRecoveryCode
            ? await signInManager.TwoFactorRecoveryCodeSignInAsync(trimmed)
            : await signInManager.TwoFactorAuthenticatorSignInAsync(trimmed.Replace("-", ""), rememberMe, rememberClient: false);
        return Report(await AfterPasswordAsync(user, result, ct), "two_factor");
    }

    private async Task<SignInOutcome> AfterPasswordAsync(StaffUser user, SignInResult result, CancellationToken ct)
    {
        if (result.IsLockedOut)
            return SignInOutcome.LockedOut;
        if (result.IsNotAllowed)
            return SignInOutcome.NotAllowed;
        if (!result.Succeeded && !result.RequiresTwoFactor)
            return SignInOutcome.Failed;

        if (await IsBlockedBySuspensionAsync(user.Id, ct))
        {
            await SignOutAsync();
            return SignInOutcome.OrganizationSuspended;
        }

        return result.RequiresTwoFactor ? SignInOutcome.RequiresTwoFactor : SignInOutcome.Succeeded;
    }

    public async Task SignOutAsync()
    {
        await signInManager.SignOutAsync();
        await signInManager.Context.SignOutAsync(IdentityConstants.TwoFactorUserIdScheme);
    }

    public async Task<bool> IsBlockedBySuspensionAsync(Guid staffUserId, CancellationToken ct = default)
    {
        var assignments = await access.GetAssignmentsAsync(staffUserId, ct);
        if (assignments.Any(a => a.Role == StaffRole.PlatformAdmin))
            return false;
        var orgIds = assignments.Where(a => a.OrganizationId is not null).Select(a => a.OrganizationId!.Value).Distinct().ToList();
        if (orgIds.Count == 0)
            return false;
        var orgs = await organizations.GetManyAsync(orgIds, ct);
        return orgIds.All(id => orgs.TryGetValue(id, out var org) && org.IsSuspended);
    }

    public async Task RequestPasswordResetAsync(string emailAddress, CancellationToken ct = default)
    {
        var user = await users.FindByEmailAsync(emailAddress ?? "");
        if (user is null)
            return;

        var token = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(await users.GeneratePasswordResetTokenAsync(user)));
        var link = $"{app.Value.PublicBaseUrl}/admin/reset-password?uid={user.Id}&token={token}";
        await email.SendAsync(user.Email!, "Reset your MenuLab password",
            $"<p>Someone asked to reset the password of your MenuLab staff account.</p><p><a href=\"{WebUtility.HtmlEncode(link)}\">Choose a new password</a> (valid for 2 hours, usable once).</p><p>If it wasn't you, ignore this email.</p>", ct);
    }

    public async Task<Result> ResetPasswordAsync(Guid userId, string token, string newPassword, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null)
            return Error.Validation("token", "This reset link is invalid or has expired.");

        string decoded;
        try { decoded = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token ?? "")); }
        catch (FormatException) { return Error.Validation("token", "This reset link is invalid or has expired."); }

        var result = await users.ResetPasswordAsync(user, decoded, newPassword ?? "");
        if (result.Succeeded)
        {
            await users.ResetAccessFailedCountAsync(user);
            await users.SetLockoutEndDateAsync(user, null);
            return Result.Success();
        }
        return IdentityErrors.ToError(result);
    }

    public async Task<Result> ConfirmEmailAsync(Guid userId, string token, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        string decoded;
        try { decoded = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token ?? "")); }
        catch (FormatException) { decoded = ""; }
        if (user is null || decoded.Length == 0)
            return Error.Validation("token", "This link is invalid or has expired.");

        var result = await users.ConfirmEmailAsync(user, decoded);
        if (!result.Succeeded)
            return IdentityErrors.ToError(result);

        foreach (var ownerOf in (await access.GetAssignmentsAsync(user.Id, ct)).Where(a => a.Role == StaffRole.OrgOwner))
            await organizations.MarkOwnerVerifiedAsync(ownerOf.OrganizationId!.Value, ct);
        return Result.Success();
    }

    /// <summary>Counts the attempt; the password step of a 2FA sign-in is not an outcome yet and is not counted.</summary>
    private SignInOutcome Report(SignInOutcome outcome, string method)
    {
        if (outcome != SignInOutcome.RequiresTwoFactor)
        {
            metrics.SignInAttempt("staff", Metric(outcome), method);
            // Reason category only: the email is never logged (no personal data in telemetry).
            Microsoft.Extensions.Logging.LoggerExtensions.LogInformation(logger, "Staff sign-in {Outcome} via {Method}", Metric(outcome), method);
        }
        return outcome;
    }

    internal static string Metric(SignInOutcome outcome) => outcome switch
    {
        SignInOutcome.Succeeded => SignInOutcomes.Succeeded,
        SignInOutcome.LockedOut => SignInOutcomes.LockedOut,
        SignInOutcome.OrganizationSuspended => SignInOutcomes.Suspended,
        _ => SignInOutcomes.Failed,
    };

}

internal static class IdentityErrors
{
    /// <summary>Maps Identity errors to field errors: password rules → "password", invalid token → "token", else "general".</summary>
    public static Error ToError(IdentityResult result)
    {
        var v = new Validator();
        foreach (var error in result.Errors)
        {
            var field = error.Code switch
            {
                var c when c.StartsWith("Password", StringComparison.Ordinal) => "password",
                "InvalidToken" => "token",
                "DuplicateEmail" or "DuplicateUserName" or "InvalidEmail" or "InvalidUserName" => "email",
                _ => "general",
            };
            v.Add(field, error.Code == "InvalidToken" ? "This link is invalid or has expired." : error.Description);
        }
        return v.ToError();
    }
}
