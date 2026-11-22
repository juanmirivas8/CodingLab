using System.Net;
using MenuLab.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;

namespace MenuLab.IntegrationTests;

public class SmokeTests(TestEnvironment database)
{
    [Fact]
    public async Task Dacpac_is_deployed_with_the_module_schemas()
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand("SELECT COUNT(*) FROM sys.schemas WHERE name IN ('tenancy', 'identity', 'governance')", connection);

        Assert.Equal(3, (int)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!);
    }

    [Fact]
    public async Task Health_endpoint_reports_healthy()
    {
        await using var factory = new MenuLabApiFactory(database);
        var response = await factory.CreateClient().GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Healthy", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }
}
