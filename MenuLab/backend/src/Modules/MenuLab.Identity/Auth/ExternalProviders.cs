using System.Security.Claims;
using MenuLab.SharedKernel.Auditing;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MenuLab.Identity.Auth;

/// <summary>An external sign-in provider that is configured on the platform, and which audiences may use it.</summary>
public sealed record ExternalProvider(string Name, bool ForStaff, bool ForGuests);

public sealed class ExternalProviderOptions
{
    public List<ExternalProvider> Providers { get; } = [];
}

/// <summary>Which external providers exist for each audience (D4: a provider is registered only when its credentials exist).</summary>
public interface IExternalProviderCatalog
{
    IReadOnlyList<string> For(Audience audience);
    bool IsConfigured(string provider, Audience audience);
}

internal sealed class ExternalProviderCatalog(Microsoft.Extensions.Options.IOptions<ExternalProviderOptions> options) : IExternalProviderCatalog
{
    public IReadOnlyList<string> For(Audience audience) => options.Value.Providers
        .Where(p => audience == Audience.Staff ? p.ForStaff : audience == Audience.Guest && p.ForGuests)
        .Select(p => p.Name).ToList();

    public bool IsConfigured(string provider, Audience audience) => For(audience).Contains(provider, StringComparer.OrdinalIgnoreCase);
}

internal static class ExternalProviderRegistration
{
    /// <summary>
    /// Registers Google (staff + guests), Microsoft (staff), Facebook (guests) and Apple (guests) only when their
    /// credentials are present in configuration (User Secrets locally, deploy/.env for containers).
    /// </summary>
    public static AuthenticationBuilder AddConfiguredExternalProviders(this AuthenticationBuilder auth, IServiceCollection services, IConfiguration configuration)
    {
        var configured = new List<ExternalProvider>();
        var section = configuration.GetSection("Authentication");

        if (Has(section, "Google", "ClientId", "ClientSecret"))
        {
            auth.AddGoogle("Google", o =>
            {
                o.ClientId = section["Google:ClientId"]!;
                o.ClientSecret = section["Google:ClientSecret"]!;
                o.SignInScheme = IdentityConstants.ExternalScheme;
                o.ClaimActions.MapJsonKey(ExternalClaims.EmailVerified, "verified_email");
                o.ClaimActions.MapJsonKey(ExternalClaims.EmailVerified, "email_verified");
            });
            configured.Add(new("Google", ForStaff: true, ForGuests: true));
        }

        if (Has(section, "Microsoft", "ClientId", "ClientSecret"))
        {
            auth.AddMicrosoftAccount("Microsoft", o =>
            {
                o.ClientId = section["Microsoft:ClientId"]!;
                o.ClientSecret = section["Microsoft:ClientSecret"]!;
                o.SignInScheme = IdentityConstants.ExternalScheme;
            });
            configured.Add(new("Microsoft", ForStaff: true, ForGuests: false));
        }

        if (Has(section, "Facebook", "AppId", "AppSecret"))
        {
            auth.AddFacebook("Facebook", o =>
            {
                o.AppId = section["Facebook:AppId"]!;
                o.AppSecret = section["Facebook:AppSecret"]!;
                o.SignInScheme = IdentityConstants.ExternalScheme;
            });
            configured.Add(new("Facebook", ForStaff: false, ForGuests: true));
        }

        if (Has(section, "Apple", "ClientId", "TeamId", "KeyId", "PrivateKey"))
        {
            auth.AddApple("Apple", o =>
            {
                o.ClientId = section["Apple:ClientId"]!;
                o.TeamId = section["Apple:TeamId"]!;
                o.KeyId = section["Apple:KeyId"]!;
                o.GenerateClientSecret = true;
                var pem = section["Apple:PrivateKey"]!;
                o.PrivateKey = (_, _) => Task.FromResult(pem.AsMemory());
                o.SignInScheme = IdentityConstants.ExternalScheme;
            });
            configured.Add(new("Apple", ForStaff: false, ForGuests: true));
        }

        services.Configure<ExternalProviderOptions>(o => o.Providers.AddRange(configured));
        services.AddSingleton<IExternalProviderCatalog, ExternalProviderCatalog>();
        return auth;
    }

    private static bool Has(IConfiguration section, string provider, params string[] keys) =>
        keys.All(k => !string.IsNullOrWhiteSpace(section[$"{provider}:{k}"]));
}

public static class ExternalClaims
{
    /// <summary>Set when the provider reports the email as verified (Google "email_verified").</summary>
    public const string EmailVerified = "menulab:email_verified";

    public static bool IsEmailVerified(ClaimsPrincipal principal) =>
        string.Equals(principal.FindFirstValue(EmailVerified), "true", StringComparison.OrdinalIgnoreCase);
}
