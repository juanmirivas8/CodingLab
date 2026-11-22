using MenuLab.Identity.Domain;
using MenuLab.Tenancy.Services;

namespace MenuLab.Identity.Access;

/// <summary>Pure checks of a staff member's assignments against a target scope; scopes inherit downward.</summary>
public static class StaffScope
{
    /// <summary>Whether <paramref name="assignment"/> covers <paramref name="target"/> (the same scope or one beneath it).</summary>
    public static bool Covers(RoleAssignmentView assignment, ScopeRef target) => assignment.ScopeType switch
    {
        ScopeType.Organization => assignment.OrganizationId == target.OrganizationId,
        ScopeType.Brand => assignment.OrganizationId == target.OrganizationId && target.BrandId is not null && assignment.ScopeId == target.BrandId,
        ScopeType.Location => assignment.OrganizationId == target.OrganizationId && target.LocationId is not null && assignment.ScopeId == target.LocationId,
        _ => false, // Platform scope grants nothing inside an Organization.
    };

    public static bool Can(IEnumerable<RoleAssignmentView> assignments, StaffPermission permission, ScopeRef target) =>
        assignments.Any(a => Covers(a, target) && RolePermissions.Allows(a.Role, permission));

    public static bool CanGrant(IEnumerable<RoleAssignmentView> assignments, StaffRole role, ScopeRef target) =>
        assignments.Any(a => Covers(a, target) && RolePermissions.Allows(a.Role, StaffPermission.ManageStaff) && RolePermissions.CanGrant(a.Role, role));
}

/// <summary>A role assignment as seen by authorization and the back office.</summary>
public sealed record RoleAssignmentView(Guid Id, Guid StaffUserId, StaffRole Role, ScopeType ScopeType, Guid? ScopeId, Guid? OrganizationId)
{
    internal static RoleAssignmentView From(RoleAssignment a) => new(a.Id, a.StaffUserId, a.Role, a.ScopeType, a.ScopeId, a.OrganizationId);
}
