using MenuLab.Identity.Access;
using MenuLab.Identity.Domain;
using MenuLab.SharedKernel.Results;
using MenuLab.Tenancy.Services;
using static MenuLab.Identity.Access.StaffPermission;
using static MenuLab.Identity.Domain.StaffRole;

namespace MenuLab.UnitTests.Identity;

public class RolePermissionTests
{
    /// <summary>The access/staff-roles spec as a table: every role × every permission.</summary>
    public static TheoryData<StaffRole, StaffPermission, bool> Matrix()
    {
        var expected = new Dictionary<StaffRole, StaffPermission[]>
        {
            [PlatformAdmin] = [],
            [OrgOwner] = [View, ManageOrganization, EditBrand, EditLocation, ManageTables, ManageCapabilities, ManageStaff],
            [OrgAdmin] = [View, ManageOrganization, EditBrand, EditLocation, ManageTables, ManageCapabilities, ManageStaff],
            [BrandManager] = [View, EditBrand, EditLocation, ManageTables, ManageCapabilities, ManageStaff],
            [LocationManager] = [View, EditLocation, ManageTables, ManageCapabilities, ManageStaff],
            [Staff] = [View],
        };
        var data = new TheoryData<StaffRole, StaffPermission, bool>();
        foreach (var role in Enum.GetValues<StaffRole>())
            foreach (var permission in Enum.GetValues<StaffPermission>())
                data.Add(role, permission, expected[role].Contains(permission));
        return data;
    }

    [Theory]
    [MemberData(nameof(Matrix))]
    public void Role_permission_matrix_matches_the_spec(StaffRole role, StaffPermission permission, bool allowed)
    {
        Assert.Equal(allowed, RolePermissions.Allows(role, permission));
    }

    /// <summary>Who may grant (or remove) which role.</summary>
    public static TheoryData<StaffRole, StaffRole, bool> Grants()
    {
        var expected = new Dictionary<StaffRole, StaffRole[]>
        {
            [PlatformAdmin] = [],
            [OrgOwner] = [OrgOwner, OrgAdmin, BrandManager, LocationManager, Staff],
            [OrgAdmin] = [OrgAdmin, BrandManager, LocationManager, Staff],      // everything except managing Org Owners
            [BrandManager] = [BrandManager, LocationManager, Staff],            // staff at or below Brand scope
            [LocationManager] = [Staff],                                         // Staff-role assignments only
            [Staff] = [],
        };
        var data = new TheoryData<StaffRole, StaffRole, bool>();
        foreach (var actor in Enum.GetValues<StaffRole>())
            foreach (var target in Enum.GetValues<StaffRole>())
                data.Add(actor, target, expected[actor].Contains(target));
        return data;
    }

    [Theory]
    [MemberData(nameof(Grants))]
    public void Grantable_roles_match_the_spec(StaffRole actor, StaffRole target, bool allowed)
    {
        Assert.Equal(allowed, RolePermissions.CanGrant(actor, target));
    }

    [Theory]
    [InlineData(PlatformAdmin, ScopeType.Platform)]
    [InlineData(OrgOwner, ScopeType.Organization)]
    [InlineData(OrgAdmin, ScopeType.Organization)]
    [InlineData(BrandManager, ScopeType.Brand)]
    [InlineData(LocationManager, ScopeType.Location)]
    [InlineData(Staff, ScopeType.Location)]
    public void Each_role_has_exactly_one_level(StaffRole role, ScopeType level)
    {
        Assert.Equal(level, StaffRoles.LevelOf(role));
        foreach (var other in Enum.GetValues<ScopeType>().Where(s => s != level))
            Assert.False(StaffAccess.ValidateLevel(role, other, Guid.NewGuid(), Guid.NewGuid()).IsSuccess);
    }

    [Fact]
    public void Brand_manager_at_location_scope_is_rejected()
    {
        var result = StaffAccess.ValidateLevel(BrandManager, ScopeType.Location, Guid.NewGuid(), Guid.NewGuid());
        Assert.Equal(ErrorKind.Validation, result.Error!.Kind);
    }

