using System.Net.Http.Json;
using MenuLab.IntegrationTests.Infrastructure;
using MenuLab.SharedKernel.Observability;

namespace MenuLab.IntegrationTests.Observability;

[Collection(nameof(TelemetryCollection))]
public class ApiTelemetryTests(TestEnvironment environment) : IAsyncLifetime
{
    private readonly TelemetryFactory _api = new(environment);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;
    public ValueTask DisposeAsync() => _api.DisposeAsync();

    private static Dictionary<string, object?> Tags(System.Diagnostics.Activity a) => a.TagObjects.ToDictionary(t => t.Key, t => t.Value);

    [Fact]
    public async Task Lockout_is_counted_as_a_locked_out_staff_sign_in()
    {
        var org = await _api.OrganizationAsync();
        var before = _api.Counter("menulab.sign_in.attempts", ("menulab.audience", "staff"), ("menulab.sign_in.outcome", SignInOutcomes.LockedOut));
        var browser = _api.CreateBrowser();

        for (var i = 0; i < 5; i++)
            await browser.SignInStaffAsync(org.OwnerEmail, "wrong password!!");
        await browser.SignInStaffAsync(org.OwnerEmail);

        var after = _api.Counter("menulab.sign_in.attempts", ("menulab.audience", "staff"), ("menulab.sign_in.outcome", SignInOutcomes.LockedOut));
        Assert.True(after - before >= 1);
        Assert.True(_api.Counter("menulab.sign_in.attempts", ("menulab.audience", "staff"), ("menulab.sign_in.outcome", SignInOutcomes.Failed)) >= 4);
    }

    [Fact]
    public async Task Guest_sign_in_and_anonymous_sessions_are_counted()
    {
        var org = await _api.OrganizationAsync();
        var guest = _api.CreateBrowser();

        await guest.Http.PostAsJsonAsync($"/api/guest/{org.LocationSlug}/session", new { table = (string?)null }, Ct);
        await guest.Http.PostAsJsonAsync("/api/auth/guest/signin", new { email = Seed.UniqueEmail("nobody"), password = "nope nope nope" }, Ct);

        Assert.Equal(1, _api.Counter("menulab.guest_sessions.created", (TelemetryTags.OrganizationId, org.OrganizationId.ToString())));
        Assert.True(_api.Counter("menulab.sign_in.attempts", ("menulab.audience", "guest"), ("menulab.sign_in.outcome", SignInOutcomes.Failed)) >= 1);
    }

    [Fact]
    public async Task Capability_changes_and_no_way_in_rejections_are_counted_per_organization()
    {
        var org = await _api.OrganizationAsync();
        var owner = await _api.StaffBrowserAsync(org.OwnerEmail);
        var url = $"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}/capabilities";

        await owner.Http.PutAsJsonAsync($"{url}/email-password-sign-in", new { value = "Off", locked = false }, Ct);
        await owner.Http.PutAsJsonAsync($"{url}/anonymous-access", new { value = "Off", locked = false }, Ct); // rejected

        var orgTag = (TelemetryTags.OrganizationId, org.OrganizationId.ToString());
        Assert.Equal(1, _api.Counter("menulab.capability_settings.changes", orgTag));
        Assert.Equal(1, _api.Counter("menulab.capability_settings.rejected_no_way_in", orgTag));
    }

    [Fact]
    public async Task Request_spans_carry_tenant_and_audience_and_requests_without_tenant_have_none()
    {
        var org = await _api.OrganizationAsync();
        var owner = await _api.StaffBrowserAsync(org.OwnerEmail);

        await owner.Http.GetAsync($"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}", Ct);
        await _api.CreateBrowser().Http.GetAsync($"/api/guest/{org.LocationSlug}", Ct);
        await _api.CreateBrowser().Http.GetAsync("/health", Ct);
        await _api.CreateBrowser().Http.GetAsync("/api/auth/providers", Ct);

        static string? PathOf(System.Diagnostics.Activity s) => s.TagObjects.FirstOrDefault(t => t.Key == "url.path").Value as string;
        var spans = (await _api.WaitForSpansAsync(
                s => PathOf(s) == $"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}",
                s => PathOf(s) == $"/api/guest/{org.LocationSlug}",
                s => PathOf(s) == "/api/auth/providers"))
            .Where(s => s.Kind == System.Diagnostics.ActivityKind.Server).ToList();
        var backOffice = spans.Single(s => Tags(s).GetValueOrDefault("url.path") as string == $"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}");
        Assert.Equal(org.OrganizationId.ToString(), Tags(backOffice)[TelemetryTags.OrganizationId]);
        Assert.Equal("staff", Tags(backOffice)[TelemetryTags.Audience]);

        var guestPage = spans.Single(s => Tags(s).GetValueOrDefault("url.path") as string == $"/api/guest/{org.LocationSlug}");
        Assert.Equal(org.LocationId.ToString(), Tags(guestPage)[TelemetryTags.LocationId]);
        Assert.Equal("anonymous", Tags(guestPage)[TelemetryTags.Audience]);

        Assert.DoesNotContain(spans, s => Tags(s).GetValueOrDefault("url.path") as string == "/health");
        var noTenant = spans.Last(s => Tags(s).GetValueOrDefault("url.path") as string == "/api/auth/providers");
        Assert.False(Tags(noTenant).ContainsKey(TelemetryTags.OrganizationId));
    }

    [Fact]
    public async Task Logs_are_structured_and_carry_trace_and_tenant_identifiers()
    {
        var org = await _api.OrganizationAsync();
        var owner = await _api.StaffBrowserAsync(org.OwnerEmail);

        await owner.Http.PutAsJsonAsync($"/api/orgs/{org.OrganizationId}/capabilities/view-menu", new { value = "Off", locked = false }, Ct);

        var record = _api.LogsSnapshot().Last(l => l.Attributes?.Any(a => a.Key == "CapabilityKey" && (a.Value as string) == "view-menu") == true);
        Assert.NotEqual(default, record.TraceId);
        Assert.NotEqual(default, record.SpanId);
        Assert.Contains(record.Attributes!, a => a.Key == "Level" && a.Value?.ToString() == "Organization");

        var scopeValues = new Dictionary<string, object?>();
        record.ForEachScope((scope, _) => { foreach (var item in scope) scopeValues[item.Key] = item.Value; }, (object?)null);
        Assert.Equal(org.OrganizationId.ToString(), scopeValues[TelemetryTags.OrganizationId]);
    }
}
