using System.Security.Claims;
using MenuLab.Identity.Domain;
using MenuLab.SharedKernel.Auditing;
using MenuLab.SharedKernel.Observability;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace MenuLab.Identity.Auth;

public sealed record GuestExternalResult(bool Succeeded, Guid? GuestUserId, bool AccountCreated, IReadOnlyDictionary<string, string?> Items);

/// <summary>
/// Guest sign-in with Google, Facebook or Apple. A login not yet known to the platform creates a platform-wide guest
/// account linked to it (guest accounts belong to the platform, not to an Organization).
/// </summary>
public interface IGuestExternalLogin
{
    AuthenticationProperties Challenge(string provider, string redirectUrl, IDictionary<string, string?> items);
    Task<GuestExternalResult> CompleteAsync(CancellationToken ct = default);
}

internal sealed class GuestExternalLogin(SignInManager<GuestUser> signInManager, IExternalProviderCatalog providers, TimeProvider clock, MenuLabMetrics metrics) : IGuestExternalLogin
{
    public AuthenticationProperties Challenge(string provider, string redirectUrl, IDictionary<string, string?> items)
    {
        var properties = signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
        properties.Items["menulab.audience"] = "guest";
        foreach (var (key, value) in items)
            properties.Items[key] = value;
        return properties;
    }

    public async Task<GuestExternalResult> CompleteAsync(CancellationToken ct = default)
    {
        var result = await CompleteCoreAsync(ct);
        metrics.SignInAttempt("guest", result.Succeeded ? SignInOutcomes.Succeeded : SignInOutcomes.Failed, "external");
        return result;
    }

    private async Task<GuestExternalResult> CompleteCoreAsync(CancellationToken ct)
    {
        var info = await signInManager.GetExternalLoginInfoAsync();
        var items = info?.AuthenticationProperties?.Items ?? new Dictionary<string, string?>();
        await signInManager.Context.SignOutAsync(IdentityConstants.ExternalScheme);
        if (info is null || !(items.TryGetValue("menulab.audience", out var audience) && audience == "guest") || !providers.IsConfigured(info.LoginProvider, Audience.Guest))
            return new(false, null, false, new Dictionary<string, string?>(items));

        var users = signInManager.UserManager;
        var user = await users.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
        var created = false;
        if (user is null)
        {
            var email = info.Principal.FindFirstValue(ClaimTypes.Email);
            // Use the provider email when no other guest account already owns it; otherwise keep the new account email-less.
            var emailFree = !string.IsNullOrEmpty(email) && await users.FindByEmailAsync(email) is null;
            user = new GuestUser
            {
                UserName = $"{info.LoginProvider.ToLowerInvariant()}-{Guid.NewGuid():N}",
                Email = emailFree ? email : null,
                EmailConfirmed = emailFree && ExternalClaims.IsEmailVerified(info.Principal),
                CreatedAt = clock.GetUtcNow(),
            };
            var result = await users.CreateAsync(user);
            if (!result.Succeeded || !(await users.AddLoginAsync(user, new UserLoginInfo(info.LoginProvider, info.ProviderKey, info.ProviderDisplayName))).Succeeded)
                return new(false, null, false, new Dictionary<string, string?>(items));
            created = true;
        }

        await signInManager.SignInAsync(user, isPersistent: true, info.LoginProvider);
        return new(true, user.Id, created, new Dictionary<string, string?>(items));
    }
}
