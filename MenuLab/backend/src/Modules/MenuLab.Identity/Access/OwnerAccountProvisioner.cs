using System.Net;
using System.Text;
using MenuLab.Identity.Auth;
using MenuLab.Identity.Domain;
using MenuLab.SharedKernel.Email;
using MenuLab.SharedKernel.Results;
using MenuLab.Tenancy.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace MenuLab.Identity.Access;

/// <summary>Creates the Org Owner's staff account during sign-up (inside the onboarding transaction) and verifies its email.</summary>
internal sealed class OwnerAccountProvisioner(
    UserManager<StaffUser> users,
    IStaffAccess access,
    IEmailSender email,
    IOptions<AppOptions> app,
    TimeProvider clock) : IOwnerAccountProvisioner
{
    public async Task<Result<OwnerAccountResult>> CreateOwnerAsync(Guid organizationId, OwnerAccountInput owner, CancellationToken ct = default)
    {
        // A Google/Microsoft email the provider reports as verified needs no separate verification email.
        var verified = owner.ExternalLogin?.EmailVerifiedByProvider == true;
        var user = new StaffUser { UserName = owner.Email, Email = owner.Email, EmailConfirmed = verified, CreatedAt = clock.GetUtcNow() };

        var created = owner.ExternalLogin is null ? await users.CreateAsync(user, owner.Password ?? "") : await users.CreateAsync(user);
        if (!created.Succeeded)
            return IdentityErrors.ToError(created);

        if (owner.ExternalLogin is { } login)
        {
            var linked = await users.AddLoginAsync(user, new UserLoginInfo(login.Provider, login.ProviderKey, login.DisplayName));
            if (!linked.Succeeded)
                return IdentityErrors.ToError(linked);
        }

        var assigned = await access.AssignAsync(user.Id, StaffRole.OrgOwner, ScopeType.Organization, organizationId, organizationId, null, ct);
        return assigned.IsSuccess ? new OwnerAccountResult(user.Id, verified) : assigned.Error!;
    }

    public async Task SendVerificationEmailAsync(Guid staffUserId, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(staffUserId.ToString());
        if (user?.Email is null || user.EmailConfirmed)
            return;
        var token = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(await users.GenerateEmailConfirmationTokenAsync(user)));
        var link = $"{app.Value.PublicBaseUrl}/admin/verify-email?uid={user.Id}&token={token}";
        await email.SendAsync(user.Email, "Verify your email to go live on MenuLab",
            $"<p>Welcome to MenuLab! Your guests can reach your locations once you <a href=\"{WebUtility.HtmlEncode(link)}\">verify your email address</a>.</p>", ct);
    }
}
