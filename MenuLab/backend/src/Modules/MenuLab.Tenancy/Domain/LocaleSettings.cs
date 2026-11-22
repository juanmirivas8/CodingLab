namespace MenuLab.Tenancy.Domain;

/// <summary>Language, currency, time zone and tax display of a Location (or a Brand's defaults for new Locations).</summary>
public sealed record LocaleSettings(
    string DefaultLanguage,
    IReadOnlyList<string> SupportedLanguages,
    string Currency,
    string TimeZone,
    TaxDisplayMode TaxDisplayMode);