    [Fact]
    public void Organization_roles_must_target_their_own_organization_and_platform_roles_have_no_scope()
    {
        var org = Guid.NewGuid();
        Assert.True(StaffAccess.ValidateLevel(OrgOwner, ScopeType.Organization, org, org).IsSuccess);
        Assert.False(StaffAccess.ValidateLevel(OrgOwner, ScopeType.Organization, Guid.NewGuid(), org).IsSuccess);
        Assert.True(StaffAccess.ValidateLevel(PlatformAdmin, ScopeType.Platform, null, null).IsSuccess);
        Assert.False(StaffAccess.ValidateLevel(PlatformAdmin, ScopeType.Platform, null, org).IsSuccess);
    }
}

public class StaffScopeTests
{
    private static readonly Guid Org = Guid.NewGuid(), OtherOrg = Guid.NewGuid();
    private static readonly Guid BrandA = Guid.NewGuid(), BrandB = Guid.NewGuid();
    private static readonly Guid LocX = Guid.NewGuid(), LocY = Guid.NewGuid(), LocZ = Guid.NewGuid();

    private static RoleAssignmentView A(StaffRole role, ScopeType type, Guid? scope, Guid? org) => new(Guid.NewGuid(), Guid.NewGuid(), role, type, scope, org);

    private static ScopeRef Location(Guid brand, Guid location, Guid? org = null) => new(org ?? Org, brand, location);

    [Fact]
    public void Manager_of_two_locations_manages_both_and_no_other()
    {
        RoleAssignmentView[] assignments = [A(LocationManager, ScopeType.Location, LocX, Org), A(LocationManager, ScopeType.Location, LocY, Org)];

        Assert.True(StaffScope.Can(assignments, EditLocation, Location(BrandA, LocX)));
        Assert.True(StaffScope.Can(assignments, EditLocation, Location(BrandB, LocY)));
        Assert.False(StaffScope.Can(assignments, EditLocation, Location(BrandA, LocZ)));
        Assert.False(StaffScope.Can(assignments, EditBrand, new ScopeRef(Org, BrandA)));
    }

    [Fact]
    public void Brand_scope_covers_its_locations_only()
    {
        RoleAssignmentView[] assignments = [A(BrandManager, ScopeType.Brand, BrandA, Org)];

        Assert.True(StaffScope.Can(assignments, View, Location(BrandA, LocX)));
        Assert.True(StaffScope.Can(assignments, EditBrand, new ScopeRef(Org, BrandA)));
        Assert.False(StaffScope.Can(assignments, View, Location(BrandB, LocZ)));
        Assert.False(StaffScope.Can(assignments, ManageOrganization, new ScopeRef(Org)));
    }

    [Fact]
    public void Organization_scope_covers_everything_in_that_organization_only()
    {
        RoleAssignmentView[] assignments = [A(OrgAdmin, ScopeType.Organization, Org, Org)];

        Assert.True(StaffScope.Can(assignments, EditLocation, Location(BrandB, LocZ)));
        Assert.False(StaffScope.Can(assignments, View, Location(BrandB, LocZ, OtherOrg)));
    }

    [Fact]
    public void Platform_admin_has_no_permissions_inside_an_organization()
    {
        RoleAssignmentView[] assignments = [A(PlatformAdmin, ScopeType.Platform, null, null)];

        foreach (var permission in Enum.GetValues<StaffPermission>())
            Assert.False(StaffScope.Can(assignments, permission, Location(BrandA, LocX)));
    }

    [Fact]
    public void Staff_is_read_only()
    {
        RoleAssignmentView[] assignments = [A(Staff, ScopeType.Location, LocX, Org)];

        Assert.True(StaffScope.Can(assignments, View, Location(BrandA, LocX)));
        Assert.False(StaffScope.Can(assignments, EditLocation, Location(BrandA, LocX)));
        Assert.False(StaffScope.Can(assignments, ManageCapabilities, Location(BrandA, LocX)));
    }

    [Fact]
    public void Location_manager_can_grant_staff_at_their_location_but_not_higher_roles()
    {
        RoleAssignmentView[] assignments = [A(LocationManager, ScopeType.Location, LocX, Org)];

        Assert.True(StaffScope.CanGrant(assignments, Staff, Location(BrandA, LocX)));
        Assert.False(StaffScope.CanGrant(assignments, Staff, Location(BrandA, LocY)));
        Assert.False(StaffScope.CanGrant(assignments, BrandManager, new ScopeRef(Org, BrandA)));
        Assert.False(StaffScope.CanGrant(assignments, LocationManager, Location(BrandA, LocX)));
    }
}
