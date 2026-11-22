using System.Net;
using System.Text;
using MenuLab.Identity.Domain;
using MenuLab.SharedKernel.Email;
using MenuLab.SharedKernel.Observability;
using MenuLab.SharedKernel.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace MenuLab.Identity.Auth;

/// <summary>Guest accounts: email + password registration with verification, sign-in, password reset and sign-out.</summary>
public interface IGuestAuthentication
{
    Task<Result<Guid>> RegisterAsync(string email, string password, CancellationToken ct = default);
    Task<SignInOutcome> PasswordSignInAsync(string email, string password, CancellationToken ct = default);
    Task<Result> ConfirmEmailAsync(Guid userId, string token, CancellationToken ct = default);
    Task RequestPasswordResetAsync(string email, CancellationToken ct = default);
    Task<Result> ResetPasswordAsync(Guid userId, string token, string newPassword, CancellationToken ct = default);
    Task SignOutAsync();

    /// <summary>Deletes the guest account: personal data and every linked external login are removed.</summary>
    Task<Result> DeleteAccountAsync(Guid guestUserId, CancellationToken ct = default);

    Task<Guid?> FindIdByEmailAsync(string email);
}

internal sealed class GuestAuthentication(
    SignInManager<GuestUser> signInManager,
    UserManager<GuestUser> users,
    IEmailSender email,
    IOptions<AppOptions> app,
    TimeProvider clock,
    MenuLabMetrics metrics) : IGuestAuthentication
{

    public async Task<Result<Guid>> RegisterAsync(string emailAddress, string password, CancellationToken ct = default)
    {
        var user = new GuestUser { UserName = emailAddress, Email = emailAddress, CreatedAt = clock.GetUtcNow() };
        var created = await users.CreateAsync(user, password ?? "");
        if (!created.Succeeded)
            return IdentityErrors.ToError(created);

        await SendVerificationAsync(user, ct);
        await signInManager.SignInAsync(user, isPersistent: true);
        return user.Id;
    }

    public async Task<SignInOutcome> PasswordSignInAsync(string emailAddress, string password, CancellationToken ct = default)
    {
        var user = await users.FindByEmailAsync(emailAddress ?? "");
        if (user is null)
            return Report(SignInOutcome.Failed);

        var result = await signInManager.PasswordSignInAsync(user, password ?? "", isPersistent: true, lockoutOnFailure: true);
        return Report(result.Succeeded ? SignInOutcome.Succeeded : result.IsLockedOut ? SignInOutcome.LockedOut : SignInOutcome.Failed);
    }

    public async Task<Result> ConfirmEmailAsync(Guid userId, string token, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || !TryDecode(token, out var decoded))
            return Error.Validation("token", "This link is invalid or has expired.");
        var result = await users.ConfirmEmailAsync(user, decoded);
        return result.Succeeded ? Result.Success() : IdentityErrors.ToError(result);
    }

    public async Task RequestPasswordResetAsync(string emailAddress, CancellationToken ct = default)
    {
        var user = await users.FindByEmailAsync(emailAddress ?? "");
        if (user is null || !await users.HasPasswordAsync(user))
            return;

        var token = Encode(await users.GeneratePasswordResetTokenAsync(user));
        var link = $"{app.Value.PublicBaseUrl}/guest/reset-password?uid={user.Id}&token={token}";
        await email.SendAsync(user.Email!, "Reset your MenuLab password",
            $"<p><a href=\"{WebUtility.HtmlEncode(link)}\">Choose a new password</a> (valid for 2 hours, usable once).</p><p>If it wasn't you, ignore this email.</p>", ct);
    }

    public async Task<Result> ResetPasswordAsync(Guid userId, string token, string newPassword, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || !TryDecode(token, out var decoded))
            return Error.Validation("token", "This link is invalid or has expired.");
        var result = await users.ResetPasswordAsync(user, decoded, newPassword ?? "");
        return result.Succeeded ? Result.Success() : IdentityErrors.ToError(result);
    }

    public Task SignOutAsync() => signInManager.SignOutAsync();

    public async Task<Result> DeleteAccountAsync(Guid guestUserId, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(guestUserId.ToString());
        if (user is null)
            return Error.NotFound("account");
        // Logins, claims, tokens and passkeys cascade; guest sessions keep only their (now anonymous) visit data.
        var result = await users.DeleteAsync(user);
        if (!result.Succeeded)
            return IdentityErrors.ToError(result);
        await signInManager.SignOutAsync();
        return Result.Success();
    }

    public async Task<Guid?> FindIdByEmailAsync(string emailAddress) => (await users.FindByEmailAsync(emailAddress ?? ""))?.Id;

    internal async Task SendVerificationAsync(GuestUser user, CancellationToken ct)
    {
        var token = Encode(await users.GenerateEmailConfirmationTokenAsync(user));
        var link = $"{app.Value.PublicBaseUrl}/guest/verify-email?uid={user.Id}&token={token}";
        await email.SendAsync(user.Email!, "Verify your MenuLab email",
            $"<p>Welcome! <a href=\"{WebUtility.HtmlEncode(link)}\">Verify your email address</a>.</p>", ct);
    }

    private static string Encode(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    private static bool TryDecode(string? token, out string decoded)
    {
        try { decoded = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token ?? "")); return decoded.Length > 0; }
        catch (FormatException) { decoded = ""; return false; }
    }

    private SignInOutcome Report(SignInOutcome outcome)
    {
        metrics.SignInAttempt("guest", StaffAuthentication.Metric(outcome), "password");
        return outcome;
    }
}
