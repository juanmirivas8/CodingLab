using System.Security.Claims;
using MenuLab.Identity.Domain;
using MenuLab.Identity.Persistence;
using MenuLab.SharedKernel.Results;
using MenuLab.Tenancy.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MenuLab.Identity.Access;

/// <summary>Reads and changes staff role assignments, enforcing the role-level and "always an owner" rules.</summary>
public interface IStaffAccess
{
    Task<IReadOnlyList<RoleAssignmentView>> GetAssignmentsAsync(Guid staffUserId, CancellationToken ct = default);
    Task<IReadOnlyList<RoleAssignmentView>> ListOrganizationAssignmentsAsync(Guid organizationId, CancellationToken ct = default);
    Task<bool> IsPlatformAdminAsync(Guid staffUserId, CancellationToken ct = default);

    /// <summary>Adds an assignment after checking the role is assigned at its own level and the scope belongs to the Organization.</summary>
    Task<Result<RoleAssignmentView>> AssignAsync(Guid staffUserId, StaffRole role, ScopeType scopeType, Guid? scopeId, Guid? organizationId, Guid? actorId, CancellationToken ct = default);

    /// <summary>Removes an assignment; refuses to remove the last Org Owner of an Organization.</summary>
    Task<Result> RemoveAsync(Guid assignmentId, CancellationToken ct = default);
}

internal sealed class StaffAccess(StaffIdentityDbContext db, IOrganizationStructure structure, TimeProvider clock) : IStaffAccess
{
    public async Task<IReadOnlyList<RoleAssignmentView>> GetAssignmentsAsync(Guid staffUserId, CancellationToken ct = default) =>
        (await db.RoleAssignments.AsNoTracking().Where(a => a.StaffUserId == staffUserId).ToListAsync(ct)).Select(RoleAssignmentView.From).ToList();

    public async Task<IReadOnlyList<RoleAssignmentView>> ListOrganizationAssignmentsAsync(Guid organizationId, CancellationToken ct = default) =>
        (await db.RoleAssignments.AsNoTracking().Where(a => a.OrganizationId == organizationId).ToListAsync(ct)).Select(RoleAssignmentView.From).ToList();

    public Task<bool> IsPlatformAdminAsync(Guid staffUserId, CancellationToken ct = default) =>
        db.RoleAssignments.AnyAsync(a => a.StaffUserId == staffUserId && a.Role == StaffRole.PlatformAdmin, ct);

    public async Task<Result<RoleAssignmentView>> AssignAsync(Guid staffUserId, StaffRole role, ScopeType scopeType, Guid? scopeId, Guid? organizationId, Guid? actorId, CancellationToken ct = default)
    {
        var level = ValidateLevel(role, scopeType, scopeId, organizationId);
        if (!level.IsSuccess)
            return level.Error!;

        // The scope must exist inside the stated Organization (Brand/Location lookups are tenant-filtered).
        if (scopeType == ScopeType.Brand && (await structure.ResolveBrandAsync(scopeId!.Value, ct))?.OrganizationId != organizationId)
            return Error.Validation("scopeId", "The brand does not exist in this organization.");
        if (scopeType == ScopeType.Location && (await structure.ResolveLocationAsync(scopeId!.Value, ct))?.OrganizationId != organizationId)
            return Error.Validation("scopeId", "The location does not exist in this organization.");

        var existing = await db.RoleAssignments.FirstOrDefaultAsync(a => a.StaffUserId == staffUserId && a.Role == role && a.ScopeType == scopeType && a.ScopeId == scopeId, ct);
        if (existing is not null)
            return RoleAssignmentView.From(existing);

        var assignment = RoleAssignment.Create(staffUserId, role, scopeType, scopeId, organizationId, actorId, clock.GetUtcNow());
        db.RoleAssignments.Add(assignment);
        await db.SaveChangesAsync(ct);
        return RoleAssignmentView.From(assignment);
    }

    public async Task<Result> RemoveAsync(Guid assignmentId, CancellationToken ct = default)
    {
        var assignment = await db.RoleAssignments.FirstOrDefaultAsync(a => a.Id == assignmentId, ct);
        if (assignment is null)
            return Error.NotFound("role assignment");

        if (assignment.Role == StaffRole.OrgOwner)
        {
            var owners = await db.RoleAssignments.CountAsync(a => a.OrganizationId == assignment.OrganizationId && a.Role == StaffRole.OrgOwner, ct);
            if (owners <= 1)
                return Error.Conflict("last_owner", "An organization must always have an Org Owner. Appoint another Org Owner first.");
        }

        db.RoleAssignments.Remove(assignment);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    /// <summary>Each role can only be assigned at its own level, with the IDs that level needs.</summary>
    public static Result ValidateLevel(StaffRole role, ScopeType scopeType, Guid? scopeId, Guid? organizationId)
    {
        if (!Enum.IsDefined(role))
            return Error.Validation("role", "Unknown role.");
        if (StaffRoles.LevelOf(role) != scopeType)
            return Error.Validation("scopeType", $"The {role} role can only be assigned at {StaffRoles.LevelOf(role)} scope.");

        return scopeType switch
        {
            ScopeType.Platform when scopeId is not null || organizationId is not null => Error.Validation("scopeId", "Platform roles have no scope."),
            ScopeType.Organization when organizationId is null || scopeId != organizationId => Error.Validation("scopeId", "Organization roles must target the organization."),
            ScopeType.Brand or ScopeType.Location when scopeId is null || organizationId is null => Error.Validation("scopeId", "A scope is required."),
            _ => Result.Success(),
        };
    }
}

/// <summary>Requirement for resource-based authorization against a <see cref="ScopeRef"/>.</summary>
public sealed record PermissionRequirement(StaffPermission Permission) : IAuthorizationRequirement;

/// <summary>Succeeds when one of the signed-in staff member's assignments covers the target scope with the permission.</summary>
internal sealed class ScopePermissionHandler(IStaffAccess access) : AuthorizationHandler<PermissionRequirement, ScopeRef>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement, ScopeRef resource)
    {
        if (StaffUserId(context.User) is not { } userId)
            return;
        var assignments = await access.GetAssignmentsAsync(userId);
        if (StaffScope.Can(assignments, requirement.Permission, resource))
            context.Succeed(requirement);
    }

    internal static Guid? StaffUserId(ClaimsPrincipal user) =>
        user.FindFirstValue(Auth.AuthSchemes.AudienceClaim) == "staff" && Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
}
