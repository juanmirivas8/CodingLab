using MenuLab.Identity.Domain;
using MenuLab.SharedKernel.Persistence;
using MenuLab.SharedKernel.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MenuLab.Identity.Persistence;

/// <summary>Staff Identity store (users, claims, logins, tokens, passkeys) plus role assignments and invitations.</summary>
internal sealed class StaffIdentityDbContext(DbContextOptions<StaffIdentityDbContext> options, ITenantContext tenant)
    : IdentityUserContext<StaffUser, Guid>(options)
{
    public const string Schema = "identity";

    private Guid? CurrentOrganizationId => tenant.OrganizationId;

    public DbSet<RoleAssignment> RoleAssignments => Set<RoleAssignment>();
    public DbSet<StaffInvitation> Invitations => Set<StaffInvitation>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);
        IdentityTables.Map<StaffUser>(builder, "Staff");

        builder.Entity<RoleAssignment>(b =>
        {
            b.ToTable("RoleAssignments");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Role).HasConversion<string>().HasMaxLength(30);
            b.Property(x => x.ScopeType).HasConversion<string>().HasMaxLength(20);
            b.HasOne<StaffUser>().WithMany().HasForeignKey(x => x.StaffUserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<StaffInvitation>(b =>
        {
            b.ToTable("StaffInvitations");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Email).HasMaxLength(256);
            b.Property(x => x.Role).HasConversion<string>().HasMaxLength(30);
            b.Property(x => x.ScopeType).HasConversion<string>().HasMaxLength(20);
            b.Property(x => x.TokenHash).HasMaxLength(64);
        });

        builder.ApplyTenantQueryFilters(() => CurrentOrganizationId);
    }
}
