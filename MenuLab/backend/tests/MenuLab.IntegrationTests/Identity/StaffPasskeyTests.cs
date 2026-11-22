using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MenuLab.IntegrationTests.Infrastructure;

namespace MenuLab.IntegrationTests.Identity;

public class StaffPasskeyTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private static async Task<HttpResponseMessage> PasskeySignInAsync(TestClient browser, SoftwareAuthenticator authenticator)
    {
        var options = await (await browser.Http.PostAsync("/api/auth/staff/passkey/request-options", null, Ct)).Content.ReadAsStringAsync(Ct);
        return await browser.Http.PostAsJsonAsync("/api/auth/staff/passkey/signin", new { credentialJson = authenticator.Get(options) }, Ct);
    }

    [Fact]
    public async Task Register_sign_in_and_remove_a_passkey()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);
        using var authenticator = new SoftwareAuthenticator();

        // Register.
        var creationOptions = await (await owner.Http.PostAsync("/api/auth/staff/passkeys/creation-options", null, Ct)).Content.ReadAsStringAsync(Ct);
        var registered = await owner.Http.PostAsJsonAsync("/api/auth/staff/passkeys", new { credentialJson = authenticator.Create(creationOptions), name = "Laptop" }, Ct);
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        var passkeyId = (await Json(registered)).GetProperty("id").GetString()!;

        // Listed.
        var list = await Json(await owner.Http.GetAsync("/api/auth/staff/passkeys", Ct));
        Assert.Equal("Laptop", list.EnumerateArray().Single().GetProperty("name").GetString());

        // Passkey sign-in in a fresh browser, without a password.
        var fresh = api.CreateBrowser();
        var signIn = await PasskeySignInAsync(fresh, authenticator);
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        Assert.Equal(org.OwnerId, (await Json(await fresh.Http.GetAsync("/api/auth/staff/me", Ct))).GetProperty("id").GetGuid());

        // Removed passkeys can no longer be used.
        Assert.Equal(HttpStatusCode.NoContent, (await owner.Http.DeleteAsync($"/api/auth/staff/passkeys/{passkeyId}", Ct)).StatusCode);
        var afterRemoval = await PasskeySignInAsync(api.CreateBrowser(), authenticator);
        Assert.Equal(HttpStatusCode.Unauthorized, afterRemoval.StatusCode);
    }

    [Fact]
    public async Task Unknown_passkey_cannot_sign_in()
    {
        using var stranger = new SoftwareAuthenticator();
        var response = await PasskeySignInAsync(api.CreateBrowser(), stranger);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
