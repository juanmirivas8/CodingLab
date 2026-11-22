using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MenuLab.IntegrationTests.Infrastructure;

namespace MenuLab.IntegrationTests.Governance;

public class GuestCapabilityEnforcementTests(TestEnvironment environment, ApiFixture api) : IClassFixture<ApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private static string[] MethodKeys(JsonElement access) =>
        access.GetProperty("signInMethods").EnumerateArray().Select(m => m.GetProperty("key").GetString()!).ToArray();

    private static async Task SetLocationAsync(MenuLabApiFactory factory, SeededOrg org, string key, string value)
    {
        var owner = await factory.StaffBrowserAsync(org.OwnerEmail);
        var response = await owner.Http.PutAsJsonAsync($"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}/capabilities/{key}", new { value, locked = false }, Ct);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Location_that_requires_an_account_asks_the_guest_to_sign_in_first()
    {
        var org = await api.OrganizationAsync();
        await SetLocationAsync(api, org, "anonymous-access", "Off");
        var guest = api.CreateBrowser();

        var page = await Json(await guest.Http.GetAsync($"/api/guest/{org.LocationSlug}", Ct));
        Assert.False(page.GetProperty("access").GetProperty("anonymousAccess").GetBoolean());

        var refused = await guest.Http.PostAsJsonAsync($"/api/guest/{org.LocationSlug}/session", new { table = (string?)null }, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        var problem = await Json(refused);
        Assert.Equal("sign_in_required", problem.GetProperty("code").GetString());
        Assert.Contains("email-password-sign-in", problem.GetProperty("signInMethods").EnumerateArray().Select(m => m.GetProperty("key").GetString()));

        // After signing in with an allowed method, the session starts and is identified.
        await guest.Http.PostAsJsonAsync("/api/auth/guest/register", new { email = Seed.UniqueEmail("guest"), password = Seed.Password, slug = org.LocationSlug }, Ct);
        var session = await guest.Http.PostAsJsonAsync($"/api/guest/{org.LocationSlug}/session", new { table = (string?)null }, Ct);
        Assert.Equal(HttpStatusCode.OK, session.StatusCode);
        Assert.True((await Json(session)).GetProperty("session").GetProperty("signedIn").GetBoolean());
    }

    [Fact]
    public async Task Provider_not_allowed_at_a_location_is_neither_shown_nor_accepted()
    {
        await using var factory = new MenuLabApiFactory(environment);
        factory.Settings["Authentication:Google:ClientId"] = "test-client";
        factory.Settings["Authentication:Google:ClientSecret"] = "test-secret";
        factory.Settings["Authentication:Facebook:AppId"] = "test-app";
        factory.Settings["Authentication:Facebook:AppSecret"] = "test-secret";
        var org = await factory.OrganizationAsync();
        var guest = factory.CreateBrowser();
        Assert.Contains("facebook-sign-in", MethodKeys((await Json(await guest.Http.GetAsync($"/api/guest/{org.LocationSlug}", Ct))).GetProperty("access")));

        await SetLocationAsync(factory, org, "facebook-sign-in", "Off");

        var methods = MethodKeys((await Json(await guest.Http.GetAsync($"/api/guest/{org.LocationSlug}", Ct))).GetProperty("access"));
        Assert.Equal(["google-sign-in", "email-password-sign-in"], methods);
        var facebook = await guest.Http.GetAsync($"/api/auth/guest/external/Facebook?slug={org.LocationSlug}", Ct);
        Assert.Equal(HttpStatusCode.Forbidden, facebook.StatusCode);
        var google = await guest.Http.GetAsync($"/api/auth/guest/external/Google?slug={org.LocationSlug}", Ct);
        Assert.Equal(HttpStatusCode.Redirect, google.StatusCode);
        Assert.Equal("accounts.google.com", google.Headers.Location!.Host);
    }

    [Fact]
    public async Task Unconfigured_providers_are_not_offered_even_when_the_capability_is_on()
    {
        var org = await api.OrganizationAsync();
        var methods = MethodKeys((await Json(await api.CreateBrowser().Http.GetAsync($"/api/guest/{org.LocationSlug}", Ct))).GetProperty("access"));
        Assert.Equal(["email-password-sign-in"], methods);
    }

    [Fact]
    public async Task Email_sign_in_is_refused_where_it_is_disallowed()
    {
        var org = await api.OrganizationAsync();
        await SetLocationAsync(api, org, "email-password-sign-in", "Off");

        var response = await api.CreateBrowser().Http.PostAsJsonAsync("/api/auth/guest/register", new { email = Seed.UniqueEmail("guest"), password = Seed.Password, slug = org.LocationSlug }, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("method_not_allowed", (await Json(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Capability_change_during_a_visit_applies_to_the_next_request()
    {
        var org = await api.OrganizationAsync();
        var guest = api.CreateBrowser();
        await guest.Http.PostAsJsonAsync($"/api/guest/{org.LocationSlug}/session", new { table = (string?)null }, Ct);
        Assert.True((await Json(await guest.Http.GetAsync($"/api/guest/{org.LocationSlug}", Ct))).GetProperty("access").GetProperty("viewMenu").GetBoolean());

        await SetLocationAsync(api, org, "view-menu", "Off");

        Assert.False((await Json(await guest.Http.GetAsync($"/api/guest/{org.LocationSlug}", Ct))).GetProperty("access").GetProperty("viewMenu").GetBoolean());
    }
}
