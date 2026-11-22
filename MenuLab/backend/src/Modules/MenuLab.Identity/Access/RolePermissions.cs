using MenuLab.Identity.Domain;

namespace MenuLab.Identity.Access;

/// <summary>Back-office actions that are authorized against a scope (Organization, Brand or Location).</summary>
public enum StaffPermission
{
    /// <summary>Read the back office of the scope.</summary>
    View,
    /// <summary>Organization-wide changes: create Brands, deactivate/reactivate Brands and Locations, rename the Organization.</summary>
    ManageOrganization,
    /// <summary>Edit a Brand and create Locations in it.</summary>
    EditBrand,
    /// <summary>Edit a Location's details and locale settings.</summary>
    EditLocation,
    ManageTables,
    ManageCapabilities,
    /// <summary>Invite staff and manage role assignments (which roles may be granted is checked by <see cref="RolePermissions.CanGrant"/>).</summary>
    ManageStaff,
}

/// <summary>The static role→permission matrix from the access/staff-roles spec (D6).</summary>
public static class RolePermissions
{
    private static readonly IReadOnlyDictionary<StaffRole, StaffPermission[]> Matrix = new Dictionary<StaffRole, StaffPermission[]>
    {
        [StaffRole.PlatformAdmin] = [],
        [StaffRole.OrgOwner] = Enum.GetValues<StaffPermission>(),
        [StaffRole.OrgAdmin] = Enum.GetValues<StaffPermission>(),
        [StaffRole.BrandManager] = [StaffPermission.View, StaffPermission.EditBrand, StaffPermission.EditLocation, StaffPermission.ManageTables, StaffPermission.ManageCapabilities, StaffPermission.ManageStaff],
        [StaffRole.LocationManager] = [StaffPermission.View, StaffPermission.EditLocation, StaffPermission.ManageTables, StaffPermission.ManageCapabilities, StaffPermission.ManageStaff],
        [StaffRole.Staff] = [StaffPermission.View],
    };

    private static readonly IReadOnlyDictionary<StaffRole, StaffRole[]> Grantable = new Dictionary<StaffRole, StaffRole[]>
    {
        [StaffRole.PlatformAdmin] = [],
        [StaffRole.OrgOwner] = [StaffRole.OrgOwner, StaffRole.OrgAdmin, StaffRole.BrandManager, StaffRole.LocationManager, StaffRole.Staff],
        [StaffRole.OrgAdmin] = [StaffRole.OrgAdmin, StaffRole.BrandManager, StaffRole.LocationManager, StaffRole.Staff],
        [StaffRole.BrandManager] = [StaffRole.BrandManager, StaffRole.LocationManager, StaffRole.Staff],
        [StaffRole.LocationManager] = [StaffRole.Staff],
        [StaffRole.Staff] = [],
    };

    public static bool Allows(StaffRole role, StaffPermission permission) => Matrix[role].Contains(permission);

    /// <summary>Whether a holder of <paramref name="actor"/> may grant or remove <paramref name="target"/> (within the actor's scope).</summary>
    public static bool CanGrant(StaffRole actor, StaffRole target) => Grantable[actor].Contains(target);
}
