using MenuLab.IntegrationTests.Infrastructure;
using MenuLab.SharedKernel;
using MenuLab.SharedKernel.Persistence;
using MenuLab.SharedKernel.Tenancy;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MenuLab.IntegrationTests.SharedKernel;

/// <summary>
/// Exercises the tenant query filter and the SaveChanges guard with a test-only entity. The probe table lives in a
/// <c>test</c> schema created here, outside the SQL project, because it is test scaffolding rather than app schema.
/// </summary>
public class TenantIsolationTests(TestEnvironment database) : IAsyncLifetime
{
    private ServiceProvider _services = null!;

    public async ValueTask InitializeAsync()
    {
        await using (var connection = new SqlConnection(database.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new SqlCommand("""
                IF SCHEMA_ID('test') IS NULL EXEC('CREATE SCHEMA [test]');
                IF OBJECT_ID('test.TenantProbe') IS NULL
                    CREATE TABLE [test].[TenantProbe] ([Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY, [OrganizationId] UNIQUEIDENTIFIER NOT NULL, [Name] NVARCHAR(100) NOT NULL);
                """, connection);
            await command.ExecuteNonQueryAsync();
        }

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:MenuLab"] = database.ConnectionString })
            .Build();
        _services = new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddModuleDbContext<ProbeDbContext>()
            .BuildServiceProvider();
    }

    public ValueTask DisposeAsync() => _services.DisposeAsync();

    private (ProbeDbContext Db, ITenantContext Tenant, IServiceScope Scope) NewScope(Guid? organizationId)
    {
        var scope = _services.CreateScope();
        var tenant = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        if (organizationId is { } id)
            tenant.SetTenant(id);
        return (scope.ServiceProvider.GetRequiredService<ProbeDbContext>(), tenant, scope);
    }

    [Fact]
    public async Task Insert_is_stamped_with_the_current_organization()
    {
        var orgA = Ids.New();
        var (db, _, scope) = NewScope(orgA);
        using var _ = scope;
        var probe = new TenantProbe { Id = Ids.New(), Name = "stamped" };

        db.Probes.Add(probe);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.Equal(orgA, probe.OrganizationId);
    }

    [Fact]
    public async Task Write_with_mismatched_organization_is_rejected()
    {
        var (db, _, scope) = NewScope(Ids.New());
        using var _ = scope;

        db.Probes.Add(new TenantProbe { Id = Ids.New(), OrganizationId = Ids.New(), Name = "foreign" });

        await Assert.ThrowsAsync<TenantIsolationException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Write_without_tenant_context_is_rejected()
    {
        var (db, _, scope) = NewScope(null);
        using var _ = scope;

        db.Probes.Add(new TenantProbe { Id = Ids.New(), OrganizationId = Ids.New(), Name = "no tenant" });

        await Assert.ThrowsAsync<TenantIsolationException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Queries_only_see_rows_of_the_current_organization()
    {
        var orgA = Ids.New();
        var orgB = Ids.New();
        var idB = Ids.New();
        foreach (var (org, id) in new[] { (orgA, Ids.New()), (orgB, idB) })
        {
            var (writer, _, s) = NewScope(org);
            using (s)
            {
                writer.Probes.Add(new TenantProbe { Id = id, Name = "row" });
                await writer.SaveChangesAsync(TestContext.Current.CancellationToken);
            }
        }

        var (db, _, scope) = NewScope(orgA);
        using var _ = scope;

        var visible = await db.Probes.ToListAsync(TestContext.Current.CancellationToken);
        Assert.All(visible, p => Assert.Equal(orgA, p.OrganizationId));
        Assert.Null(await db.Probes.FirstOrDefaultAsync(p => p.Id == idB, TestContext.Current.CancellationToken));
        Assert.NotNull(await db.Probes.IgnoreQueryFilters([TenantQueryFilters.FilterName]).FirstOrDefaultAsync(p => p.Id == idB, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Moving_a_row_to_another_organization_is_rejected()
    {
        var orgA = Ids.New();
        var (db, _, scope) = NewScope(orgA);
        using var _ = scope;
        var probe = new TenantProbe { Id = Ids.New(), Name = "mine" };
        db.Probes.Add(probe);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        db.Entry(probe).Property(p => p.OrganizationId).CurrentValue = Ids.New();

        await Assert.ThrowsAsync<TenantIsolationException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    public sealed class TenantProbe : ITenantOwned
    {
        public Guid Id { get; set; }
        public Guid OrganizationId { get; set; }
        public string Name { get; set; } = "";
    }

    public sealed class ProbeDbContext(DbContextOptions<ProbeDbContext> options, ITenantContext tenant) : DbContext(options)
    {
        private Guid? CurrentOrganizationId => tenant.OrganizationId;

        public DbSet<TenantProbe> Probes => Set<TenantProbe>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<TenantProbe>().ToTable("TenantProbe", "test");
            modelBuilder.ApplyTenantQueryFilters(() => CurrentOrganizationId);
        }
    }
}
