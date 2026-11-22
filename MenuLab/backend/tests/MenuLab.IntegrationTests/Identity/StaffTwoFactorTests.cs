using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MenuLab.IntegrationTests.Infrastructure;
using OtpNet;

namespace MenuLab.IntegrationTests.Identity;

public class StaffTwoFactorTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private static string Code(string sharedKey, int stepOffset = 0) =>
        new Totp(Base32Encoding.ToBytes(sharedKey)).ComputeTotp(DateTime.UtcNow.AddSeconds(30 * stepOffset));

    private async Task<(SeededOrg Org, string SharedKey, string[] RecoveryCodes)> EnableTwoFactorAsync()
    {
        var org = await api.OrganizationAsync();
        var browser = await api.StaffBrowserAsync(org.OwnerEmail);
        var setup = await Json(await browser.Http.GetAsync("/api/auth/staff/2fa", Ct));
        var key = setup.GetProperty("sharedKey").GetString()!;
        Assert.StartsWith("otpauth://totp/", setup.GetProperty("authenticatorUri").GetString());

        var enabled = await browser.Http.PostAsJsonAsync("/api/auth/staff/2fa/enable", new { code = Code(key) }, Ct);
        Assert.Equal(HttpStatusCode.OK, enabled.StatusCode);
        var codes = (await Json(enabled)).GetProperty("recoveryCodes").EnumerateArray().Select(c => c.GetString()!).ToArray();
        Assert.Equal(10, codes.Length);
        return (org, key, codes);
    }

    [Fact]
    public async Task Enabling_requires_a_valid_code()
    {
        var org = await api.OrganizationAsync();
        var browser = await api.StaffBrowserAsync(org.OwnerEmail);
        await browser.Http.GetAsync("/api/auth/staff/2fa", Ct);

        var response = await browser.Http.PostAsJsonAsync("/api/auth/staff/2fa/enable", new { code = "000000" }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Sign_in_with_2fa_enabled_requires_a_valid_authenticator_code()
    {
        var (org, key, _) = await EnableTwoFactorAsync();
        var browser = api.CreateBrowser();

        var password = await browser.SignInStaffAsync(org.OwnerEmail);
        Assert.Equal("twoFactorRequired", (await Json(password)).GetProperty("status").GetString());
        Assert.Null(browser.Cookie("menulab.staff"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.Http.GetAsync("/api/auth/staff/me", Ct)).StatusCode);

        var wrong = await browser.Http.PostAsJsonAsync("/api/auth/staff/signin/2fa", new { code = "123456" }, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);

        // The enable step used the current time step; use the next one so the code is fresh.
        var right = await browser.Http.PostAsJsonAsync("/api/auth/staff/signin/2fa", new { code = Code(key, stepOffset: 1) }, Ct);
        Assert.Equal(HttpStatusCode.OK, right.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.Http.GetAsync("/api/auth/staff/me", Ct)).StatusCode);
    }

    [Fact]
    public async Task Recovery_code_signs_in_once()
    {
        var (org, _, codes) = await EnableTwoFactorAsync();

        var first = api.CreateBrowser();
        await first.SignInStaffAsync(org.OwnerEmail);
        var ok = await first.Http.PostAsJsonAsync("/api/auth/staff/signin/2fa", new { code = codes[0], isRecoveryCode = true }, Ct);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        var second = api.CreateBrowser();
        await second.SignInStaffAsync(org.OwnerEmail);
        var reused = await second.Http.PostAsJsonAsync("/api/auth/staff/signin/2fa", new { code = codes[0], isRecoveryCode = true }, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, reused.StatusCode);
    }

    [Fact]
    public async Task Second_step_without_a_password_step_is_refused()
    {
        var response = await api.CreateBrowser().Http.PostAsJsonAsync("/api/auth/staff/signin/2fa", new { code = "123456" }, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
