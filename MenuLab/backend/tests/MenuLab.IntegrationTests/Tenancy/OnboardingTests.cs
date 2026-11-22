using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MenuLab.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;

namespace MenuLab.IntegrationTests.Tenancy;

public class OnboardingTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private static object Locale(string currency = "EUR") => new
    {
        defaultLanguage = "es", supportedLanguages = new[] { "es", "en" }, currency, timeZone = "Europe/Madrid", taxDisplayMode = "TaxInclusive",
    };

    private static string UniqueName(string prefix) => $"{prefix} {Guid.NewGuid():N}"[..(prefix.Length + 9)];

    private async Task<int> CountAsync(string sql)
    {
        await using var connection = new SqlConnection(api.Environment.ConnectionString);
        await connection.OpenAsync(Ct);
        return (int)(await new SqlCommand(sql, connection).ExecuteScalarAsync(Ct))!;
    }

    private Task<int> OrganizationsNamedAsync(string name) => CountAsync($"SELECT COUNT(*) FROM [tenancy].[Organizations] WHERE [Name] = N'{name}'");

    [Fact]
    public async Task Successful_sign_up_creates_the_hierarchy_and_makes_the_visitor_org_owner()
    {
        var name = UniqueName("Grupo Roma");
        var email = Seed.UniqueEmail("founder");
        var visitor = api.CreateBrowser();

        var response = await visitor.Http.PostAsJsonAsync("/api/signup", new
        {
            organizationName = name, singleVenue = false, brandName = "Pizza Roma", locationName = "Roma Centro", locationType = "Restaurant",
            locale = Locale(), ownerEmail = email, ownerPassword = Seed.Password,
        }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await Json(response);
        var orgId = body.GetProperty("organizationId").GetGuid();
        Assert.Equal(1, await OrganizationsNamedAsync(name));
        Assert.Equal(1, await CountAsync($"SELECT COUNT(*) FROM [tenancy].[Brands] WHERE [OrganizationId] = '{orgId}' AND [Name] = N'Pizza Roma'"));
        Assert.Equal(1, await CountAsync($"SELECT COUNT(*) FROM [tenancy].[Locations] WHERE [OrganizationId] = '{orgId}' AND [Name] = N'Roma Centro'"));

        // Signed in as Org Owner right away.
        var me = await Json(await visitor.Http.GetAsync("/api/auth/staff/me", Ct));
        var org = me.GetProperty("organizations").EnumerateArray().Single();
        Assert.Equal(orgId, org.GetProperty("id").GetGuid());
        Assert.Equal("OrgOwner", org.GetProperty("roles")[0].GetProperty("role").GetString());
    }

    [Fact]
    public async Task Single_restaurant_shortcut_names_brand_and_location_after_the_organization()
    {
        var name = UniqueName("Bar Pepe");
        var visitor = api.CreateBrowser();

        var response = await visitor.Http.PostAsJsonAsync("/api/signup", new
        {
            organizationName = name, singleVenue = true, locationType = "Bar", locale = Locale(), ownerEmail = Seed.UniqueEmail("pepe"), ownerPassword = Seed.Password,
        }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var orgId = (await Json(response)).GetProperty("organizationId").GetGuid();
        var brands = await Json(await visitor.Http.GetAsync($"/api/orgs/{orgId}/brands", Ct));
        var locations = await Json(await visitor.Http.GetAsync($"/api/orgs/{orgId}/locations", Ct));
        Assert.Equal(name, brands.EnumerateArray().Single().GetProperty("name").GetString());
        Assert.Equal(name, locations.EnumerateArray().Single().GetProperty("name").GetString());
        Assert.Equal("Bar", locations[0].GetProperty("type").GetString());
    }

    [Fact]
    public async Task Invalid_data_creates_nothing_and_names_the_fields_to_correct()
    {
        var email = Seed.UniqueEmail("invalid");
        var response = await api.CreateBrowser().Http.PostAsJsonAsync("/api/signup", new
        {
            organizationName = "", singleVenue = true, locale = Locale(currency: "EURO"), ownerEmail = email, ownerPassword = Seed.Password,
        }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await Json(response)).GetProperty("errors");
        Assert.True(errors.TryGetProperty("organizationName", out _));
        Assert.True(errors.TryGetProperty("locale.currency", out _));
        Assert.Equal(0, await CountAsync($"SELECT COUNT(*) FROM [identity].[StaffUsers] WHERE [Email] = N'{email}'"));
    }

    [Fact]
    public async Task Failure_creating_the_owner_account_leaves_no_organization_brand_or_location()
    {
        var existing = await api.OrganizationAsync(); // the owner email is already a staff account
        var name = UniqueName("Atomic");

        var response = await api.CreateBrowser().Http.PostAsJsonAsync("/api/signup", new
        {
            organizationName = name, singleVenue = true, locale = Locale(), ownerEmail = existing.OwnerEmail, ownerPassword = Seed.Password,
        }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty("owner.email", out _));
        Assert.Equal(0, await OrganizationsNamedAsync(name));
        Assert.Equal(0, await CountAsync($"SELECT COUNT(*) FROM [tenancy].[Brands] WHERE [Name] = N'{name}'"));
        Assert.Equal(0, await CountAsync($"SELECT COUNT(*) FROM [tenancy].[Locations] WHERE [Name] = N'{name}'"));
    }

    [Fact]
    public async Task Short_password_fails_partway_and_rolls_everything_back()
    {
        var name = UniqueName("Weak");
        var response = await api.CreateBrowser().Http.PostAsJsonAsync("/api/signup", new
        {
            organizationName = name, singleVenue = true, locale = Locale(), ownerEmail = Seed.UniqueEmail("weak"), ownerPassword = "short",
        }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("errors").TryGetProperty("owner.password", out _));
        Assert.Equal(0, await OrganizationsNamedAsync(name));
    }

    [Fact]
    public async Task Unverified_owner_can_use_the_back_office_but_guests_see_not_yet_available_until_verified()
    {
        var email = Seed.UniqueEmail("owner");
        var visitor = api.CreateBrowser();
        var signup = await Json(await visitor.Http.PostAsJsonAsync("/api/signup", new
        {
            organizationName = UniqueName("Verify"), singleVenue = true, locale = Locale(), ownerEmail = email, ownerPassword = Seed.Password,
        }, Ct));
        var slug = signup.GetProperty("slug").GetString();
        var orgId = signup.GetProperty("organizationId").GetGuid();

        // Back office works; it knows the email is unverified (for the "verify your email" notice).
        Assert.Equal(HttpStatusCode.OK, (await visitor.Http.GetAsync($"/api/orgs/{orgId}/locations", Ct)).StatusCode);
        var me = await Json(await visitor.Http.GetAsync("/api/auth/staff/me", Ct));
        Assert.False(me.GetProperty("emailConfirmed").GetBoolean());
        Assert.False(me.GetProperty("organizations")[0].GetProperty("isOwnerVerified").GetBoolean());

        var guestPage = await api.CreateBrowser().Http.GetAsync($"/api/guest/{slug}", Ct);
        Assert.Equal(HttpStatusCode.NotFound, guestPage.StatusCode);
        Assert.Equal("not_yet_available", (await Json(guestPage)).GetProperty("code").GetString());

        // Following the verification link makes the Location reachable.
        var mail = await api.Environment.WaitForMessageAsync(email, "verify");
        var confirm = await api.CreateBrowser().Http.PostAsJsonAsync("/api/auth/staff/email/confirm", new { userId = Guid.Parse(mail.Query("uid")), token = mail.Query("token") }, Ct);
        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.CreateBrowser().Http.GetAsync($"/api/guest/{slug}", Ct)).StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sign_up_through_an_external_provider_uses_its_email_verification(bool providerVerified)
    {
        var email = Seed.UniqueEmail("google");
        var visitor = api.CreateBrowser();

        var challenge = await visitor.Http.GetAsync($"/api/auth/staff/external/Fake?intent=signup&fake_sub={Guid.NewGuid()}&fake_email={email}&fake_verified={(providerVerified ? "true" : "false")}", Ct);
        var callback = await visitor.Http.GetAsync(challenge.Headers.Location, Ct);
        Assert.Equal("/signup?external=1", callback.Headers.Location!.OriginalString);
        var pending = await Json(await visitor.Http.GetAsync("/api/signup/external", Ct));
        Assert.Equal(email, pending.GetProperty("email").GetString());

        var signup = await visitor.Http.PostAsJsonAsync("/api/signup", new
        {
            organizationName = UniqueName("External"), singleVenue = true, locale = Locale(), useExternalLogin = true,
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, signup.StatusCode);
        var body = await Json(signup);
        Assert.Equal(providerVerified, body.GetProperty("ownerEmailVerified").GetBoolean());

        var guestPage = await api.CreateBrowser().Http.GetAsync($"/api/guest/{body.GetProperty("slug").GetString()}", Ct);
        Assert.Equal(providerVerified ? HttpStatusCode.OK : HttpStatusCode.NotFound, guestPage.StatusCode);
        if (providerVerified)
            Assert.Equal(0, await api.Environment.CountMessagesAsync(email));
        else
            await api.Environment.WaitForMessageAsync(email, "verify");

    }
}
