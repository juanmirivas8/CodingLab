using MenuLab.Identity.Access;
using MenuLab.Identity.Domain;
using MenuLab.SharedKernel.Auditing;
using MenuLab.SharedKernel.Observability;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace MenuLab.Identity.Auth;

public enum ExternalSignInOutcome
{
    SignedIn,
    /// <summary>A new staff account was created from an invitation and linked to the external login.</summary>
    InvitationAccepted,
    /// <summary>Unlinked login started from the sign-up page: the external cookie is kept so sign-up can use it.</summary>
    SignupPending,
    /// <summary>The invitation in the round trip is expired, used or unknown.</summary>
    InvitationInvalid,
    /// <summary>The external login is not linked to any staff account (and is not part of a sign-up or invitation).</summary>
    NoStaffAccount,
    OrganizationSuspended,
    ProviderNotAllowed,
    Failed,
}

/// <summary>External (Google/Microsoft) sign-in for existing staff accounts. Only linked logins grant access.</summary>
public interface IStaffExternalLogin
{
    AuthenticationProperties Challenge(string provider, string redirectUrl, IDictionary<string, string?>? items = null);
    Task<ExternalSignInOutcome> CompleteSignInAsync(CancellationToken ct = default);
    Task<ExternalLoginInfo?> GetExternalInfoAsync();
}

internal sealed class StaffExternalLogin(
    SignInManager<StaffUser> signInManager,
    IStaffAuthentication staffAuth,
    IExternalProviderCatalog providers,
    IStaffInvitations invitations,
    MenuLabMetrics metrics) : IStaffExternalLogin
{
    public AuthenticationProperties Challenge(string provider, string redirectUrl, IDictionary<string, string?>? items = null)
    {
        var properties = signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
        properties.Items["menulab.audience"] = "staff";
        foreach (var (key, value) in items ?? new Dictionary<string, string?>())
            properties.Items[key] = value;
        return properties;
    }

    public Task<ExternalLoginInfo?> GetExternalInfoAsync() => signInManager.GetExternalLoginInfoAsync();

    public async Task<ExternalSignInOutcome> CompleteSignInAsync(CancellationToken ct = default)
    {
        var outcome = await CompleteAsync(ct);
        if (outcome != ExternalSignInOutcome.SignupPending)
            metrics.SignInAttempt("staff", outcome switch
            {
                ExternalSignInOutcome.SignedIn or ExternalSignInOutcome.InvitationAccepted => SignInOutcomes.Succeeded,
                ExternalSignInOutcome.OrganizationSuspended => SignInOutcomes.Suspended,
                _ => SignInOutcomes.Failed,
            }, "external");
        return outcome;
    }

    private async Task<ExternalSignInOutcome> CompleteAsync(CancellationToken ct)
    {
        var info = await signInManager.GetExternalLoginInfoAsync();
        if (info is null || !info.AuthenticationProperties!.Items.TryGetValue("menulab.audience", out var audience) || audience != "staff")
            return ExternalSignInOutcome.Failed;
        if (!providers.IsConfigured(info.LoginProvider, Audience.Staff))
            return ExternalSignInOutcome.ProviderNotAllowed;

        var user = await signInManager.UserManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
        if (user is null && info.AuthenticationProperties.Items.TryGetValue("menulab.invitation", out var invitationToken) && invitationToken is not null)
        {
            // Accepting an invitation as a new user by linking a Google/Microsoft account.
            var accepted = await invitations.AcceptAsync(invitationToken, password: null, signedInStaffId: null,
                new UserLoginInfo(info.LoginProvider, info.ProviderKey, info.ProviderDisplayName), ct);
            await signInManager.Context.SignOutAsync(IdentityConstants.ExternalScheme);
            if (!accepted.IsSuccess)
                return ExternalSignInOutcome.InvitationInvalid;
            var created = await signInManager.UserManager.FindByIdAsync(accepted.Value.ToString());
            await signInManager.SignInAsync(created!, isPersistent: false, info.LoginProvider);
            return ExternalSignInOutcome.InvitationAccepted;
        }
        if (user is null && info.AuthenticationProperties.Items.TryGetValue("menulab.intent", out var intent) && intent == "signup")
            return ExternalSignInOutcome.SignupPending;
        if (user is null)
        {
            await signInManager.Context.SignOutAsync(IdentityConstants.ExternalScheme);
            return ExternalSignInOutcome.NoStaffAccount;
        }

        if (await staffAuth.IsBlockedBySuspensionAsync(user.Id, ct))
        {
            await signInManager.Context.SignOutAsync(IdentityConstants.ExternalScheme);
            return ExternalSignInOutcome.OrganizationSuspended;
        }

        var result = await signInManager.ExternalLoginSignInAsync(info.LoginProvider, info.ProviderKey, isPersistent: false, bypassTwoFactor: true);
        await signInManager.Context.SignOutAsync(IdentityConstants.ExternalScheme);
        return result.Succeeded ? ExternalSignInOutcome.SignedIn : result.IsLockedOut ? ExternalSignInOutcome.Failed : ExternalSignInOutcome.Failed;
    }
}
