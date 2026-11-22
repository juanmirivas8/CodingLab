using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MenuLab.IntegrationTests.Infrastructure;

namespace MenuLab.IntegrationTests.Tenancy;

public class OrganizationStructureTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static object Locale(string defaultLanguage = "es", string currency = "EUR") => new
    {
        defaultLanguage,
        supportedLanguages = new[] { "es", "en" },
        currency,
        timeZone = "Europe/Madrid",
        taxDisplayMode = "TaxInclusive",
    };

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    [Fact]
    public async Task Single_restaurant_is_a_complete_hierarchy()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);

        var brands = await Json(await owner.Http.GetAsync($"/api/orgs/{org.OrganizationId}/brands", Ct));
        var locations = await Json(await owner.Http.GetAsync($"/api/orgs/{org.OrganizationId}/locations", Ct));

        Assert.Equal(1, brands.GetArrayLength());
        Assert.Equal(1, locations.GetArrayLength());
        Assert.Equal($"/v/{org.LocationSlug}", locations[0].GetProperty("guestPath").GetString());
    }

    [Fact]
    public async Task Restaurant_group_with_a_second_brand_and_locations()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);

        var created = await owner.Http.PostAsJsonAsync($"/api/orgs/{org.OrganizationId}/brands", new { name = "Burger Bros", localeDefaults = Locale() }, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var brandId = (await Json(created)).GetProperty("id").GetGuid();

        var location = await owner.Http.PostAsJsonAsync($"/api/orgs/{org.OrganizationId}/brands/{brandId}/locations", new { name = "Burger Bros Norte", type = "Bar" }, Ct);
        Assert.Equal(HttpStatusCode.Created, location.StatusCode);
        var body = await Json(location);
        Assert.Equal("Bar", body.GetProperty("type").GetString());
        Assert.Equal("burger-bros-norte", body.GetProperty("slug").GetString());

        var brands = await Json(await owner.Http.GetAsync($"/api/orgs/{org.OrganizationId}/brands", Ct));
        var locations = await Json(await owner.Http.GetAsync($"/api/orgs/{org.OrganizationId}/locations", Ct));
        Assert.Equal(2, brands.GetArrayLength());
        Assert.Equal(2, locations.GetArrayLength());
    }

    [Fact]
    public async Task New_location_inherits_brand_locale_defaults()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);

        var response = await owner.Http.PostAsJsonAsync($"/api/orgs/{org.OrganizationId}/brands/{org.BrandId}/locations",
            new { name = "Playa", type = "Cafe", slug = $"playa-{Guid.NewGuid():N}"[..20] }, Ct);

        var locale = (await Json(response)).GetProperty("locale");
        Assert.Equal("es", locale.GetProperty("defaultLanguage").GetString());
        Assert.Equal("EUR", locale.GetProperty("currency").GetString());
        Assert.Equal("Europe/Madrid", locale.GetProperty("timeZone").GetString());
        Assert.Equal("TaxInclusive", locale.GetProperty("taxDisplayMode").GetString());
    }

    [Theory]
    [InlineData("fr", "EUR", "locale.defaultLanguage")]
    [InlineData("es", "EURO", "locale.currency")]
    public async Task Invalid_locale_settings_are_rejected(string defaultLanguage, string currency, string field)
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);

        var response = await owner.Http.PutAsJsonAsync($"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}",
            new { name = "Centro", locale = Locale(defaultLanguage, currency) }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task Duplicate_slug_is_reported_as_taken_even_across_organizations()
    {
        var orgA = await api.OrganizationAsync();
        var orgB = await api.OrganizationAsync();
        var ownerB = await api.StaffBrowserAsync(orgB.OwnerEmail);

        var response = await ownerB.Http.PutAsJsonAsync($"/api/orgs/{orgB.OrganizationId}/locations/{orgB.LocationId}",
            new { name = "Centro", slug = orgA.LocationSlug }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("taken", (await Json(response)).GetProperty("errors").GetProperty("slug")[0].GetString());
    }

    [Fact]
    public async Task Add_table_gives_a_QR_address_with_location_and_table()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);

        var response = await owner.Http.PostAsJsonAsync($"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}/tables", new { label = "Terrace 3" }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/v/{org.LocationSlug}/t/Terrace%203", (await Json(response)).GetProperty("guestPath").GetString());
    }

    [Fact]
    public async Task Duplicate_table_label_is_rejected()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);
        var tables = $"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}/tables";
        await owner.Http.PostAsJsonAsync(tables, new { label = "12" }, Ct);

        var response = await owner.Http.PostAsJsonAsync(tables, new { label = "12" }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty("label", out _));
    }

    [Fact]
    public async Task Location_without_tables_only_has_its_location_wide_address()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);

        var tables = await Json(await owner.Http.GetAsync($"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}/tables", Ct));
        var location = await Json(await owner.Http.GetAsync($"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}", Ct));

        Assert.Equal(0, tables.GetArrayLength());
        Assert.Equal($"/v/{org.LocationSlug}", location.GetProperty("guestPath").GetString());
    }

    [Fact]
    public async Task Cross_tenant_read_responds_as_if_the_brand_does_not_exist()
    {
        var orgA = await api.OrganizationAsync();
        var orgB = await api.OrganizationAsync();
        var ownerA = await api.StaffBrowserAsync(orgA.OwnerEmail);

        var viaOwnOrg = await ownerA.Http.GetAsync($"/api/orgs/{orgA.OrganizationId}/brands/{orgB.BrandId}", Ct);
        var viaOtherOrg = await ownerA.Http.GetAsync($"/api/orgs/{orgB.OrganizationId}/brands/{orgB.BrandId}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, viaOwnOrg.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, viaOtherOrg.StatusCode);
    }

    [Fact]
    public async Task Cross_tenant_write_is_rejected_and_changes_nothing()
    {
        var orgA = await api.OrganizationAsync();
        var orgB = await api.OrganizationAsync();
        var ownerA = await api.StaffBrowserAsync(orgA.OwnerEmail);
        var ownerB = await api.StaffBrowserAsync(orgB.OwnerEmail);

        var attempts = new[]
        {
            await ownerA.Http.PutAsJsonAsync($"/api/orgs/{orgA.OrganizationId}/locations/{orgB.LocationId}", new { name = "Hijacked" }, Ct),
            await ownerA.Http.PutAsJsonAsync($"/api/orgs/{orgB.OrganizationId}/locations/{orgB.LocationId}", new { name = "Hijacked" }, Ct),
            await ownerA.Http.PostAsync($"/api/orgs/{orgB.OrganizationId}/locations/{orgB.LocationId}/deactivate", null, Ct),
            await ownerA.Http.PostAsJsonAsync($"/api/orgs/{orgA.OrganizationId}/locations/{orgB.LocationId}/tables", new { label = "99" }, Ct),
        };

        Assert.All(attempts, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        var location = await Json(await ownerB.Http.GetAsync($"/api/orgs/{orgB.OrganizationId}/locations/{orgB.LocationId}", Ct));
        Assert.Equal("Centro", location.GetProperty("name").GetString());
        Assert.True(location.GetProperty("isActive").GetBoolean());
        Assert.Equal(0, (await Json(await ownerB.Http.GetAsync($"/api/orgs/{orgB.OrganizationId}/locations/{orgB.LocationId}/tables", Ct))).GetArrayLength());
    }

    [Fact]
    public async Task Location_cannot_move_to_a_brand_of_another_organization()
    {
        var orgA = await api.OrganizationAsync();
        var orgB = await api.OrganizationAsync();
        var ownerA = await api.StaffBrowserAsync(orgA.OwnerEmail);

        var response = await ownerA.Http.PutAsJsonAsync($"/api/orgs/{orgA.OrganizationId}/locations/{orgA.LocationId}",
            new { name = "Centro", brandId = orgB.BrandId }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var location = await Json(await ownerA.Http.GetAsync($"/api/orgs/{orgA.OrganizationId}/locations/{orgA.LocationId}", Ct));
        Assert.Equal(orgA.BrandId, location.GetProperty("brandId").GetGuid());
    }

    [Fact]
    public async Task Deactivating_the_last_active_location_is_allowed_and_back_office_stays_accessible()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);

        var deactivate = await owner.Http.PostAsync($"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}/deactivate", null, Ct);

        Assert.Equal(HttpStatusCode.NoContent, deactivate.StatusCode);
        var location = await Json(await owner.Http.GetAsync($"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}", Ct));
        Assert.False(location.GetProperty("isActive").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await owner.Http.GetAsync($"/api/orgs/{org.OrganizationId}", Ct)).StatusCode);

        var reactivate = await owner.Http.PostAsync($"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}/reactivate", null, Ct);
        Assert.Equal(HttpStatusCode.NoContent, reactivate.StatusCode);
    }

    [Fact]
    public async Task Unsafe_requests_without_antiforgery_token_are_rejected()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/orgs/{org.OrganizationId}/brands") { Content = JsonContent.Create(new { name = "X" }) };
        request.Options.Set(AntiforgeryHandler.SkipAntiforgery, true);

        var response = await owner.Http.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("antiforgery", (await Json(response)).GetProperty("code").GetString());
    }
}
