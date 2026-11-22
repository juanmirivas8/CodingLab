using MenuLab.Governance.Services;
using MenuLab.SharedKernel.Auditing;

namespace MenuLab.Identity.Auth;

/// <summary>Tells the governance rules which guest login providers are configured on the platform.</summary>
internal sealed class GuestProviderAvailability(IExternalProviderCatalog catalog) : IGuestProviderAvailability
{
    public bool IsConfigured(string provider) => catalog.IsConfigured(provider, Audience.Guest);
}
