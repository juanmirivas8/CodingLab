using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MenuLab.IntegrationTests.Infrastructure;

namespace MenuLab.IntegrationTests.Identity;

public class StaffPasswordTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Response body without the per-request traceId, so two responses can be compared for equality.</summary>
    private static async Task<string> Body(HttpResponseMessage response) =>
        System.Text.RegularExpressions.Regex.Replace(await response.Content.ReadAsStringAsync(), "\"traceId\":\"[^\"]*\"", "\"traceId\":\"-\"");

    [Fact]
    public async Task Valid_credentials_sign_in_to_the_back_office()
    {
        var org = await api.OrganizationAsync();
        var browser = api.CreateBrowser();

        var response = await browser.SignInStaffAsync(org.OwnerEmail);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(browser.Cookie("menulab.staff"));
        var me = JsonDocument.Parse(await Body(await browser.Http.GetAsync("/api/auth/staff/me", Ct))).RootElement;
        Assert.Equal(org.OrganizationId, me.GetProperty("organizations")[0].GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Lockout_after_five_failures_without_revealing_whether_the_email_exists()
    {
        var org = await api.OrganizationAsync();
        var browser = api.CreateBrowser();

        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await browser.SignInStaffAsync(org.OwnerEmail, "wrong password!!")).StatusCode);

        // Correct password is now refused, with exactly the same answer as for an unknown email.
        var locked = await browser.SignInStaffAsync(org.OwnerEmail);
        var unknown = await browser.SignInStaffAsync(Seed.UniqueEmail("nobody"));

        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(await Body(unknown), await Body(locked));
        Assert.Null(browser.Cookie("menulab.staff"));
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_get_the_same_response()
    {
        var org = await api.OrganizationAsync();

        var wrong = await api.CreateBrowser().SignInStaffAsync(org.OwnerEmail, "not the password");
        var unknown = await api.CreateBrowser().SignInStaffAsync(Seed.UniqueEmail("nobody"));

        Assert.Equal(wrong.StatusCode, unknown.StatusCode);
        Assert.Equal(await Body(wrong), await Body(unknown));
    }

    [Fact]
    public async Task Password_reset_link_is_emailed_works_once_and_the_answer_is_the_same_for_unknown_emails()
    {
        var org = await api.OrganizationAsync();
        var browser = api.CreateBrowser();

        var known = await browser.Http.PostAsJsonAsync("/api/auth/staff/password/forgot", new { email = org.OwnerEmail }, Ct);
        var unknownEmail = Seed.UniqueEmail("nobody");
        var unknown = await browser.Http.PostAsJsonAsync("/api/auth/staff/password/forgot", new { email = unknownEmail }, Ct);
        Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
        Assert.Equal(known.StatusCode, unknown.StatusCode);
        Assert.Equal(await Body(known), await Body(unknown));

        var mail = await api.Environment.WaitForMessageAsync(org.OwnerEmail, "reset");
        Assert.Equal(0, await api.Environment.CountMessagesAsync(unknownEmail));
        var reset = new { userId = Guid.Parse(mail.Query("uid")), token = mail.Query("token"), newPassword = "a brand new long password" };

        Assert.Equal(HttpStatusCode.NoContent, (await browser.Http.PostAsJsonAsync("/api/auth/staff/password/reset", reset, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.CreateBrowser().SignInStaffAsync(org.OwnerEmail, "a brand new long password")).StatusCode);

        // Single use: the same link cannot be used again.
        var again = await browser.Http.PostAsJsonAsync("/api/auth/staff/password/reset", reset with { newPassword = "yet another long password" }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
    }

    [Fact]
    public async Task Reset_rejects_passwords_shorter_than_twelve_characters()
    {
        var org = await api.OrganizationAsync();
        var browser = api.CreateBrowser();
        await browser.Http.PostAsJsonAsync("/api/auth/staff/password/forgot", new { email = org.OwnerEmail }, Ct);
        var mail = await api.Environment.WaitForMessageAsync(org.OwnerEmail, "reset");

        var response = await browser.Http.PostAsJsonAsync("/api/auth/staff/password/reset",
            new { userId = Guid.Parse(mail.Query("uid")), token = mail.Query("token"), newPassword = "short" }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("password", await Body(response));
    }

    [Fact]
    public async Task Sign_out_ends_the_staff_session()
    {
        var org = await api.OrganizationAsync();
        var browser = await api.StaffBrowserAsync(org.OwnerEmail);

        await browser.Http.PostAsync("/api/auth/staff/signout", null, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.Http.GetAsync("/api/auth/staff/me", Ct)).StatusCode);
    }
}
