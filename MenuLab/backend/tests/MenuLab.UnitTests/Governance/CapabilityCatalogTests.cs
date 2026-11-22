using MenuLab.Governance.Domain;

namespace MenuLab.UnitTests.Governance;

public class CapabilityCatalogTests
{
    [Fact]
    public void Catalog_contains_exactly_the_initial_capabilities_of_the_spec()
    {
        Assert.Equal(
            ["anonymous-access", "google-sign-in", "facebook-sign-in", "apple-sign-in", "email-password-sign-in", "view-menu"],
            CapabilityCatalog.All.Select(c => c.Key));
    }

    [Fact]
    public void Every_capability_has_a_description_and_a_unique_key()
    {
        Assert.All(CapabilityCatalog.All, c => Assert.False(string.IsNullOrWhiteSpace(c.Description)));
        Assert.Equal(CapabilityCatalog.All.Count, CapabilityCatalog.All.Select(c => c.Key).Distinct().Count());
    }

    [Fact]
    public void Entry_methods_are_marked_by_kind()
    {
        Assert.Equal(CapabilityKind.AnonymousEntry, CapabilityCatalog.Find(CapabilityCatalog.AnonymousAccess)!.Kind);
        Assert.Equal(
            ["google-sign-in", "facebook-sign-in", "apple-sign-in", "email-password-sign-in"],
            CapabilityCatalog.All.Where(c => c.Kind == CapabilityKind.LoginMethod).Select(c => c.Key));
        Assert.Equal(CapabilityKind.Feature, CapabilityCatalog.Find(CapabilityCatalog.ViewMenu)!.Kind);
        Assert.Equal("Apple", CapabilityCatalog.Find(CapabilityCatalog.AppleSignIn)!.ExternalProvider);
        Assert.Null(CapabilityCatalog.Find(CapabilityCatalog.EmailPasswordSignIn)!.ExternalProvider);
    }
}
