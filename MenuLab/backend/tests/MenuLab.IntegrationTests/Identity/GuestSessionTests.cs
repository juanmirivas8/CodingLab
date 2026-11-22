using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MenuLab.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;

namespace MenuLab.IntegrationTests.Identity;

public class GuestSessionTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private static async Task<JsonElement> StartAsync(TestClient guest, string slug, string? table = null)
    {
        var response = await guest.Http.PostAsJsonAsync($"/api/guest/{slug}/session", new { table }, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await Json(response)).GetProperty("session");
    }

    private async Task<int> SessionCountAsync(Guid locationId)
    {
        await using var connection = new SqlConnection(api.Environment.ConnectionString);
        await connection.OpenAsync(Ct);
        return (int)(await new SqlCommand($"SELECT COUNT(*) FROM [identity].[GuestSessions] WHERE [LocationId] = '{locationId}'", connection).ExecuteScalarAsync(Ct))!;
    }

    [Fact]
    public async Task Scanning_a_table_QR_code_creates_an_anonymous_session_bound_to_location_and_table()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);
        var table = await Json(await owner.Http.PostAsJsonAsync($"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}/tables", new { label = "12" }, Ct));
        var guest = api.CreateBrowser();

        var session = await StartAsync(guest, org.LocationSlug, "12");

        Assert.True(session.GetProperty("isNew").GetBoolean());
        Assert.False(session.GetProperty("signedIn").GetBoolean());
        Assert.Equal(org.LocationId, session.GetProperty("locationId").GetGuid());
        Assert.Equal(table.GetProperty("id").GetGuid(), session.GetProperty("tableId").GetGuid());
        Assert.NotNull(guest.Cookie($"menulab.gs.{org.LocationId:N}"));
    }

    [Fact]
    public async Task Returning_within_the_idle_window_resumes_the_same_session()
    {
        var org = await api.OrganizationAsync();
        var guest = api.CreateBrowser();

        var first = await StartAsync(guest, org.LocationSlug);
        var second = await StartAsync(guest, org.LocationSlug);

        Assert.Equal(first.GetProperty("id").GetGuid(), second.GetProperty("id").GetGuid());
        Assert.False(second.GetProperty("isNew").GetBoolean());
    }

    [Fact]
    public async Task Session_idle_for_more_than_four_hours_is_replaced_by_a_new_one()
    {
        var org = await api.OrganizationAsync();
        var guest = api.CreateBrowser();
        var first = await StartAsync(guest, org.LocationSlug);
        await using (var connection = new SqlConnection(api.Environment.ConnectionString))
        {
            await connection.OpenAsync(Ct);
            await new SqlCommand($"UPDATE [identity].[GuestSessions] SET [LastSeenAt] = DATEADD(minute, -241, SYSDATETIMEOFFSET()) WHERE [Id] = '{first.GetProperty("id").GetGuid()}'", connection).ExecuteNonQueryAsync(Ct);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await guest.Http.GetAsync($"/api/guest/{org.LocationSlug}/session", Ct)).StatusCode);
        var next = await StartAsync(guest, org.LocationSlug);

        Assert.NotEqual(first.GetProperty("id").GetGuid(), next.GetProperty("id").GetGuid());
        Assert.True(next.GetProperty("isNew").GetBoolean());
    }

    [Fact]
    public async Task Each_location_gets_its_own_session()
    {
        var orgA = await api.OrganizationAsync();
        var orgB = await api.OrganizationAsync();
        var guest = api.CreateBrowser();

        var atA = await StartAsync(guest, orgA.LocationSlug);
        var atB = await StartAsync(guest, orgB.LocationSlug);
        var backAtA = await StartAsync(guest, orgA.LocationSlug);

        Assert.NotEqual(atA.GetProperty("id").GetGuid(), atB.GetProperty("id").GetGuid());
        Assert.Equal(orgB.LocationId, atB.GetProperty("locationId").GetGuid());
        Assert.Equal(atA.GetProperty("id").GetGuid(), backAtA.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Session_cookie_of_one_location_cannot_be_replayed_at_another()
    {
        var orgA = await api.OrganizationAsync();
        var orgB = await api.OrganizationAsync();
        var guest = api.CreateBrowser();
        var atA = await StartAsync(guest, orgA.LocationSlug);

        // Copy A's cookie value under B's cookie name.
        guest.Cookies.Add(new Uri("http://localhost"), new Cookie($"menulab.gs.{orgB.LocationId:N}", guest.Cookie($"menulab.gs.{orgA.LocationId:N}")));
        var atB = await StartAsync(guest, orgB.LocationSlug);

        Assert.NotEqual(atA.GetProperty("id").GetGuid(), atB.GetProperty("id").GetGuid());
        Assert.True(atB.GetProperty("isNew").GetBoolean());
    }

    [Fact]
    public async Task Unavailable_location_creates_no_session_and_shows_unavailable()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);
        await owner.Http.PostAsync($"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}/deactivate", null, Ct);

        var response = await api.CreateBrowser().Http.PostAsJsonAsync($"/api/guest/{org.LocationSlug}/session", new { table = (string?)null }, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("unavailable", (await Json(response)).GetProperty("code").GetString());
        Assert.Equal(0, await SessionCountAsync(org.LocationId));
    }

    [Fact]
    public async Task Location_of_a_suspended_organization_creates_no_session()
    {
        var org = await api.OrganizationAsync();
        var (_, adminEmail) = await api.PlatformAdminAsync();
        var admin = await api.StaffBrowserAsync(adminEmail);
        await admin.Http.PostAsync($"/api/platform/organizations/{org.OrganizationId}/suspend", null, Ct);

        var response = await api.CreateBrowser().Http.PostAsJsonAsync($"/api/guest/{org.LocationSlug}/session", new { table = (string?)null }, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, await SessionCountAsync(org.LocationId));
    }

    [Fact]
    public async Task Unknown_table_is_not_found()
    {
        var org = await api.OrganizationAsync();
        var response = await api.CreateBrowser().Http.PostAsJsonAsync($"/api/guest/{org.LocationSlug}/session", new { table = "999" }, Ct);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
