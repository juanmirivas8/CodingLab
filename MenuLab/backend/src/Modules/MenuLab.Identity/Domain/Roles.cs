namespace MenuLab.Identity.Domain;

/// <summary>The fixed staff role catalog. Organizations cannot define new roles.</summary>
public enum StaffRole
{
    PlatformAdmin,
    OrgOwner,
    OrgAdmin,
    BrandManager,
    LocationManager,
    Staff,
}

/// <summary>The level of the hierarchy a role assignment applies to.</summary>
public enum ScopeType
{
    Platform,
    Organization,
    Brand,
    Location,
}

public static class StaffRoles
{
    /// <summary>The only scope level each role may be assigned at.</summary>
    public static ScopeType LevelOf(StaffRole role) => role switch
    {
        StaffRole.PlatformAdmin => ScopeType.Platform,
        StaffRole.OrgOwner or StaffRole.OrgAdmin => ScopeType.Organization,
        StaffRole.BrandManager => ScopeType.Brand,
        StaffRole.LocationManager or StaffRole.Staff => ScopeType.Location,
        _ => throw new ArgumentOutOfRangeException(nameof(role)),
    };
}
