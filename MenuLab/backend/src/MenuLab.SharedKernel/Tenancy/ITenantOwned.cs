namespace MenuLab.SharedKernel.Tenancy;

/// <summary>
/// Marks an entity owned by one Organization (the tenant). Such entities are filtered by the current
/// <see cref="ITenantContext"/> on every query and guarded on every write.
/// </summary>
public interface ITenantOwned
{
    Guid OrganizationId { get; }
}
