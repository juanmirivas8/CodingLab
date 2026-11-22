using System.Net;
using System.Text.Json;
using MenuLab.IntegrationTests.Infrastructure;

namespace MenuLab.IntegrationTests.Tenancy;

public class SuspensionTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    [Fact]
    public async Task Platform_admin_suspension_is_recorded_and_blocks_staff_and_guests_until_reinstated()
    {
        var org = await api.OrganizationAsync();
        var (adminId, adminEmail) = await api.PlatformAdminAsync();
        var admin = await api.StaffBrowserAsync(adminEmail);
        var guest = api.CreateBrowser();
        Assert.Equal(HttpStatusCode.OK, (await guest.Http.GetAsync($"/api/guest/{org.LocationSlug}", Ct)).StatusCode);

        var suspend = await admin.Http.PostAsync($"/api/platform/organizations/{org.OrganizationId}/suspend", null, Ct);
        Assert.Equal(HttpStatusCode.NoContent, suspend.StatusCode);

        // Recorded with who and when.
        var listed = (await Json(await admin.Http.GetAsync("/api/platform/organizations", Ct))).EnumerateArray()
            .Single(o => o.GetProperty("id").GetGuid() == org.OrganizationId);
        Assert.True(listed.GetProperty("isSuspended").GetBoolean());
        Assert.Equal(adminId, listed.GetProperty("suspendedBy").GetGuid());
        Assert.True(listed.GetProperty("suspendedAt").GetDateTimeOffset() > DateTimeOffset.UtcNow.AddMinutes(-1));

        // Staff sign-in refused with a "suspended" message; guest page unavailable.
        var signIn = await api.CreateBrowser().SignInStaffAsync(org.OwnerEmail);
        Assert.Equal(HttpStatusCode.Forbidden, signIn.StatusCode);
        Assert.Equal("organization_suspended", (await Json(signIn)).GetProperty("code").GetString());
        var guestPage = await guest.Http.GetAsync($"/api/guest/{org.LocationSlug}", Ct);
        Assert.Equal(HttpStatusCode.NotFound, guestPage.StatusCode);
        Assert.Equal("unavailable", (await Json(guestPage)).GetProperty("code").GetString());

        // Reinstated: everything works again with data intact.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.Http.PostAsync($"/api/platform/organizations/{org.OrganizationId}/reinstate", null, Ct)).StatusCode);
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);
        Assert.Equal(1, (await Json(await owner.Http.GetAsync($"/api/orgs/{org.OrganizationId}/locations", Ct))).GetArrayLength());
        Assert.Equal(HttpStatusCode.OK, (await guest.Http.GetAsync($"/api/guest/{org.LocationSlug}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Staff_already_signed_in_lose_access_when_their_organization_is_suspended()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);
        var (_, adminEmail) = await api.PlatformAdminAsync();
        var admin = await api.StaffBrowserAsync(adminEmail);

        await admin.Http.PostAsync($"/api/platform/organizations/{org.OrganizationId}/suspend", null, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, (await owner.Http.GetAsync($"/api/orgs/{org.OrganizationId}/locations", Ct)).StatusCode);
    }

    [Fact]
    public async Task Only_platform_admins_can_suspend()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);

        var response = await owner.Http.PostAsync($"/api/platform/organizations/{org.OrganizationId}/suspend", null, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Deactivated_location_is_unavailable_to_guests_but_visible_to_staff_as_inactive()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);

        await owner.Http.PostAsync($"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}/deactivate", null, Ct);

        Assert.Equal(HttpStatusCode.NotFound, (await api.CreateBrowser().Http.GetAsync($"/api/guest/{org.LocationSlug}", Ct)).StatusCode);
        var location = await Json(await owner.Http.GetAsync($"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}", Ct));
        Assert.False(location.GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task Deactivated_brand_makes_all_its_locations_unavailable()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);

        await owner.Http.PostAsync($"/api/orgs/{org.OrganizationId}/brands/{org.BrandId}/deactivate", null, Ct);
        Assert.Equal(HttpStatusCode.NotFound, (await api.CreateBrowser().Http.GetAsync($"/api/guest/{org.LocationSlug}", Ct)).StatusCode);

        await owner.Http.PostAsync($"/api/orgs/{org.OrganizationId}/brands/{org.BrandId}/reactivate", null, Ct);
        Assert.Equal(HttpStatusCode.OK, (await api.CreateBrowser().Http.GetAsync($"/api/guest/{org.LocationSlug}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Staff_with_a_role_in_another_active_organization_can_still_sign_in()
    {
        var orgA = await api.OrganizationAsync();
        var orgB = await api.OrganizationAsync();
        await api.AssignAsync(orgA.OwnerId, MenuLab.Identity.Domain.StaffRole.OrgAdmin, MenuLab.Identity.Domain.ScopeType.Organization, orgB.OrganizationId, orgB.OrganizationId);
        var (_, adminEmail) = await api.PlatformAdminAsync();
        var admin = await api.StaffBrowserAsync(adminEmail);

        await admin.Http.PostAsync($"/api/platform/organizations/{orgA.OrganizationId}/suspend", null, Ct);

        Assert.Equal(HttpStatusCode.OK, (await api.CreateBrowser().SignInStaffAsync(orgA.OwnerEmail)).StatusCode);
    }
}
