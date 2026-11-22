using MenuLab.Governance.Domain;
using MenuLab.Governance.Services;
using MenuLab.Tenancy.Services;

namespace MenuLab.Api.Infrastructure;

/// <summary>A guest sign-in method offered at a Location: email and password, or an external provider.</summary>
public sealed record GuestSignInMethod(string Key, string? Provider);

/// <summary>What guests may do at a Location right now, from its effective capabilities (resolved on every request).</summary>
public sealed record GuestAccessOptions(bool AnonymousAccess, IReadOnlyList<GuestSignInMethod> SignInMethods, bool ViewMenu)
{
    public bool AllowsEmailPassword => SignInMethods.Any(m => m.Key == CapabilityCatalog.EmailPasswordSignIn);

    public bool AllowsProvider(string provider) => SignInMethods.Any(m => string.Equals(m.Provider, provider, StringComparison.OrdinalIgnoreCase));
}

internal sealed class GuestAccess(ICapabilityResolution resolution, IGuestProviderAvailability providers)
{
    public async Task<GuestAccessOptions> ForAsync(GuestEntry entry, CancellationToken ct)
    {
        var capabilities = await resolution.ForLocationAsync(new ScopeRef(entry.OrganizationId, entry.BrandId, entry.LocationId), ct);
        bool On(string key) => capabilities[key].Effective.IsOn;

        // Login methods are offered only when effective at the Location AND configured on the platform.
        var methods = CapabilityCatalog.All
            .Where(c => c.Kind == CapabilityKind.LoginMethod && On(c.Key) && (c.ExternalProvider is null || providers.IsConfigured(c.ExternalProvider)))
            .Select(c => new GuestSignInMethod(c.Key, c.ExternalProvider))
            .ToList();
        return new GuestAccessOptions(On(CapabilityCatalog.AnonymousAccess), methods, On(CapabilityCatalog.ViewMenu));
    }
}
