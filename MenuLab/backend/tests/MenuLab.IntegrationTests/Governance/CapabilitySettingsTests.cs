using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MenuLab.Identity.Domain;
using MenuLab.IntegrationTests.Infrastructure;

namespace MenuLab.IntegrationTests.Governance;

public class CapabilitySettingsTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private static string OrgUrl(SeededOrg org) => $"/api/orgs/{org.OrganizationId}/capabilities";
    private static string BrandUrl(SeededOrg org, Guid? brand = null) => $"/api/orgs/{org.OrganizationId}/brands/{brand ?? org.BrandId}/capabilities";
    private static string LocationUrl(SeededOrg org, Guid? location = null) => $"/api/orgs/{org.OrganizationId}/locations/{location ?? org.LocationId}/capabilities";

    private static async Task<JsonElement> CapabilityAsync(TestClient client, string url, string key) =>
        (await Json(await client.Http.GetAsync(url, Ct))).GetProperty("capabilities").EnumerateArray().Single(c => c.GetProperty("key").GetString() == key);

    private static Task<HttpResponseMessage> SetAsync(TestClient client, string url, string key, string? value, bool locked = false) =>
        client.Http.PutAsJsonAsync($"{url}/{key}", new { value, locked }, Ct);

    private async Task<Guid> AddLocationAsync(TestClient owner, SeededOrg org)
    {
        var response = await owner.Http.PostAsJsonAsync($"/api/orgs/{org.OrganizationId}/brands/{org.BrandId}/locations", new { name = "Sibling", slug = $"sib-{Guid.NewGuid():N}"[..20] }, Ct);
        return (await Json(response)).GetProperty("id").GetGuid();
    }

    private async Task<TestClient> StaffAsync(SeededOrg org, StaffRole role, ScopeType scopeType, Guid scopeId)
    {
        var email = Seed.UniqueEmail(role.ToString().ToLowerInvariant());
        var id = await api.StaffUserAsync(email);
        await api.AssignAsync(id, role, scopeType, scopeId, org.OrganizationId);
        return await api.StaffBrowserAsync(email);
    }

    [Fact]
    public async Task Location_manager_sees_the_whole_catalog_with_descriptions_and_effective_values()
    {
        var org = await api.OrganizationAsync();
        var manager = await StaffAsync(org, StaffRole.LocationManager, ScopeType.Location, org.LocationId);

        var page = await Json(await manager.Http.GetAsync(LocationUrl(org), Ct));

        var capabilities = page.GetProperty("capabilities").EnumerateArray().ToList();
        Assert.Equal(6, capabilities.Count);
        Assert.All(capabilities, c =>
        {
            Assert.False(string.IsNullOrEmpty(c.GetProperty("description").GetString()));
            Assert.Equal("On", c.GetProperty("effective").GetString());
            Assert.Equal("Platform", c.GetProperty("source").GetString());
        });
        Assert.True(page.GetProperty("canEdit").GetBoolean());
        Assert.False(page.GetProperty("canLock").GetBoolean());
    }

    [Fact]
    public async Task Location_turns_a_capability_off_without_affecting_siblings_and_can_return_to_inherit()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);
        var sibling = await AddLocationAsync(owner, org);
        var manager = await StaffAsync(org, StaffRole.LocationManager, ScopeType.Location, org.LocationId);

        Assert.Equal(HttpStatusCode.NoContent, (await SetAsync(manager, LocationUrl(org), "facebook-sign-in", "Off")).StatusCode);
        Assert.Equal("Off", (await CapabilityAsync(manager, LocationUrl(org), "facebook-sign-in")).GetProperty("effective").GetString());
        Assert.Equal("On", (await CapabilityAsync(owner, LocationUrl(org, sibling), "facebook-sign-in")).GetProperty("effective").GetString());

        // Back to inherit: the Brand's setting applies again.
        await SetAsync(owner, BrandUrl(org), "facebook-sign-in", "Off");
        Assert.Equal(HttpStatusCode.NoContent, (await SetAsync(manager, LocationUrl(org), "facebook-sign-in", "On")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SetAsync(manager, LocationUrl(org), "facebook-sign-in", null)).StatusCode);
        var inherited = await CapabilityAsync(manager, LocationUrl(org), "facebook-sign-in");
        Assert.Equal("Off", inherited.GetProperty("effective").GetString());
        Assert.Equal("Brand", inherited.GetProperty("source").GetString());
    }

    [Fact]
    public async Task Organization_lock_applies_everywhere_and_refuses_changes_below()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);
        var manager = await StaffAsync(org, StaffRole.LocationManager, ScopeType.Location, org.LocationId);

        Assert.Equal(HttpStatusCode.NoContent, (await SetAsync(owner, OrgUrl(org), "anonymous-access", "Off", locked: true)).StatusCode);

        foreach (var url in new[] { BrandUrl(org), LocationUrl(org) })
        {
            var capability = await CapabilityAsync(owner, url, "anonymous-access");
            Assert.Equal("Off", capability.GetProperty("effective").GetString());
            Assert.Equal("Organization", capability.GetProperty("lockedBy").GetString());
            Assert.True(capability.GetProperty("isLockedAbove").GetBoolean());
        }
        var refusedAtLocation = await SetAsync(manager, LocationUrl(org), "anonymous-access", "On");
        var refusedAtBrand = await SetAsync(owner, BrandUrl(org), "anonymous-access", "On");
        Assert.Equal(HttpStatusCode.Conflict, refusedAtLocation.StatusCode);
        Assert.Equal("locked", (await Json(refusedAtLocation)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.Conflict, refusedAtBrand.StatusCode);
    }

    [Fact]
    public async Task Existing_lower_setting_is_kept_but_overridden_while_locked_and_returns_when_unlocked()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);
        await SetAsync(owner, LocationUrl(org), "anonymous-access", "On");

        await SetAsync(owner, OrgUrl(org), "anonymous-access", "Off", locked: true);
        var whileLocked = await CapabilityAsync(owner, LocationUrl(org), "anonymous-access");
        Assert.Equal("On", whileLocked.GetProperty("setting").GetString());
        Assert.True(whileLocked.GetProperty("isSettingOverridden").GetBoolean());
        Assert.Equal("Off", whileLocked.GetProperty("effective").GetString());

        await SetAsync(owner, OrgUrl(org), "anonymous-access", "Off", locked: false);
        var unlocked = await CapabilityAsync(owner, LocationUrl(org), "anonymous-access");
        Assert.Equal("On", unlocked.GetProperty("effective").GetString());
        Assert.Equal("Location", unlocked.GetProperty("source").GetString());
        Assert.False(unlocked.GetProperty("isSettingOverridden").GetBoolean());
    }

    [Fact]
    public async Task Brand_lock_within_an_unlocked_organization_shows_its_source_and_lock()
    {
        var org = await api.OrganizationAsync();
        var brandManager = await StaffAsync(org, StaffRole.BrandManager, ScopeType.Brand, org.BrandId);
        var manager = await StaffAsync(org, StaffRole.LocationManager, ScopeType.Location, org.LocationId);
        await SetAsync(brandManager, LocationUrl(org), "apple-sign-in", "Off");

        Assert.Equal(HttpStatusCode.NoContent, (await SetAsync(brandManager, BrandUrl(org), "apple-sign-in", "On", locked: true)).StatusCode);

        var shown = await CapabilityAsync(manager, LocationUrl(org), "apple-sign-in");
        Assert.Equal("On", shown.GetProperty("effective").GetString());
        Assert.Equal("Brand", shown.GetProperty("source").GetString());
        Assert.Equal("Pizza Roma", shown.GetProperty("sourceName").GetString());
        Assert.Equal("Brand", shown.GetProperty("lockedBy").GetString());
        Assert.Equal("Pizza Roma", shown.GetProperty("lockedByName").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await SetAsync(manager, LocationUrl(org), "apple-sign-in", "Off")).StatusCode);
    }

    [Fact]
    public async Task Disabling_the_last_entry_method_is_rejected_naming_the_location()
    {
        var org = await api.OrganizationAsync();
        var manager = await StaffAsync(org, StaffRole.LocationManager, ScopeType.Location, org.LocationId);
        // No social providers are configured in the test host, so only anonymous access and email/password count.
        Assert.Equal(HttpStatusCode.NoContent, (await SetAsync(manager, LocationUrl(org), "email-password-sign-in", "Off")).StatusCode);

        var rejected = await SetAsync(manager, LocationUrl(org), "anonymous-access", "Off");

        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        var problem = await Json(rejected);
        Assert.Equal("no_way_in", problem.GetProperty("code").GetString());
        Assert.Contains("Centro", problem.GetProperty("title").GetString());
        Assert.Equal("On", (await CapabilityAsync(manager, LocationUrl(org), "anonymous-access")).GetProperty("effective").GetString());
    }

    [Fact]
    public async Task Organization_change_is_checked_against_every_active_location()
    {
        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);
        var sibling = await AddLocationAsync(owner, org);
        await SetAsync(owner, LocationUrl(org, sibling), "email-password-sign-in", "Off");
        await SetAsync(owner, LocationUrl(org), "email-password-sign-in", "On");

        // Turning anonymous access off for the whole Organization would leave the sibling with no way in.
        var rejected = await SetAsync(owner, OrgUrl(org), "anonymous-access", "Off");
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        Assert.Contains("Sibling", (await Json(rejected)).GetProperty("title").GetString());

        // Once the sibling is deactivated it no longer counts.
        await owner.Http.PostAsync($"/api/orgs/{org.OrganizationId}/locations/{sibling}/deactivate", null, Ct);
        Assert.Equal(HttpStatusCode.NoContent, (await SetAsync(owner, OrgUrl(org), "anonymous-access", "Off")).StatusCode);
    }

    [Fact]
    public async Task Locking_is_audited_with_level_capability_old_and_new_state_actor_and_time()
    {
        var org = await api.OrganizationAsync();
        var bmEmail = Seed.UniqueEmail("bm");
        var bmId = await api.StaffUserAsync(bmEmail);
        await api.AssignAsync(bmId, StaffRole.BrandManager, ScopeType.Brand, org.BrandId, org.OrganizationId);
        var brandManager = await api.StaffBrowserAsync(bmEmail);
        var before = DateTimeOffset.UtcNow.AddMinutes(-1);

        await SetAsync(brandManager, BrandUrl(org), "apple-sign-in", "On", locked: true);

        var owner = await api.StaffBrowserAsync(org.OwnerEmail);
        var entry = (await Json(await owner.Http.GetAsync($"/api/orgs/{org.OrganizationId}/capabilities/audit", Ct))).EnumerateArray().Single();
        Assert.Equal("Brand", entry.GetProperty("scopeType").GetString());
        Assert.Equal(org.BrandId, entry.GetProperty("scopeId").GetGuid());
        Assert.Equal("apple-sign-in", entry.GetProperty("capabilityKey").GetString());
        Assert.Equal(JsonValueKind.Null, entry.GetProperty("oldValue").ValueKind);
        Assert.False(entry.GetProperty("oldIsLocked").GetBoolean());
        Assert.Equal("On", entry.GetProperty("newValue").GetString());
        Assert.True(entry.GetProperty("newIsLocked").GetBoolean());
        Assert.Equal(bmId, entry.GetProperty("changedBy").GetGuid());
        Assert.True(entry.GetProperty("changedAt").GetDateTimeOffset() > before);
    }

    [Fact]
    public async Task Only_roles_that_manage_a_level_change_its_settings_and_locations_cannot_lock()
    {
        var org = await api.OrganizationAsync();
        var staff = await StaffAsync(org, StaffRole.Staff, ScopeType.Location, org.LocationId);
        var manager = await StaffAsync(org, StaffRole.LocationManager, ScopeType.Location, org.LocationId);

        Assert.Equal(HttpStatusCode.Forbidden, (await SetAsync(staff, LocationUrl(org), "view-menu", "Off")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SetAsync(manager, BrandUrl(org), "view-menu", "Off")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SetAsync(manager, OrgUrl(org), "view-menu", "Off")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SetAsync(manager, LocationUrl(org), "view-menu", "Off", locked: true)).StatusCode);
    }

    [Fact]
    public async Task New_organization_starts_with_platform_defaults_and_nothing_locked()
    {
        var visitor = api.CreateBrowser();
        var signup = await Json(await visitor.Http.PostAsJsonAsync("/api/signup", new
        {
            organizationName = $"Defaults {Guid.NewGuid():N}"[..17], singleVenue = true,
            locale = new { defaultLanguage = "es", supportedLanguages = new[] { "es" }, currency = "EUR", timeZone = "Europe/Madrid", taxDisplayMode = "TaxInclusive" },
            ownerEmail = Seed.UniqueEmail("defaults"), ownerPassword = Seed.Password,
        }, Ct));
        var orgId = signup.GetProperty("organizationId").GetGuid();

        foreach (var url in new[] { $"/api/orgs/{orgId}/brands/{signup.GetProperty("brandId").GetGuid()}/capabilities", $"/api/orgs/{orgId}/locations/{signup.GetProperty("locationId").GetGuid()}/capabilities" })
        {
            var page = await Json(await visitor.Http.GetAsync(url, Ct));
            Assert.True(page.GetProperty("canEdit").GetBoolean());
            Assert.All(page.GetProperty("capabilities").EnumerateArray(), c =>
            {
                Assert.Equal(c.GetProperty("platformDefault").GetString(), c.GetProperty("effective").GetString());
                Assert.Equal("Platform", c.GetProperty("source").GetString());
                Assert.False(c.GetProperty("isLockedAbove").GetBoolean());
                Assert.Equal(JsonValueKind.Null, c.GetProperty("setting").ValueKind);
            });
        }
    }
}
