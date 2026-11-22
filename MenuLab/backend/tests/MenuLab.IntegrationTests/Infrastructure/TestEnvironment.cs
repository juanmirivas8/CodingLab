using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using MenuLab.Api.Infrastructure;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(MenuLab.IntegrationTests.Infrastructure.TestEnvironment))]

namespace MenuLab.IntegrationTests.Infrastructure;

/// <summary>
/// Shared services for the whole test run: SQL Server with the MenuLab dacpac deployed, and Mailpit to receive email.
/// <list type="bullet">
/// <item>Default: Testcontainers through the rootless Podman socket.</item>
/// <item>Fallback: <c>MENULAB_TEST_CONNECTION_STRING</c> (e.g. compose SQL Server, database <c>MenuLab_Tests</c>) and the compose
/// Mailpit on localhost:1025/8025 (override with <c>MENULAB_TEST_SMTP_PORT</c> / <c>MENULAB_TEST_MAILPIT_URL</c>).</item>
/// </list>
/// </summary>
public sealed class TestEnvironment : IAsyncLifetime
{
    private const string SqlImage = "mcr.microsoft.com/mssql/server:2022-latest";
    private const string MailpitImage = "docker.io/axllent/mailpit:latest";
    private MsSqlContainer? _sql;
    private IContainer? _mailpit;

    public string ConnectionString { get; private set; } = "";
    public string SmtpHost { get; private set; } = "localhost";
    public int SmtpPort { get; private set; } = 1025;
    public Uri MailpitUrl { get; private set; } = new("http://localhost:8025");

    public async ValueTask InitializeAsync()
    {
        var overrideConnectionString = Environment.GetEnvironmentVariable("MENULAB_TEST_CONNECTION_STRING");
        if (!string.IsNullOrWhiteSpace(overrideConnectionString))
        {
            ConnectionString = overrideConnectionString;
            if (int.TryParse(Environment.GetEnvironmentVariable("MENULAB_TEST_SMTP_PORT"), out var port)) SmtpPort = port;
            if (Environment.GetEnvironmentVariable("MENULAB_TEST_MAILPIT_URL") is { Length: > 0 } url) MailpitUrl = new Uri(url);
        }
        else
        {
            UsePodmanSocketWhenAvailable();
            _sql = new MsSqlBuilder(SqlImage).Build();
            _mailpit = new ContainerBuilder(MailpitImage)
                .WithPortBinding(1025, assignRandomHostPort: true)
                .WithPortBinding(8025, assignRandomHostPort: true)
                .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(8025).ForPath("/livez")))
                .Build();
            await Task.WhenAll(_sql.StartAsync(), _mailpit.StartAsync());

            ConnectionString = new SqlConnectionStringBuilder(_sql.GetConnectionString()) { InitialCatalog = "MenuLab" }.ConnectionString;
            SmtpHost = _mailpit.Hostname;
            SmtpPort = _mailpit.GetMappedPublicPort(1025);
            MailpitUrl = new Uri($"http://{_mailpit.Hostname}:{_mailpit.GetMappedPublicPort(8025)}");
        }

        DacpacDeployer.Deploy(ConnectionString);
    }

    public async ValueTask DisposeAsync()
    {
        if (_sql is not null) await _sql.DisposeAsync();
        if (_mailpit is not null) await _mailpit.DisposeAsync();
    }

    /// <summary>Points Testcontainers at the rootless Podman socket unless DOCKER_HOST is already set.</summary>
    private static void UsePodmanSocketWhenAvailable()
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DOCKER_HOST")))
            return;

        var runtimeDir = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") ?? $"/run/user/{Environment.GetEnvironmentVariable("UID") ?? "1000"}";
        var socket = Path.Combine(runtimeDir, "podman", "podman.sock");
        if (!File.Exists(socket))
            return;

        Environment.SetEnvironmentVariable("DOCKER_HOST", $"unix://{socket}");
        // Ryuk (the reaper container) needs a privileged socket mount that rootless Podman does not allow.
        Environment.SetEnvironmentVariable("TESTCONTAINERS_RYUK_DISABLED", "true");
    }
}
