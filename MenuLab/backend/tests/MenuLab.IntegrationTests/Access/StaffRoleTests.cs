using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MenuLab.Identity.Access;
using MenuLab.Identity.Domain;
using MenuLab.IntegrationTests.Infrastructure;
using MenuLab.SharedKernel.Tenancy;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;

namespace MenuLab.IntegrationTests.Access;

public class StaffRoleTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private async Task<(Guid Id, string Email)> StaffAsync(StaffRole role, ScopeType scopeType, Guid scopeId, Guid orgId)
    {
        var email = Seed.UniqueEmail(role.ToString().ToLowerInvariant());
        var id = await api.StaffUserAsync(email);
        await api.AssignAsync(id, role, scopeType, scopeId, orgId);
        return (id, email);
    }

    private async Task<Guid> AddLocationAsync(TestClient owner, SeededOrg org, Guid brandId, string name)
    {
        var response = await owner.Http.PostAsJsonAsync($"/api/orgs/{org.OrganizationId}/brands/{brandId}/locations", new { name, slug = $"{name.ToLowerInvariant()}-{Guid.NewGuid():N}"[..24] }, Ct);
        return (await Json(response)).GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task Assigning_a_role_at_the_wrong_level_is_rejected_by_the_service_and_the_database()
    {
        var org = await api.OrganizationAsync();
        var userId = await api.StaffUserAsync(Seed.UniqueEmail("wrong"));
        using var scope = api.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ITenantContext>().SetTenant(org.OrganizationId);

        var result = await scope.ServiceProvider.GetRequiredService<IStaffAccess>()
            .AssignAsync(userId, StaffRole.BrandManager, ScopeType.Location, org.LocationId, org.OrganizationId, null, Ct);
        Assert.False(result.IsSuccess);

        // The SQL project's check constraint refuses it too, should anything bypass the service.
        await using var connection = new SqlConnection(api.Environment.ConnectionString);
        await connection.OpenAsync(Ct);
        var insert = new SqlCommand($"""
            INSERT INTO [identity].[RoleAssignments] ([Id], [StaffUserId], [Role], [ScopeType], [ScopeId], [OrganizationId], [CreatedAt])
            VALUES (NEWID(), '{userId}', N'BrandManager', N'Location', '{org.LocationId}', '{org.OrganizationId}', SYSDATETIMEOFFSET())
            """, connection);
        var error = await Assert.ThrowsAsync<SqlException>(() => insert.ExecuteNonQueryAsync(Ct));
        Assert.Contains("CK_RoleAssignments_RoleLevel", error.Message);
    }

    [Fact]
    public async Task The_only_org_owner_cannot_remove_their_own_owner_role()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);
        var staff = await Json(await owner.Http.GetAsync($"/api/orgs/{org.OrganizationId}/staff", Ct));
        var ownRole = staff.EnumerateArray().Single(a => a.GetProperty("role").GetString() == "OrgOwner").GetProperty("id").GetGuid();

        var refused = await owner.Http.DeleteAsync($"/api/orgs/{org.OrganizationId}/role-assignments/{ownRole}", Ct);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("last_owner", (await Json(refused)).GetProperty("code").GetString());

        // With a second owner appointed, it works.
        await StaffAsync(StaffRole.OrgOwner, ScopeType.Organization, org.OrganizationId, org.OrganizationId);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.Http.DeleteAsync($"/api/orgs/{org.OrganizationId}/role-assignments/{ownRole}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Org_admin_cannot_remove_an_owner()
    {
        var org = await api.OrganizationAsync();
        var (_, adminEmail) = await StaffAsync(StaffRole.OrgAdmin, ScopeType.Organization, org.OrganizationId, org.OrganizationId);
        await StaffAsync(StaffRole.OrgOwner, ScopeType.Organization, org.OrganizationId, org.OrganizationId); // not the last owner
        var admin = await api.StaffBrowserAsync(adminEmail);
        var ownerRole = (await Json(await admin.Http.GetAsync($"/api/orgs/{org.OrganizationId}/staff", Ct))).EnumerateArray()
            .First(a => a.GetProperty("role").GetString() == "OrgOwner");
        Assert.False(ownerRole.GetProperty("canRemove").GetBoolean());

        var response = await admin.Http.DeleteAsync($"/api/orgs/{org.OrganizationId}/role-assignments/{ownerRole.GetProperty("id").GetGuid()}", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Location_manager_invites_staff_but_cannot_grant_a_higher_role()
    {
        var org = await api.OrganizationAsync();
        var (_, managerEmail) = await StaffAsync(StaffRole.LocationManager, ScopeType.Location, org.LocationId, org.OrganizationId);
        var manager = await api.StaffBrowserAsync(managerEmail);

        var staff = await manager.Http.PostAsJsonAsync($"/api/orgs/{org.OrganizationId}/invitations", new { email = Seed.UniqueEmail("new"), role = "Staff", scopeId = org.LocationId }, Ct);
        var brandManager = await manager.Http.PostAsJsonAsync($"/api/orgs/{org.OrganizationId}/invitations", new { email = Seed.UniqueEmail("new"), role = "BrandManager", scopeId = org.BrandId }, Ct);

        Assert.Equal(HttpStatusCode.Created, staff.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, brandManager.StatusCode);
    }

    [Fact]
    public async Task Staff_is_read_only()
    {
        var org = await api.OrganizationAsync();
        var (_, staffEmail) = await StaffAsync(StaffRole.Staff, ScopeType.Location, org.LocationId, org.OrganizationId);
        var staff = await api.StaffBrowserAsync(staffEmail);

        Assert.Equal(HttpStatusCode.OK, (await staff.Http.GetAsync($"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}", Ct)).StatusCode);
        var change = await staff.Http.PutAsJsonAsync($"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}", new { name = "Renamed" }, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, change.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.Http.PostAsJsonAsync($"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}/tables", new { label = "1" }, Ct)).StatusCode);
    }

    [Fact]
    public async Task Manager_of_two_locations_can_manage_both_and_no_other()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);
        var y = await AddLocationAsync(owner, org, org.BrandId, "Y");
        var z = await AddLocationAsync(owner, org, org.BrandId, "Z");
        var (managerId, managerEmail) = await StaffAsync(StaffRole.LocationManager, ScopeType.Location, org.LocationId, org.OrganizationId);
        await api.AssignAsync(managerId, StaffRole.LocationManager, ScopeType.Location, y, org.OrganizationId);
        var manager = await api.StaffBrowserAsync(managerEmail);

        foreach (var location in new[] { org.LocationId, y })
            Assert.Equal(HttpStatusCode.OK, (await manager.Http.PutAsJsonAsync($"/api/orgs/{org.OrganizationId}/locations/{location}", new { name = "Managed" }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.Http.PutAsJsonAsync($"/api/orgs/{org.OrganizationId}/locations/{z}", new { name = "Managed" }, Ct)).StatusCode);

        var visible = (await Json(await manager.Http.GetAsync($"/api/orgs/{org.OrganizationId}/locations", Ct))).EnumerateArray().Select(l => l.GetProperty("id").GetGuid());
        Assert.Equal(new[] { org.LocationId, y }.Order(), visible.Order());
    }

    [Fact]
    public async Task Brand_manager_sees_all_locations_of_their_brand_and_none_of_other_brands()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);
        var second = await AddLocationAsync(owner, org, org.BrandId, "Second");
        var otherBrand = (await Json(await owner.Http.PostAsJsonAsync($"/api/orgs/{org.OrganizationId}/brands",
            new { name = "Other", localeDefaults = new { defaultLanguage = "en", supportedLanguages = new[] { "en" }, currency = "USD", timeZone = "America/New_York", taxDisplayMode = "TaxExclusive" } }, Ct))).GetProperty("id").GetGuid();
        await AddLocationAsync(owner, org, otherBrand, "Elsewhere");
        var (_, bmEmail) = await StaffAsync(StaffRole.BrandManager, ScopeType.Brand, org.BrandId, org.OrganizationId);
        var brandManager = await api.StaffBrowserAsync(bmEmail);

        var locations = (await Json(await brandManager.Http.GetAsync($"/api/orgs/{org.OrganizationId}/locations", Ct))).EnumerateArray().Select(l => l.GetProperty("id").GetGuid());
        var brands = (await Json(await brandManager.Http.GetAsync($"/api/orgs/{org.OrganizationId}/brands", Ct))).EnumerateArray().Select(b => b.GetProperty("id").GetGuid());

        Assert.Equal(new[] { org.LocationId, second }.Order(), locations.Order());
        Assert.Equal([org.BrandId], brands);
        Assert.Equal(HttpStatusCode.Forbidden, (await brandManager.Http.GetAsync($"/api/orgs/{org.OrganizationId}/brands/{otherBrand}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Staff_in_two_organizations_choose_one_and_see_only_its_data()
    {
        var orgA = await api.OrganizationAsync();
        var orgB = await api.OrganizationAsync();
        await api.AssignAsync(orgA.OwnerId, StaffRole.OrgAdmin, ScopeType.Organization, orgB.OrganizationId, orgB.OrganizationId);
        var staff = await api.StaffBrowserAsync(orgA.OwnerEmail);

        var orgs = (await Json(await staff.Http.GetAsync("/api/auth/staff/me", Ct))).GetProperty("organizations").EnumerateArray().Select(o => o.GetProperty("id").GetGuid());
        Assert.Equal(new[] { orgA.OrganizationId, orgB.OrganizationId }.Order(), orgs.Order());

        var inA = (await Json(await staff.Http.GetAsync($"/api/orgs/{orgA.OrganizationId}/locations", Ct))).EnumerateArray().Select(l => l.GetProperty("id").GetGuid());
        var inB = (await Json(await staff.Http.GetAsync($"/api/orgs/{orgB.OrganizationId}/locations", Ct))).EnumerateArray().Select(l => l.GetProperty("id").GetGuid());
        Assert.Equal([orgA.LocationId], inA);
        Assert.Equal([orgB.LocationId], inB);
    }

    [Fact]
    public async Task Platform_admin_without_a_role_in_the_organization_cannot_edit_its_locations()
    {
        var org = await api.OrganizationAsync();
        var (_, adminEmail) = await api.PlatformAdminAsync();
        var admin = await api.StaffBrowserAsync(adminEmail);

        var edit = await admin.Http.PutAsJsonAsync($"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}", new { name = "Platform edit" }, Ct);
        var read = await admin.Http.GetAsync($"/api/orgs/{org.OrganizationId}/brands", Ct);

        Assert.Equal(HttpStatusCode.NotFound, edit.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.Http.GetAsync("/api/platform/organizations", Ct)).StatusCode);
    }
}
