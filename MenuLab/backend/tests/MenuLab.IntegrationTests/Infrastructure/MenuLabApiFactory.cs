using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace MenuLab.IntegrationTests.Infrastructure;

/// <summary>The real API host wired to the test database and Mailpit. The dacpac is deployed by <see cref="TestEnvironment"/>.</summary>
public class MenuLabApiFactory(TestEnvironment environment) : WebApplicationFactory<Program>
{
    public TestEnvironment Environment { get; } = environment;

    /// <summary>Extra configuration for a test (e.g. external provider credentials).</summary>
    public Dictionary<string, string?> Settings { get; } = new();

    /// <summary>Whether to register the test-only <see cref="FakeExternalHandler"/> provider.</summary>
    public bool UseFakeExternalProvider { get; init; } = true;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        // UseSetting (not ConfigureAppConfiguration) so values are visible while Program registers services.
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:MenuLab"] = Environment.ConnectionString,
            ["Database:DeployDacpacOnStartup"] = "false",
            ["Email:SmtpHost"] = Environment.SmtpHost,
            ["Email:SmtpPort"] = Environment.SmtpPort.ToString(),
            ["App:PublicBaseUrl"] = "http://localhost:4280",
        };
        foreach (var (key, value) in Settings)
            settings[key] = value;
        foreach (var (key, value) in settings)
            builder.UseSetting(key, value);
        if (UseFakeExternalProvider)
            builder.ConfigureTestServices(services => services.AddFakeExternalProvider());
    }

    /// <summary>A browser-like client: keeps its own cookies and sends the antiforgery header on unsafe requests.</summary>
    public TestClient CreateBrowser()
    {
        var cookies = new CookieContainer();
        var http = CreateDefaultClient(new Uri("http://localhost"), new AntiforgeryHandler(cookies), new CookieContainerHandler(cookies));
        return new TestClient(http, cookies);
    }
}

public sealed record TestClient(HttpClient Http, CookieContainer Cookies)
{
    public string? Cookie(string name) => Cookies.GetCookies(new Uri("http://localhost")).FirstOrDefault(c => c.Name == name)?.Value;
}

/// <summary>Fetches <c>/api/antiforgery</c> before each unsafe request and echoes the XSRF-TOKEN cookie in X-XSRF-TOKEN, as Angular does.</summary>
internal sealed class AntiforgeryHandler(CookieContainer cookies) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method != HttpMethod.Get && request.Method != HttpMethod.Head && !request.Headers.Contains("X-XSRF-TOKEN") && !request.Options.TryGetValue(SkipAntiforgery, out _))
        {
            using var tokenRequest = new HttpRequestMessage(HttpMethod.Get, new Uri(request.RequestUri!, "/api/antiforgery"));
            using var _ = await base.SendAsync(tokenRequest, cancellationToken);
            var token = cookies.GetCookies(request.RequestUri!).FirstOrDefault(c => c.Name == "XSRF-TOKEN")?.Value;
            if (token is not null)
                request.Headers.Add("X-XSRF-TOKEN", token);
        }
        return await base.SendAsync(request, cancellationToken);
    }

    public static readonly HttpRequestOptionsKey<bool> SkipAntiforgery = new("skip-antiforgery");
}
