using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MenuLab.IntegrationTests.Infrastructure;

namespace MenuLab.IntegrationTests.Identity;

public class GuestAccountTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    /// <summary>Runs the guest social sign-in round trip with the fake provider; returns the final redirect.</summary>
    private static async Task<Uri> SocialSignInAsync(TestClient guest, string sub, string? slug = null, string? table = null, string? email = null)
    {
        var query = $"fake_sub={sub}&fake_email={email ?? Seed.UniqueEmail("social")}&fake_verified=true";
        if (slug is not null) query += $"&slug={slug}";
        if (table is not null) query += $"&table={Uri.EscapeDataString(table)}";
        var challenge = await guest.Http.GetAsync($"/api/auth/guest/external/Fake?{query}", Ct);
        var callback = await guest.Http.GetAsync(challenge.Headers.Location, Ct);
        return callback.Headers.Location!;
    }

    private static async Task<Guid> GuestIdAsync(TestClient guest) =>
        (await Json(await guest.Http.GetAsync("/api/auth/guest/me", Ct))).GetProperty("id").GetGuid();

    [Fact]
    public async Task Register_with_email_sends_verification_and_signs_in_unverified()
    {
        var email = Seed.UniqueEmail("guest");
        var guest = api.CreateBrowser();

        var register = await guest.Http.PostAsJsonAsync("/api/auth/guest/register", new { email, password = Seed.Password }, Ct);

        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        Assert.False((await Json(await guest.Http.GetAsync("/api/auth/guest/me", Ct))).GetProperty("emailConfirmed").GetBoolean());

        var mail = await api.Environment.WaitForMessageAsync(email, "verify");
        var confirm = await guest.Http.PostAsJsonAsync("/api/auth/guest/email/confirm", new { userId = Guid.Parse(mail.Query("uid")), token = mail.Query("token") }, Ct);
        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);
        Assert.True((await Json(await guest.Http.GetAsync("/api/auth/guest/me", Ct))).GetProperty("emailConfirmed").GetBoolean());
    }

    [Fact]
    public async Task Forgotten_password_sends_a_single_use_link_and_answers_the_same_for_unknown_emails()
    {
        var email = Seed.UniqueEmail("guest");
        var guest = api.CreateBrowser();
        await guest.Http.PostAsJsonAsync("/api/auth/guest/register", new { email, password = Seed.Password }, Ct);

        var known = await guest.Http.PostAsJsonAsync("/api/auth/guest/password/forgot", new { email }, Ct);
        var unknown = await guest.Http.PostAsJsonAsync("/api/auth/guest/password/forgot", new { email = Seed.UniqueEmail("nobody") }, Ct);
        Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
        Assert.Equal(known.StatusCode, unknown.StatusCode);

        var mail = await api.Environment.WaitForMessageAsync(email, "reset");
        var reset = new { userId = Guid.Parse(mail.Query("uid")), token = mail.Query("token"), newPassword = "my new guest password" };
        Assert.Equal(HttpStatusCode.NoContent, (await guest.Http.PostAsJsonAsync("/api/auth/guest/password/reset", reset, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await guest.Http.PostAsJsonAsync("/api/auth/guest/password/reset", reset, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.CreateBrowser().Http.PostAsJsonAsync("/api/auth/guest/signin", new { email, password = "my new guest password" }, Ct)).StatusCode);
    }

    [Fact]
    public async Task First_social_sign_in_creates_a_linked_guest_account_and_later_ones_reuse_it()
    {
        var sub = Guid.NewGuid().ToString();
        var first = api.CreateBrowser();
        await SocialSignInAsync(first, sub);
        var firstId = await GuestIdAsync(first);
        var me = await Json(await first.Http.GetAsync("/api/auth/guest/me", Ct));
        Assert.Equal(["Fake"], me.GetProperty("logins").EnumerateArray().Select(l => l.GetString()));
        Assert.True(me.GetProperty("emailConfirmed").GetBoolean());

        var second = api.CreateBrowser();
        await SocialSignInAsync(second, sub);
        Assert.Equal(firstId, await GuestIdAsync(second));
    }

    [Fact]
    public async Task Same_guest_account_is_used_at_two_organizations()
    {
        var orgA = await api.OrganizationAsync();
        var orgB = await api.OrganizationAsync();
        var sub = Guid.NewGuid().ToString();
        var guest = api.CreateBrowser();

        await guest.Http.PostAsJsonAsync($"/api/guest/{orgA.LocationSlug}/session", new { table = (string?)null }, Ct);
        await SocialSignInAsync(guest, sub, orgA.LocationSlug);
        var idAtA = await GuestIdAsync(guest);

        var elsewhere = api.CreateBrowser();
        await elsewhere.Http.PostAsJsonAsync($"/api/guest/{orgB.LocationSlug}/session", new { table = (string?)null }, Ct);
        await SocialSignInAsync(elsewhere, sub, orgB.LocationSlug);

        Assert.Equal(idAtA, await GuestIdAsync(elsewhere));
        var sessionAtB = await Json(await elsewhere.Http.GetAsync($"/api/guest/{orgB.LocationSlug}/session", Ct));
        Assert.True(sessionAtB.GetProperty("session").GetProperty("signedIn").GetBoolean());
    }

    [Fact]
    public async Task Upgrade_mid_visit_keeps_location_and_table()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);
        var table = await Json(await owner.Http.PostAsJsonAsync($"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}/tables", new { label = "12" }, Ct));
        var guest = api.CreateBrowser();
        var anonymous = (await Json(await guest.Http.PostAsJsonAsync($"/api/guest/{org.LocationSlug}/session", new { table = "12" }, Ct))).GetProperty("session");
        Assert.False(anonymous.GetProperty("signedIn").GetBoolean());

        var back = await SocialSignInAsync(guest, Guid.NewGuid().ToString(), org.LocationSlug, "12");

        Assert.Equal($"/v/{org.LocationSlug}/t/12", back.OriginalString);
        var session = (await Json(await guest.Http.GetAsync($"/api/guest/{org.LocationSlug}/session", Ct))).GetProperty("session");
        Assert.Equal(anonymous.GetProperty("id").GetGuid(), session.GetProperty("id").GetGuid());
        Assert.Equal(table.GetProperty("id").GetGuid(), session.GetProperty("tableId").GetGuid());
        Assert.True(session.GetProperty("signedIn").GetBoolean());
    }

    [Fact]
    public async Task Upgrade_by_registering_with_email_keeps_the_session()
    {
        var org = await api.OrganizationAsync();
        var guest = api.CreateBrowser();
        var anonymous = (await Json(await guest.Http.PostAsJsonAsync($"/api/guest/{org.LocationSlug}/session", new { table = (string?)null }, Ct))).GetProperty("session");

        await guest.Http.PostAsJsonAsync("/api/auth/guest/register", new { email = Seed.UniqueEmail("guest"), password = Seed.Password, slug = org.LocationSlug }, Ct);

        var session = (await Json(await guest.Http.GetAsync($"/api/guest/{org.LocationSlug}/session", Ct))).GetProperty("session");
        Assert.Equal(anonymous.GetProperty("id").GetGuid(), session.GetProperty("id").GetGuid());
        Assert.True(session.GetProperty("signedIn").GetBoolean());
    }

    [Fact]
    public async Task Sign_out_ends_the_guest_sign_in()
    {
        var guest = api.CreateBrowser();
        await guest.Http.PostAsJsonAsync("/api/auth/guest/register", new { email = Seed.UniqueEmail("guest"), password = Seed.Password }, Ct);

        await guest.Http.PostAsync("/api/auth/guest/signout", null, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.Http.GetAsync("/api/auth/guest/me", Ct)).StatusCode);
    }

    [Fact]
    public async Task Deleting_the_account_removes_it_and_a_later_social_sign_in_creates_a_new_one()
    {
        var sub = Guid.NewGuid().ToString();
        var guest = api.CreateBrowser();
        await SocialSignInAsync(guest, sub);
        var oldId = await GuestIdAsync(guest);

        Assert.Equal(HttpStatusCode.NoContent, (await guest.Http.DeleteAsync("/api/auth/guest/me", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.Http.GetAsync("/api/auth/guest/me", Ct)).StatusCode);

        var again = api.CreateBrowser();
        await SocialSignInAsync(again, sub);
        Assert.NotEqual(oldId, await GuestIdAsync(again));
    }
}
