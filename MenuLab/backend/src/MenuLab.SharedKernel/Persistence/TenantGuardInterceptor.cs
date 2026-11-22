using MenuLab.SharedKernel.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MenuLab.SharedKernel.Persistence;

/// <summary>
/// Second line of defence behind the query filters: stamps <see cref="ITenantOwned.OrganizationId"/> on insert and
/// rejects any write of a tenant-owned row that belongs to an Organization other than the current tenant.
/// </summary>
public sealed class TenantGuardInterceptor(ITenantContext tenant) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Guard(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Guard(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void Guard(DbContext? context)
    {
        if (context is null)
            return;

        foreach (var entry in context.ChangeTracker.Entries<ITenantOwned>())
        {
            if (entry.State is EntityState.Unchanged or EntityState.Detached)
                continue;

            var current = tenant.OrganizationId
                ?? throw new TenantIsolationException($"Cannot write {entry.Metadata.ClrType.Name} without a tenant context.");

            var property = entry.Property(nameof(ITenantOwned.OrganizationId));
            if (entry.State == EntityState.Added && (Guid)property.CurrentValue! == Guid.Empty)
            {
                property.CurrentValue = current;
                continue;
            }

            if ((Guid)property.CurrentValue! != current || (entry.State != EntityState.Added && (Guid)property.OriginalValue! != current))
                throw new TenantIsolationException($"{entry.Metadata.ClrType.Name} belongs to a different Organization than the current tenant.");
        }
    }
}
