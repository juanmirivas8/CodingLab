using System.Linq.Expressions;
using MenuLab.SharedKernel.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace MenuLab.SharedKernel.Persistence;

public static class TenantQueryFilters
{
    /// <summary>Name of the global query filter applied to every <see cref="ITenantOwned"/> entity.</summary>
    public const string FilterName = "Tenant";

    /// <summary>
    /// Adds a named query filter <c>e.OrganizationId == currentOrganizationId()</c> to every entity type implementing
    /// <see cref="ITenantOwned"/>. Pass an expression reading a property of the DbContext (e.g. <c>() => CurrentOrganizationId</c>)
    /// so EF Core evaluates it per context instance. With no tenant set, the filter matches nothing.
    /// Bypass only in narrowly named platform services with <c>IgnoreQueryFilters([TenantQueryFilters.FilterName])</c>.
    /// </summary>
    public static ModelBuilder ApplyTenantQueryFilters(this ModelBuilder modelBuilder, Expression<Func<Guid?>> currentOrganizationId)
    {
        var tenantOwned = modelBuilder.Model.GetEntityTypes()
            .Where(t => t.BaseType is null && typeof(ITenantOwned).IsAssignableFrom(t.ClrType))
            .ToList();

        foreach (var entityType in tenantOwned)
        {
            var e = Expression.Parameter(entityType.ClrType, "e");
            var organizationId = Expression.Convert(Expression.Property(e, nameof(ITenantOwned.OrganizationId)), typeof(Guid?));
            var filter = Expression.Lambda(Expression.Equal(organizationId, currentOrganizationId.Body), e);
            modelBuilder.Entity(entityType.ClrType).HasQueryFilter(FilterName, filter);
        }

        return modelBuilder;
    }
}
