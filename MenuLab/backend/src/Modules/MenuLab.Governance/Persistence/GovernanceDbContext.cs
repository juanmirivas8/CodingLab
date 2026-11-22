using MenuLab.Governance.Domain;
using MenuLab.SharedKernel.Persistence;
using MenuLab.SharedKernel.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace MenuLab.Governance.Persistence;

/// <summary>Data access for the <c>governance</c> schema (owned by MenuLab.Database).</summary>
internal sealed class GovernanceDbContext(DbContextOptions<GovernanceDbContext> options, ITenantContext tenant) : DbContext(options)
{
    private Guid? CurrentOrganizationId => tenant.OrganizationId;

    public DbSet<CapabilitySetting> Settings => Set<CapabilitySetting>();
    public DbSet<CapabilityAuditEntry> AuditEntries => Set<CapabilityAuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("governance");

        modelBuilder.Entity<CapabilitySetting>(b =>
        {
            b.ToTable("CapabilitySettings");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.ScopeType).HasConversion<string>().HasMaxLength(20);
            b.Property(x => x.CapabilityKey).HasMaxLength(64);
            b.Property(x => x.Value).HasConversion<string>().HasMaxLength(3);
            b.HasIndex(x => new { x.ScopeType, x.ScopeId, x.CapabilityKey }).IsUnique();
        });

        modelBuilder.Entity<CapabilityAuditEntry>(b =>
        {
            b.ToTable("CapabilityAuditEntries");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.ScopeType).HasConversion<string>().HasMaxLength(20);
            b.Property(x => x.CapabilityKey).HasMaxLength(64);
            b.Property(x => x.OldValue).HasConversion<string>().HasMaxLength(3);
            b.Property(x => x.NewValue).HasConversion<string>().HasMaxLength(3);
        });

        modelBuilder.ApplyTenantQueryFilters(() => CurrentOrganizationId);
    }
}
