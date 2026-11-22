namespace MenuLab.Governance.Domain;

public enum CapabilityValue
{
    Off,
    On,
}

/// <summary>What a capability is about; entry methods matter for the "guests always have a way in" rule.</summary>
public enum CapabilityKind
{
    /// <summary>Something guests may do once inside (e.g. view the menu).</summary>
    Feature,
    /// <summary>Entering without an account (anonymous QR session).</summary>
    AnonymousEntry,
    /// <summary>A guest sign-in method; usable only when also configured on the platform.</summary>
    LoginMethod,
}

/// <param name="ExternalProvider">For social login methods, the provider that must be configured on the platform.</param>
public sealed record CapabilityDefinition(string Key, string Description, CapabilityValue PlatformDefault, CapabilityKind Kind, string? ExternalProvider = null)
{
    public bool IsEntryMethod => Kind is CapabilityKind.AnonymousEntry or CapabilityKind.LoginMethod;
}

/// <summary>
/// The fixed guest capability catalog (D8). Businesses cannot add entries; a later release adds a capability by adding an
/// entry here — no schema change — and every Location uses its platform default until some level sets it.
/// </summary>
public static class CapabilityCatalog
{
    public const string AnonymousAccess = "anonymous-access";
    public const string GoogleSignIn = "google-sign-in";
    public const string FacebookSignIn = "facebook-sign-in";
    public const string AppleSignIn = "apple-sign-in";
    public const string EmailPasswordSignIn = "email-password-sign-in";
    public const string ViewMenu = "view-menu";

    public static IReadOnlyList<CapabilityDefinition> All { get; } =
    [
        new(AnonymousAccess, "Guests can use the guest pages without an account, from a QR code.", CapabilityValue.On, CapabilityKind.AnonymousEntry),
        new(GoogleSignIn, "Guests can sign in with Google.", CapabilityValue.On, CapabilityKind.LoginMethod, "Google"),
        new(FacebookSignIn, "Guests can sign in with Facebook.", CapabilityValue.On, CapabilityKind.LoginMethod, "Facebook"),
        new(AppleSignIn, "Guests can sign in with Apple.", CapabilityValue.On, CapabilityKind.LoginMethod, "Apple"),
        new(EmailPasswordSignIn, "Guests can register and sign in with an email and password.", CapabilityValue.On, CapabilityKind.LoginMethod),
        new(ViewMenu, "Guests can view the menu.", CapabilityValue.On, CapabilityKind.Feature),
    ];

    public static CapabilityDefinition? Find(string key) => All.FirstOrDefault(c => c.Key == key);

    public static CapabilityDefinition? ForProvider(string provider) =>
        All.FirstOrDefault(c => string.Equals(c.ExternalProvider, provider, StringComparison.OrdinalIgnoreCase));
}
