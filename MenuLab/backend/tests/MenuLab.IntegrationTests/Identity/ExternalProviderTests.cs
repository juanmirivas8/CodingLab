using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MenuLab.Identity.Domain;
using MenuLab.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace MenuLab.IntegrationTests.Identity;

public class ExternalProviderTests(TestEnvironment environment, ApiFixture api) : IClassFixture<ApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private static string[] Names(JsonElement array) => array.EnumerateArray().Select(e => e.GetString()!).ToArray();

    [Fact]
    public async Task Unconfigured_providers_are_neither_registered_nor_listed()
    {
        await using var factory = new MenuLabApiFactory(environment) { UseFakeExternalProvider = false };
        var client = factory.CreateBrowser();

        var providers = await Json(await client.Http.GetAsync("/api/auth/providers", Ct));
        Assert.Empty(Names(providers.GetProperty("staff")));
        Assert.Empty(Names(providers.GetProperty("guest")));

        var schemes = factory.Services.GetRequiredService<IAuthenticationSchemeProvider>();
        foreach (var name in new[] { "Google", "Microsoft", "Facebook", "Apple" })
            Assert.Null(await schemes.GetSchemeAsync(name));

        Assert.Equal(HttpStatusCode.NotFound, (await client.Http.GetAsync("/api/auth/staff/external/Google", Ct)).StatusCode);
    }

    [Fact]
    public async Task Configured_providers_are_listed_for_their_audiences_only()
    {
        await using var factory = new MenuLabApiFactory(environment) { UseFakeExternalProvider = false };
        factory.Settings["Authentication:Google:ClientId"] = "test-client";
        factory.Settings["Authentication:Google:ClientSecret"] = "test-secret";
        factory.Settings["Authentication:Facebook:AppId"] = "test-app";
        factory.Settings["Authentication:Facebook:AppSecret"] = "test-secret";
        var client = factory.CreateBrowser();

        var providers = await Json(await client.Http.GetAsync("/api/auth/providers", Ct));

        Assert.Equal(["Google"], Names(providers.GetProperty("staff")));
        Assert.Equal(["Google", "Facebook"], Names(providers.GetProperty("guest")));
        var challenge = await client.Http.GetAsync("/api/auth/staff/external/Google", Ct);
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        Assert.Equal("accounts.google.com", challenge.Headers.Location!.Host);
        Assert.Equal(HttpStatusCode.NotFound, (await client.Http.GetAsync("/api/auth/staff/external/Facebook", Ct)).StatusCode);
    }

    [Fact]
    public async Task Unlinked_staff_external_login_gets_no_access()
    {
        var browser = api.CreateBrowser();

        var challenge = await browser.Http.GetAsync($"/api/auth/staff/external/Fake?fake_sub={Guid.NewGuid()}&fake_email={Seed.UniqueEmail("ext")}", Ct);
        var callback = await browser.Http.GetAsync(challenge.Headers.Location, Ct);

        Assert.Equal("/admin/signin?error=no_staff_account", callback.Headers.Location!.OriginalString);
        Assert.Null(browser.Cookie("menulab.staff"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.Http.GetAsync("/api/auth/staff/me", Ct)).StatusCode);
    }

    [Fact]
    public async Task Linked_staff_external_login_signs_in()
    {
        var org = await api.OrganizationAsync();
        var sub = Guid.NewGuid().ToString();
        using (var scope = api.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<StaffUser>>();
            var owner = await users.FindByIdAsync(org.OwnerId.ToString());
            Assert.True((await users.AddLoginAsync(owner!, new UserLoginInfo(FakeExternalHandler.Name, sub, "Fake"))).Succeeded);
        }
        var browser = api.CreateBrowser();

        var challenge = await browser.Http.GetAsync($"/api/auth/staff/external/Fake?fake_sub={sub}&fake_email=someone-else@example.test", Ct);
        var callback = await browser.Http.GetAsync(challenge.Headers.Location, Ct);

        Assert.Equal("/admin", callback.Headers.Location!.OriginalString);
        var me = await Json(await browser.Http.GetAsync("/api/auth/staff/me", Ct));
        Assert.Equal(org.OwnerId, me.GetProperty("id").GetGuid());
    }
}
