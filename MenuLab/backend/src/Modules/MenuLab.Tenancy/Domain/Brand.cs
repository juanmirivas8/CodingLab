using MenuLab.SharedKernel;
using MenuLab.SharedKernel.Tenancy;

namespace MenuLab.Tenancy.Domain;

/// <summary>A named restaurant identity owned by an Organization, with locale defaults for its new Locations.</summary>
public sealed class Brand : ITenantOwned
{
    private Brand() { }

    public Guid Id { get; private set; }
    public Guid OrganizationId { get; private set; }
    public string Name { get; private set; } = "";
    public bool IsActive { get; private set; }
    public string DefaultLanguage { get; private set; } = "";
    public List<string> SupportedLanguages { get; private set; } = [];
    public string Currency { get; private set; } = "";
    public string TimeZone { get; private set; } = "";
    public TaxDisplayMode TaxDisplayMode { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public LocaleSettings LocaleDefaults => new(DefaultLanguage, SupportedLanguages, Currency, TimeZone, TaxDisplayMode);

    /// <param name="localeDefaults">Already validated by <see cref="LocaleValidator"/>.</param>
    public static Brand Create(Guid organizationId, string name, LocaleSettings localeDefaults, DateTimeOffset now)
    {
        var brand = new Brand { Id = Ids.New(), OrganizationId = organizationId, Name = name.Trim(), IsActive = true, CreatedAt = now };
        brand.SetLocaleDefaults(localeDefaults);
        return brand;
    }

    public void Rename(string name) => Name = name.Trim();

    public void SetLocaleDefaults(LocaleSettings locale)
    {
        DefaultLanguage = locale.DefaultLanguage;
        SupportedLanguages = [.. locale.SupportedLanguages];
        Currency = locale.Currency;
        TimeZone = locale.TimeZone;
        TaxDisplayMode = locale.TaxDisplayMode;
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
