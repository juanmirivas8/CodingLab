using MenuLab.SharedKernel.Results;
using MenuLab.Tenancy.Domain;

namespace MenuLab.UnitTests.Tenancy;

public class LocaleValidatorTests
{
    private static LocaleSettings Spanish(
        string defaultLanguage = "es", string[]? supported = null, string currency = "EUR",
        string timeZone = "Europe/Madrid", TaxDisplayMode tax = TaxDisplayMode.TaxInclusive)
        => new(defaultLanguage, supported ?? ["es", "en"], currency, timeZone, tax);

    private static IReadOnlyDictionary<string, string[]> Errors(LocaleSettings locale)
    {
        var result = LocaleValidator.Validate(locale);
        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorKind.Validation, result.Error!.Kind);
        return result.Error.Fields!;
    }

    [Fact]
    public void Valid_settings_are_accepted_and_normalised()
    {
        var result = LocaleValidator.Validate(Spanish(defaultLanguage: "es-es", supported: ["es-ES", "en", "EN"], currency: "eur"));

        Assert.True(result.IsSuccess);
        Assert.Equal("es-ES", result.Value.DefaultLanguage);
        Assert.Equal(["es-ES", "en"], result.Value.SupportedLanguages);
        Assert.Equal("EUR", result.Value.Currency);
    }

    [Fact]
    public void Default_language_must_be_supported()
    {
        Assert.True(Errors(Spanish(defaultLanguage: "fr")).ContainsKey("defaultLanguage"));
    }

    [Theory]
    [InlineData("EURO")]
    [InlineData("XYZ")]
    [InlineData("")]
    [InlineData("12A")]
    public void Invalid_currency_is_rejected(string currency)
    {
        Assert.True(Errors(Spanish(currency: currency)).ContainsKey("currency"));
    }

    [Theory]
    [InlineData("Mars/Olympus")]
    [InlineData("")]
    [InlineData("GMT+25")]
    public void Invalid_time_zone_is_rejected(string timeZone)
    {
        Assert.True(Errors(Spanish(timeZone: timeZone)).ContainsKey("timeZone"));
    }

    [Theory]
    [InlineData("spanish")]
    [InlineData("e")]
    [InlineData("es_ES")]
    [InlineData("qq-ZZ")]
    public void Invalid_language_tags_are_rejected(string tag)
    {
        var errors = Errors(Spanish(defaultLanguage: "es", supported: ["es", tag]));
        Assert.True(errors.ContainsKey("supportedLanguages"));
    }

    [Fact]
    public void Invalid_default_language_tag_is_rejected()
    {
        Assert.True(Errors(Spanish(defaultLanguage: "not a tag")).ContainsKey("defaultLanguage"));
    }

    [Fact]
    public void At_least_one_supported_language_is_required()
    {
        Assert.True(Errors(Spanish(supported: [])).ContainsKey("supportedLanguages"));
    }

    [Fact]
    public void Unknown_tax_display_mode_is_rejected()
    {
        Assert.True(Errors(Spanish(tax: (TaxDisplayMode)42)).ContainsKey("taxDisplayMode"));
    }

    [Fact]
    public void New_location_inherits_brand_locale_defaults()
    {
        var defaults = LocaleValidator.Validate(Spanish()).Value;
        var brand = Brand.Create(Guid.NewGuid(), "Pizza Roma", defaults, DateTimeOffset.UtcNow);

        var location = Location.Create(brand, "Centro", LocationType.Bar, "pizza-roma-centro", DateTimeOffset.UtcNow);

        Assert.Equal(brand.OrganizationId, location.OrganizationId);
        Assert.Equal(LocationType.Bar, location.Type);
        Assert.Equal("es", location.DefaultLanguage);
        Assert.Equal(["es", "en"], location.SupportedLanguages);
        Assert.Equal("EUR", location.Currency);
        Assert.Equal("Europe/Madrid", location.TimeZone);
        Assert.Equal(TaxDisplayMode.TaxInclusive, location.TaxDisplayMode);
    }

    [Fact]
    public void Brand_defaults_are_copied_not_linked()
    {
        var brand = Brand.Create(Guid.NewGuid(), "Pizza Roma", LocaleValidator.Validate(Spanish()).Value, DateTimeOffset.UtcNow);
        var location = Location.Create(brand, "Centro", LocationType.Restaurant, "centro", DateTimeOffset.UtcNow);

        brand.SetLocaleDefaults(LocaleValidator.Validate(new LocaleSettings("en", ["en"], "USD", "America/New_York", TaxDisplayMode.TaxExclusive)).Value);

        Assert.Equal("EUR", location.Currency);
        Assert.Equal(["es", "en"], location.SupportedLanguages);
    }

    [Theory]
    [InlineData("pizza-roma", true)]
    [InlineData("ab", false)]
    [InlineData("Has Spaces", false)]
    [InlineData("double--hyphen", false)]
    [InlineData("-leading", false)]
    public void Slug_rules(string slug, bool valid)
    {
        Assert.Equal(valid, Location.IsValidSlug(slug));
    }

    [Fact]
    public void Slug_suggestion_strips_accents_and_spaces()
    {
        Assert.Equal("cafe-roma-centro", Location.SlugFrom("Café Roma  Centro"));
    }
}
