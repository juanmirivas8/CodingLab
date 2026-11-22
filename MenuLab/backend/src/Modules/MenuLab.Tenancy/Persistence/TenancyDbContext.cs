using MenuLab.SharedKernel.Persistence;
using MenuLab.SharedKernel.Tenancy;
using MenuLab.Tenancy.Domain;
using Microsoft.EntityFrameworkCore;

namespace MenuLab.Tenancy.Persistence;

/// <summary>Data access for the <c>tenancy</c> schema. The schema itself is owned by MenuLab.Database.</summary>
internal sealed class TenancyDbContext(DbContextOptions<TenancyDbContext> options, ITenantContext tenant) : DbContext(options)
{
    public const string Schema = "tenancy";

    private Guid? CurrentOrganizationId => tenant.OrganizationId;

    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<Table> Tables => Set<Table>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TenancyDbContext).Assembly);
        modelBuilder.ApplyTenantQueryFilters(() => CurrentOrganizationId);
    }
}
