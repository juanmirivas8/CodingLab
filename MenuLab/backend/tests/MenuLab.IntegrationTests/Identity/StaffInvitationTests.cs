using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MenuLab.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;

namespace MenuLab.IntegrationTests.Identity;

public class StaffInvitationTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    /// <summary>Org Owner invites <paramref name="email"/> as Location Manager of the seeded Location; returns the emailed token.</summary>
    private async Task<(SeededOrg Org, string Token)> InviteAsync(string email, SeededOrg? existingOrg = null)
    {
        var org = existingOrg ?? await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);
        var created = await owner.Http.PostAsJsonAsync($"/api/orgs/{org.OrganizationId}/invitations",
            new { email, role = "LocationManager", scopeId = org.LocationId }, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var mail = await api.Environment.WaitForMessageAsync(email, "invited");
        return (org, mail.Query("token"));
    }

    private static async Task AssertLocationManagerAsync(TestClient browser, SeededOrg org)
    {
        var me = await Json(await browser.Http.GetAsync("/api/auth/staff/me", Ct));
        var role = me.GetProperty("organizations").EnumerateArray().Single(o => o.GetProperty("id").GetGuid() == org.OrganizationId)
            .GetProperty("roles").EnumerateArray().Single();
        Assert.Equal("LocationManager", role.GetProperty("role").GetString());
        Assert.Equal(org.LocationId, role.GetProperty("scopeId").GetGuid());
    }

    [Fact]
    public async Task Accept_as_new_user_with_a_password()
    {
        var email = Seed.UniqueEmail("invitee");
        var (org, token) = await InviteAsync(email);
        var invitee = api.CreateBrowser();

        var info = await Json(await invitee.Http.GetAsync($"/api/invitations/{token}", Ct));
        Assert.False(info.GetProperty("accountExists").GetBoolean());
        Assert.Equal("LocationManager", info.GetProperty("role").GetString());

        var accept = await invitee.Http.PostAsJsonAsync($"/api/invitations/{token}/accept", new { password = Seed.Password }, Ct);

        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);
        await AssertLocationManagerAsync(invitee, org);
        await AssertLocationManagerAsync(await api.StaffBrowserAsync(email), org);
    }

    [Fact]
    public async Task Accept_as_new_user_by_linking_an_external_account()
    {
        var email = Seed.UniqueEmail("invitee");
        var (org, token) = await InviteAsync(email);
        var invitee = api.CreateBrowser();

        var challenge = await invitee.Http.GetAsync($"/api/auth/staff/external/Fake?invitation={token}&fake_sub={Guid.NewGuid()}&fake_email={email}", Ct);
        var callback = await invitee.Http.GetAsync(challenge.Headers.Location, Ct);

        Assert.Equal("/admin", callback.Headers.Location!.OriginalString);
        await AssertLocationManagerAsync(invitee, org);
    }

    [Fact]
    public async Task Accept_as_new_user_then_register_a_passkey()
    {
        var email = Seed.UniqueEmail("invitee");
        var (org, token) = await InviteAsync(email);
        var invitee = api.CreateBrowser();
        using var authenticator = new SoftwareAuthenticator();

        Assert.Equal(HttpStatusCode.OK, (await invitee.Http.PostAsJsonAsync($"/api/invitations/{token}/accept", new { password = (string?)null }, Ct)).StatusCode);
        var options = await (await invitee.Http.PostAsync("/api/auth/staff/passkeys/creation-options", null, Ct)).Content.ReadAsStringAsync(Ct);
        var registered = await invitee.Http.PostAsJsonAsync("/api/auth/staff/passkeys", new { credentialJson = authenticator.Create(options) }, Ct);
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);

        var fresh = api.CreateBrowser();
        var request = await (await fresh.Http.PostAsync("/api/auth/staff/passkey/request-options", null, Ct)).Content.ReadAsStringAsync(Ct);
        Assert.Equal(HttpStatusCode.OK, (await fresh.Http.PostAsJsonAsync("/api/auth/staff/passkey/signin", new { credentialJson = authenticator.Get(request) }, Ct)).StatusCode);
        await AssertLocationManagerAsync(fresh, org);
    }

    [Fact]
    public async Task Accept_as_existing_staff_adds_the_role_to_the_existing_account()
    {
        var otherOrg = await api.OrganizationAsync();
        var (org, token) = await InviteAsync(otherOrg.OwnerEmail);

        // Not signed in as the invited account: refused.
        var anonymous = await api.CreateBrowser().Http.PostAsJsonAsync($"/api/invitations/{token}/accept", new { password = "whatever-long-password" }, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var existing = await api.StaffBrowserAsync(otherOrg.OwnerEmail);
        var accept = await existing.Http.PostAsJsonAsync($"/api/invitations/{token}/accept", new { password = (string?)null }, Ct);

        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);
        Assert.Equal(otherOrg.OwnerId, (await Json(accept)).GetProperty("staffUserId").GetGuid());
        var me = await Json(await existing.Http.GetAsync("/api/auth/staff/me", Ct));
        Assert.Equal(2, me.GetProperty("organizations").GetArrayLength());
        await AssertLocationManagerAsync(existing, org);
    }

    [Fact]
    public async Task Invitation_is_usable_once()
    {
        var email = Seed.UniqueEmail("invitee");
        var (_, token) = await InviteAsync(email);
        await api.CreateBrowser().Http.PostAsJsonAsync($"/api/invitations/{token}/accept", new { password = Seed.Password }, Ct);

        var again = await api.CreateBrowser().Http.PostAsJsonAsync($"/api/invitations/{token}/accept", new { password = Seed.Password }, Ct);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Expired_invitation_is_refused_and_a_new_one_can_be_sent()
    {
        var email = Seed.UniqueEmail("invitee");
        var (org, token) = await InviteAsync(email);
        await using (var connection = new SqlConnection(api.Environment.ConnectionString))
        {
            await connection.OpenAsync(Ct);
            // Simulate an invitation created 8 days ago.
            await new SqlCommand($"UPDATE [identity].[StaffInvitations] SET [CreatedAt] = DATEADD(day, -8, [CreatedAt]), [ExpiresAt] = DATEADD(day, -8, [ExpiresAt]) WHERE [Email] = N'{email}'", connection).ExecuteNonQueryAsync(Ct);
        }
        var invitee = api.CreateBrowser();

        Assert.Equal(HttpStatusCode.Gone, (await invitee.Http.GetAsync($"/api/invitations/{token}", Ct)).StatusCode);
        var accept = await invitee.Http.PostAsJsonAsync($"/api/invitations/{token}/accept", new { password = Seed.Password }, Ct);
        Assert.Equal(HttpStatusCode.Gone, accept.StatusCode);
        Assert.Equal("invitation_expired", (await Json(accept)).GetProperty("code").GetString());

        // The inviter sends a new one, which works.
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);
        await owner.Http.PostAsJsonAsync($"/api/orgs/{org.OrganizationId}/invitations", new { email, role = "Staff", scopeId = org.LocationId }, Ct);
        var fresh = await api.Environment.WaitForMessageAsync(email, "invited");
        Assert.NotEqual(token, fresh.Query("token"));
        Assert.Equal(HttpStatusCode.OK, (await invitee.Http.PostAsJsonAsync($"/api/invitations/{fresh.Query("token")}/accept", new { password = Seed.Password }, Ct)).StatusCode);
    }
}
