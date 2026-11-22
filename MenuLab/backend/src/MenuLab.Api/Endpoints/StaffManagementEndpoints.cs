using MenuLab.Api.Infrastructure;
using MenuLab.Identity.Access;
using MenuLab.Identity.Auth;
using MenuLab.Identity.Domain;
using MenuLab.SharedKernel.Http;
using MenuLab.Tenancy.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace MenuLab.Api.Endpoints;

public sealed record InviteRequest(string Email, StaffRole Role, Guid? ScopeId);
public sealed record AcceptInvitationRequest(string? Password);

/// <summary>Staff invitations and role assignments (staff-authentication and staff-roles specs).</summary>
internal static class StaffManagementEndpoints
{
    public static RouteGroupBuilder MapStaffManagementEndpoints(this RouteGroupBuilder org)
    {
        org.MapPost("/invitations", async (InviteRequest request, HttpContext http, IStaffInvitations invitations, IOrganizationStructure structure, CancellationToken ct) =>
        {
            if (!Enum.IsDefined(request.Role) || request.Role == StaffRole.PlatformAdmin)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["role"] = ["This role cannot be granted by invitation."] });

            var scopeId = StaffRoles.LevelOf(request.Role) == ScopeType.Organization ? http.OrgScope().OrganizationId : request.ScopeId;
            if (scopeId is null)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["scopeId"] = ["A brand or location is required for this role."] });

            var scope = await ScopeOfAsync(StaffRoles.LevelOf(request.Role), scopeId.Value, http, structure, ct);
            if (scope is null)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["scopeId"] = ["The scope does not exist in this organization."] });
            if (!StaffScope.CanGrant(http.Assignments(), request.Role, scope))
                return BackOffice.Forbidden();

            return (await invitations.CreateAsync(request.Email, request.Role, scopeId.Value, http.User.StaffUserId()!.Value, ct))
                .ToHttp(i => Results.Created($"{http.Request.Path}/{i.Id}", i));
        });

        org.MapGet("/invitations", async (HttpContext http, IStaffInvitations invitations, IOrganizationStructure structure, CancellationToken ct) =>
        {
            var visible = new List<InvitationView>();
            foreach (var invitation in await invitations.ListPendingAsync(ct))
                if (await ScopeOfAsync(invitation.ScopeType, invitation.ScopeId, http, structure, ct) is { } scope && StaffScope.CanGrant(http.Assignments(), invitation.Role, scope))
                    visible.Add(invitation);
            return Results.Ok(visible);
        });

        org.MapGet("/staff", async (HttpContext http, IStaffAccess access, IOrganizationStructure structure, UserManager<StaffUser> users, CancellationToken ct) =>
        {
            var result = new List<object>();
            foreach (var assignment in await access.ListOrganizationAssignmentsAsync(http.OrgScope().OrganizationId, ct))
            {
                var scope = await ScopeOfAsync(assignment.ScopeType, assignment.ScopeId!.Value, http, structure, ct);
                if (scope is null || !StaffScope.Can(http.Assignments(), StaffPermission.View, scope))
                    continue;
                var user = await users.FindByIdAsync(assignment.StaffUserId.ToString());
                result.Add(new
                {
                    assignment.Id, assignment.StaffUserId, email = user?.Email, assignment.Role, assignment.ScopeType, assignment.ScopeId,
                    canRemove = StaffScope.CanGrant(http.Assignments(), assignment.Role, scope),
                });
            }
            return Results.Ok(result);
        });

        org.MapDelete("/role-assignments/{assignmentId:guid}", async (Guid assignmentId, HttpContext http, IStaffAccess access, IOrganizationStructure structure, CancellationToken ct) =>
        {
            var assignment = (await access.ListOrganizationAssignmentsAsync(http.OrgScope().OrganizationId, ct)).FirstOrDefault(a => a.Id == assignmentId);
            if (assignment is null)
                return BackOffice.NotFound("role assignment");
            var scope = await ScopeOfAsync(assignment.ScopeType, assignment.ScopeId!.Value, http, structure, ct);
            if (scope is null || !StaffScope.CanGrant(http.Assignments(), assignment.Role, scope))
                return BackOffice.Forbidden();
            return (await access.RemoveAsync(assignmentId, ct)).ToHttp();
        });

        return org;
    }

    public static IEndpointRouteBuilder MapInvitationAcceptanceEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/invitations/{token}");

        group.MapGet("", async (string token, IStaffInvitations invitations, CancellationToken ct) =>
            await invitations.FindAsync(token, ct) is { } invitation
                ? invitation.IsExpired && !invitation.IsAccepted ? Expired() : Results.Ok(invitation)
                : BackOffice.NotFound("invitation"));

        group.MapPost("/accept", async (string token, AcceptInvitationRequest request, HttpContext http, IStaffInvitations invitations,
            SignInManager<StaffUser> signIn, CancellationToken ct) =>
        {
            var signedIn = (await http.AuthenticateAsync(AuthSchemes.Staff)).Principal?.StaffUserId();
            var accepted = await invitations.AcceptAsync(token, request.Password, signedIn, null, ct);
            if (!accepted.IsSuccess)
                return accepted.Error!.Code == "invitation_expired" ? Expired() : accepted.Error.ToProblem();

            if (signedIn is null)
                await signIn.SignInAsync((await signIn.UserManager.FindByIdAsync(accepted.Value.ToString()))!, isPersistent: false);
            return Results.Ok(new { staffUserId = accepted.Value });
        });

        return endpoints;
    }

    private static IResult Expired() => Results.Problem(statusCode: StatusCodes.Status410Gone,
        title: "This invitation has expired. Ask the person who invited you to send a new one.",
        extensions: new Dictionary<string, object?> { ["code"] = "invitation_expired" });

    private static async Task<ScopeRef?> ScopeOfAsync(ScopeType type, Guid scopeId, HttpContext http, IOrganizationStructure structure, CancellationToken ct) => type switch
    {
        ScopeType.Organization => scopeId == http.OrgScope().OrganizationId ? http.OrgScope() : null,
        ScopeType.Brand => await structure.ResolveBrandAsync(scopeId, ct),
        ScopeType.Location => await structure.ResolveLocationAsync(scopeId, ct),
        _ => null,
    };
}
