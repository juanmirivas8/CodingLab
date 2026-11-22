namespace MenuLab.SharedKernel.Tenancy;

/// <summary>The Organization (and, when known, Brand and Location) the current request acts within. Scoped per request.</summary>
public interface ITenantContext
{
    Guid? OrganizationId { get; }
    Guid? BrandId { get; }
    Guid? LocationId { get; }
    bool HasTenant => OrganizationId is not null;

    /// <summary>Sets the tenant once per request. Changing it to a different Organization afterwards is refused.</summary>
    void SetTenant(Guid organizationId, Guid? brandId = null, Guid? locationId = null);
}

public sealed class TenantContext : ITenantContext
{
    public Guid? OrganizationId { get; private set; }
    public Guid? BrandId { get; private set; }
    public Guid? LocationId { get; private set; }

    public void SetTenant(Guid organizationId, Guid? brandId = null, Guid? locationId = null)
    {
        if (OrganizationId is { } current && current != organizationId)
            throw new TenantIsolationException("The tenant of this request is already set to a different Organization.");

        OrganizationId = organizationId;
        BrandId = brandId ?? BrandId;
        LocationId = locationId ?? LocationId;
    }
}

/// <summary>Thrown when code tries to read or write data of an Organization other than the current tenant.</summary>
public sealed class TenantIsolationException(string message) : InvalidOperationException(message);
