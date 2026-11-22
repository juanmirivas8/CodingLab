using System.Globalization;
using System.Text.RegularExpressions;
using MenuLab.SharedKernel.Results;

namespace MenuLab.Tenancy.Domain;

/// <summary>
/// Validates and normalises <see cref="LocaleSettings"/> (D9): BCP 47 language tags, ISO 4217 currency codes known to .NET's
/// region data, IANA time zone IDs, and a default language that is one of the supported languages.
/// </summary>
public static partial class LocaleValidator
{
    private static readonly Lazy<HashSet<string>> KnownCurrencies = new(() =>
        CultureInfo.GetCultures(CultureTypes.SpecificCultures)
            .Select(c => { try { return new RegionInfo(c.Name).ISOCurrencySymbol; } catch (ArgumentException) { return null; } })
            .Where(code => code is { Length: 3 })
            .ToHashSet(StringComparer.Ordinal)!);

    // language[-Script][-REGION], e.g. "es", "es-ES", "zh-Hant-TW", "es-419".
    [GeneratedRegex("^[a-zA-Z]{2,3}(-[a-zA-Z]{4})?(-([a-zA-Z]{2}|[0-9]{3}))?$")]
    private static partial Regex LanguageTagPattern();

    public static Result<LocaleSettings> Validate(LocaleSettings? locale)
    {
        var v = new Validator();
        if (locale is null)
            return v.Add("locale", "Locale settings are required.").ToError();

        var supported = new List<string>();
        foreach (var tag in locale.SupportedLanguages ?? [])
        {
            if (TryNormalizeLanguage(tag, out var normalized))
            {
                if (!supported.Contains(normalized, StringComparer.OrdinalIgnoreCase))
                    supported.Add(normalized);
            }
            else
            {
                v.Add("supportedLanguages", $"'{tag}' is not a valid BCP 47 language tag.");
            }
        }
        v.Check(supported.Count > 0, "supportedLanguages", "At least one supported language is required.");

        string defaultLanguage = "";
        if (!TryNormalizeLanguage(locale.DefaultLanguage, out defaultLanguage))
            v.Add("defaultLanguage", $"'{locale.DefaultLanguage}' is not a valid BCP 47 language tag.");
        else if (supported.Count > 0 && !supported.Contains(defaultLanguage, StringComparer.OrdinalIgnoreCase))
            v.Add("defaultLanguage", "The default language must be one of the supported languages.");

        var currency = (locale.Currency ?? "").Trim().ToUpperInvariant();
        v.Check(KnownCurrencies.Value.Contains(currency), "currency", $"'{locale.Currency}' is not a valid ISO 4217 currency code.");

        var timeZone = (locale.TimeZone ?? "").Trim();
        v.Check(IsIanaTimeZone(timeZone), "timeZone", $"'{locale.TimeZone}' is not a valid IANA time zone.");

        v.Check(Enum.IsDefined(locale.TaxDisplayMode), "taxDisplayMode", "Tax display mode must be tax-inclusive or tax-exclusive.");

        if (v.HasErrors)
            return v.ToError();

        return new LocaleSettings(defaultLanguage, supported, currency, timeZone, locale.TaxDisplayMode);
    }

    private static bool TryNormalizeLanguage(string? tag, out string normalized)
    {
        normalized = "";
        if (string.IsNullOrWhiteSpace(tag) || !LanguageTagPattern().IsMatch(tag.Trim()))
            return false;
        try
        {
            normalized = CultureInfo.GetCultureInfo(tag.Trim(), predefinedOnly: true).Name;
            return normalized.Length > 0;
        }
        catch (CultureNotFoundException)
        {
            return false;
        }
    }

    private static bool IsIanaTimeZone(string id) =>
        id.Length > 0 && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) && zone.HasIanaId;
}
