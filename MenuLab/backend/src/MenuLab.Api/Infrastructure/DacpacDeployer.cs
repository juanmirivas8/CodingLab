using Microsoft.Data.SqlClient;
using Microsoft.SqlServer.Dac;

namespace MenuLab.Api.Infrastructure;

/// <summary>
/// Publishes the MenuLab.Database dacpac with the same safety settings as <c>MenuLab.Local.publish.xml</c>
/// (block on data loss, never drop objects missing from the project). Used by the API in Development
/// and by the integration tests; containers and other environments publish with SqlPackage instead.
/// </summary>
public static class DacpacDeployer
{
    public static string DefaultDacpacPath => Path.Combine(AppContext.BaseDirectory, "Database", "MenuLab.Database.dacpac");

    public static void Deploy(string connectionString, string? dacpacPath = null, Action<string>? log = null)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        var databaseName = builder.InitialCatalog;
        if (string.IsNullOrWhiteSpace(databaseName))
            throw new InvalidOperationException("The connection string must name a database.");

        using var package = DacPackage.Load(dacpacPath ?? DefaultDacpacPath);
        var services = new DacServices(connectionString);
        if (log is not null)
            services.Message += (_, e) => log(e.Message.Message);

        services.Deploy(package, databaseName, upgradeExisting: true, new DacDeployOptions
        {
            BlockOnPossibleDataLoss = true,
            DropObjectsNotInSource = false,
            CreateNewDatabase = false,
        });
    }
}

internal static class DacpacDeployerExtensions
{
    /// <summary>Deploys the dacpac when <c>Database:DeployDacpacOnStartup</c> is true (Development on the host).</summary>
    public static void DeployDatabaseIfConfigured(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>("Database:DeployDacpacOnStartup"))
            return;

        var logger = app.Logger;
        logger.LogInformation("Deploying MenuLab.Database dacpac at start-up");
        DacpacDeployer.Deploy(app.Configuration.GetConnectionString("MenuLab")!, log: m => logger.LogDebug("DacFx: {Message}", m));
        logger.LogInformation("MenuLab.Database dacpac deployed");
    }
}
