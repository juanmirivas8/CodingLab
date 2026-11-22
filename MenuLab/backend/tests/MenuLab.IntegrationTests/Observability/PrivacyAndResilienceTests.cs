using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MenuLab.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;

namespace MenuLab.IntegrationTests.Observability;

[Collection(nameof(TelemetryCollection))]
public class PrivacyAndResilienceTests(TestEnvironment environment)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task No_span_log_or_metric_contains_the_users_email_cookies_or_tokens()
    {
        await using var api = new TelemetryFactory(environment);
        var org = await api.OrganizationAsync();
        var guestEmail = Seed.UniqueEmail("private-guest");

        // A failed and a successful staff sign-in, back-office calls with cookies + antiforgery header, guest registration.
        var staff = api.CreateBrowser();
        await staff.SignInStaffAsync(org.OwnerEmail, "definitely wrong");
        await staff.SignInStaffAsync(org.OwnerEmail);
        await staff.Http.PutAsJsonAsync($"/api/orgs/{org.OrganizationId}/capabilities/view-menu", new { value = "Off", locked = false }, Ct);
        await staff.Http.GetAsync($"/api/auth/staff/me?email={Uri.EscapeDataString(org.OwnerEmail)}", Ct); // email in a query string
        var guest = api.CreateBrowser();
        await guest.Http.PostAsJsonAsync($"/api/guest/{org.LocationSlug}/session", new { table = (string?)null }, Ct);
        await guest.Http.PostAsJsonAsync("/api/auth/guest/register", new { email = guestEmail, password = Seed.Password, slug = org.LocationSlug }, Ct);

        var secrets = new[] { org.OwnerEmail, guestEmail }
            .Concat(staff.Cookies.GetAllCookies().Select(c => c.Value))
            .Concat(guest.Cookies.GetAllCookies().Select(c => c.Value))
            .Where(s => s.Length >= 8)
            .Distinct()
            .ToList();
        Assert.Contains(staff.Cookies.GetAllCookies(), c => c.Name == "menulab.staff");
        Assert.Contains(guest.Cookies.GetAllCookies(), c => c.Name == "XSRF-TOKEN");

        var recorded = new List<string>();
        foreach (var span in api.SpansSnapshot())
        {
            recorded.Add(span.DisplayName);
            recorded.AddRange(span.TagObjects.Select(t => $"{t.Key}={t.Value}"));
            recorded.AddRange(span.Events.Select(e => e.Name));
        }
        foreach (var log in api.LogsSnapshot())
        {
            recorded.Add(log.FormattedMessage ?? "");
            recorded.Add(log.Body ?? "");
            recorded.AddRange(log.Attributes?.Select(a => $"{a.Key}={a.Value}") ?? []);
            log.ForEachScope((scope, list) => { foreach (var s in scope) list.Add($"{s.Key}={s.Value}"); }, recorded);
        }
        api.Services.GetRequiredService<MeterProvider>().ForceFlush();
        lock (api.Metrics)
            foreach (var metric in api.Metrics)
                foreach (ref readonly var point in metric.GetMetricPoints())
                    foreach (var tag in point.Tags)
                        recorded.Add($"{tag.Key}={tag.Value}");

        Assert.NotEmpty(recorded);
        foreach (var secret in secrets)
            Assert.DoesNotContain(recorded, value => value.Contains(secret, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(recorded, value => value.StartsWith("client.address=", StringComparison.Ordinal) || value.StartsWith("user_agent.original=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Guest_and_back_office_flows_work_and_stay_fast_when_the_telemetry_backend_is_down()
    {
        await using var api = new MenuLabApiFactory(environment);
        api.Settings["OTEL_EXPORTER_OTLP_ENDPOINT"] = "http://127.0.0.1:9"; // nothing listens here
        var stopwatch = Stopwatch.StartNew();

        var org = await api.OrganizationAsync();
        var owner = await api.StaffBrowserAsync(org.OwnerEmail);
        Assert.Equal(HttpStatusCode.Created, (await owner.Http.PostAsJsonAsync($"/api/orgs/{org.OrganizationId}/locations/{org.LocationId}/tables", new { label = "1" }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.Http.PutAsJsonAsync($"/api/orgs/{org.OrganizationId}/capabilities/view-menu", new { value = "Off", locked = false }, Ct)).StatusCode);
        var guest = api.CreateBrowser();
        Assert.Equal(HttpStatusCode.OK, (await guest.Http.GetAsync($"/api/guest/{org.LocationSlug}?table=1", Ct)).StatusCode);
        var session = await guest.Http.PostAsJsonAsync($"/api/guest/{org.LocationSlug}/session", new { table = "1" }, Ct);
        Assert.Equal(HttpStatusCode.OK, session.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await guest.Http.PostAsJsonAsync("/api/auth/guest/register", new { email = Seed.UniqueEmail("g"), password = Seed.Password, slug = org.LocationSlug }, Ct)).StatusCode);

        // Exports are batched in the background with a 2 s timeout, so requests never wait for the collector.
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(20), $"Flows took {stopwatch.Elapsed}.");
        Assert.True(JsonDocument.Parse(await session.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("session").GetProperty("isNew").GetBoolean());
    }
}
