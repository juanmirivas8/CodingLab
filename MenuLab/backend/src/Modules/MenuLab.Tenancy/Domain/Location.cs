using System.Text.RegularExpressions;
using MenuLab.SharedKernel;
using MenuLab.SharedKernel.Tenancy;

namespace MenuLab.Tenancy.Domain;

/// <summary>One physical place serving food. Reached by guests at <c>/v/{Slug}</c>.</summary>
public sealed partial class Location : ITenantOwned
{
    private Location() { }

    public Guid Id { get; private set; }
    public Guid OrganizationId { get; private set; }
    public Guid BrandId { get; private set; }
    public string Name { get; private set; } = "";
    public LocationType Type { get; private set; }
    public string Slug { get; private set; } = "";
    public bool IsActive { get; private set; }
    public string DefaultLanguage { get; private set; } = "";
    public List<string> SupportedLanguages { get; private set; } = [];
    public string Currency { get; private set; } = "";
    public string TimeZone { get; private set; } = "";
    public TaxDisplayMode TaxDisplayMode { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public LocaleSettings Locale => new(DefaultLanguage, SupportedLanguages, Currency, TimeZone, TaxDisplayMode);

    /// <summary>Creates a Location under <paramref name="brand"/>, copying the Brand's locale defaults unless others are given.</summary>
    public static Location Create(Brand brand, string name, LocationType type, string slug, DateTimeOffset now, LocaleSettings? locale = null)
    {
        var location = new Location
        {
            Id = Ids.New(),
            OrganizationId = brand.OrganizationId,
            BrandId = brand.Id,
            Name = name.Trim(),
            Type = type,
            Slug = NormalizeSlug(slug),
            IsActive = true,
            CreatedAt = now,
        };
        location.SetLocale(locale ?? brand.LocaleDefaults);
        return location;
    }

    public void Rename(string name) => Name = name.Trim();

    public void ChangeType(LocationType type) => Type = type;

    public void ChangeSlug(string slug) => Slug = NormalizeSlug(slug);

    public void SetLocale(LocaleSettings locale)
    {
        DefaultLanguage = locale.DefaultLanguage;
        SupportedLanguages = [.. locale.SupportedLanguages];
        Currency = locale.Currency;
        TimeZone = locale.TimeZone;
        TaxDisplayMode = locale.TaxDisplayMode;
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;

    public static string NormalizeSlug(string slug) => slug.Trim().ToLowerInvariant();

    /// <summary>Lowercase letters, digits and single hyphens; 3–80 characters.</summary>
    public static bool IsValidSlug(string? slug) => slug is { Length: >= 3 and <= 80 } && SlugPattern().IsMatch(NormalizeSlug(slug));

    /// <summary>Suggests a slug from a display name, e.g. "Café Roma Centro" → "cafe-roma-centro".</summary>
    public static string SlugFrom(string name)
    {
        var decomposed = name.Normalize(System.Text.NormalizationForm.FormD);
        var ascii = new string(decomposed.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());
        var slug = NonSlugChars().Replace(ascii.ToLowerInvariant(), "-").Trim('-');
        return slug.Length >= 3 ? slug[..Math.Min(slug.Length, 60)] : $"location-{slug}".Trim('-');
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex SlugPattern();

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonSlugChars();
}
