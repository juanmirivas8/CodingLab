using MenuLab.Identity.Access;
using MenuLab.Identity.Auth;
using MenuLab.SharedKernel.Tenancy;
using MenuLab.Tenancy.Services;
using Microsoft.AspNetCore.Authorization;

namespace MenuLab.Api.Infrastructure;

/// <summary>Helpers for back-office endpoints under <c>/api/orgs/{orgId}</c>.</summary>
internal static class BackOffice
{
    /// <summary>
    /// Route group for one Organization: requires a staff sign-in, answers 404 when the staff member holds no role in it
    /// (as if it did not exist, D3), 403 when it is suspended, and otherwise sets the request's tenant.
    /// </summary>
    public static RouteGroupBuilder MapOrganizationGroup(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/orgs/{orgId:guid}").RequireAuthorization(AuthPolicies.Staff);
        group.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            var orgId = Guid.Parse((string)http.Request.RouteValues["orgId"]!);
            var userId = http.User.StaffUserId();
            if (userId is null)
                return Results.Unauthorized();

            var assignments = await http.RequestServices.GetRequiredService<IStaffAccess>().GetAssignmentsAsync(userId.Value, http.RequestAborted);
            if (!assignments.Any(a => a.OrganizationId == orgId))
                return NotFound();

            var orgs = await http.RequestServices.GetRequiredService<IPlatformOrganizations>().GetManyAsync([orgId], http.RequestAborted);
            if (orgs.TryGetValue(orgId, out var org) && org.IsSuspended)
                return Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "This organization is suspended.",
                    extensions: new Dictionary<string, object?> { ["code"] = "organization_suspended" });

            http.RequestServices.GetRequiredService<ITenantContext>().SetTenant(orgId);
            http.Items[AssignmentsKey] = assignments;
            return await next(context);
        });
        return group;
    }

    private const string AssignmentsKey = "menulab.assignments";

    /// <summary>The signed-in staff member's assignments, loaded by the organization group filter.</summary>
    public static IReadOnlyList<RoleAssignmentView> Assignments(this HttpContext http) =>
        (IReadOnlyList<RoleAssignmentView>)http.Items[AssignmentsKey]!;

    /// <summary>Resource-based check of a permission on a scope; returns a 403 result when refused, null when allowed.</summary>
    public static async Task<IResult?> RequireAsync(this HttpContext http, StaffPermission permission, ScopeRef scope)
    {
        var authorization = http.RequestServices.GetRequiredService<IAuthorizationService>();
        var result = await authorization.AuthorizeAsync(http.User, scope, new PermissionRequirement(permission));
        return result.Succeeded ? null : Forbidden();
    }

    public static ScopeRef OrgScope(this HttpContext http) =>
        new(http.RequestServices.GetRequiredService<ITenantContext>().OrganizationId!.Value);

    public static IResult NotFound(string what = "resource") =>
        Results.Problem(statusCode: StatusCodes.Status404NotFound, title: $"The {what} was not found.", extensions: new Dictionary<string, object?> { ["code"] = "not_found" });

    public static IResult Forbidden() =>
        Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "You are not allowed to do this.", extensions: new Dictionary<string, object?> { ["code"] = "forbidden" });
}
