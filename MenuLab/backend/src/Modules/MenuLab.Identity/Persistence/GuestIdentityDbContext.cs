using MenuLab.Identity.Domain;
using MenuLab.SharedKernel.Persistence;
using MenuLab.SharedKernel.Tenancy;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MenuLab.Identity.Persistence;

/// <summary>Guest Identity store (users, claims, logins, tokens, passkeys) plus anonymous guest sessions.</summary>
internal sealed class GuestIdentityDbContext(DbContextOptions<GuestIdentityDbContext> options, ITenantContext tenant)
    : IdentityUserContext<GuestUser, Guid>(options)
{
    private Guid? CurrentOrganizationId => tenant.OrganizationId;

    public DbSet<GuestSession> GuestSessions => Set<GuestSession>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(StaffIdentityDbContext.Schema);
        IdentityTables.Map<GuestUser>(builder, "Guest");

        builder.Entity<GuestSession>(b =>
        {
            b.ToTable("GuestSessions");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.HasOne<GuestUser>().WithMany().HasForeignKey(x => x.GuestUserId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.ApplyTenantQueryFilters(() => CurrentOrganizationId);
    }
}
