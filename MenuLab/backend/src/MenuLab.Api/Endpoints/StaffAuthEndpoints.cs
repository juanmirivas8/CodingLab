using MenuLab.Api.Infrastructure;
using MenuLab.Identity.Access;
using MenuLab.Identity.Auth;
using MenuLab.Identity.Domain;
using MenuLab.SharedKernel.Http;
using MenuLab.Tenancy.Services;
using Microsoft.AspNetCore.Identity;

namespace MenuLab.Api.Endpoints;

public sealed record StaffSignInRequest(string Email, string Password, bool RememberMe = false);
public sealed record TwoFactorSignInRequest(string Code, bool IsRecoveryCode = false, bool RememberMe = false);
public sealed record EmailRequest(string Email);
public sealed record ResetPasswordRequest(Guid UserId, string Token, string NewPassword);

internal static class StaffAuthEndpoints
{
    /// <summary>One response for unknown email, wrong password and locked-out account, so none of them reveals that an account exists.</summary>
    public static IResult SignInFailed() => Results.Problem(statusCode: StatusCodes.Status401Unauthorized,
        title: "Sign-in failed. Check your email and password, or try again later.",
        extensions: new Dictionary<string, object?> { ["code"] = "sign_in_failed" });

    public static IResult Suspended() => Results.Problem(statusCode: StatusCodes.Status403Forbidden,
        title: "Your organization is suspended. Contact MenuLab support.",
        extensions: new Dictionary<string, object?> { ["code"] = "organization_suspended" });

    public static IResult ToHttp(SignInOutcome outcome) => outcome switch
    {
        SignInOutcome.Succeeded => Results.Ok(new { status = "signedIn" }),
        SignInOutcome.RequiresTwoFactor => Results.Ok(new { status = "twoFactorRequired" }),
        SignInOutcome.OrganizationSuspended => Suspended(),
        _ => SignInFailed(),
    };

    public static IEndpointRouteBuilder MapStaffAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/auth/staff");

        group.MapPost("/signin", async (StaffSignInRequest request, IStaffAuthentication auth, CancellationToken ct) =>
            ToHttp(await auth.PasswordSignInAsync(request.Email, request.Password, request.RememberMe, ct)));

        group.MapPost("/signin/2fa", async (TwoFactorSignInRequest request, IStaffAuthentication auth, CancellationToken ct) =>
            ToHttp(await auth.TwoFactorSignInAsync(request.Code, request.IsRecoveryCode, request.RememberMe, ct)));

        group.MapPost("/signout", async (IStaffAuthentication auth) =>
        {
            await auth.SignOutAsync();
            return Results.NoContent();
        });

        group.MapPost("/password/forgot", async (EmailRequest request, IStaffAuthentication auth, CancellationToken ct) =>
        {
            await auth.RequestPasswordResetAsync(request.Email, ct);
            return Results.Accepted(); // same answer whether or not the email exists
        });

        group.MapPost("/password/reset", async (ResetPasswordRequest request, IStaffAuthentication auth, CancellationToken ct) =>
            (await auth.ResetPasswordAsync(request.UserId, request.Token, request.NewPassword, ct)).ToHttp());

        group.MapPost("/email/confirm", async (ConfirmEmailRequest request, IStaffAuthentication auth, CancellationToken ct) =>
            (await auth.ConfirmEmailAsync(request.UserId, request.Token, ct)).ToHttp());

        group.MapPost("/email/resend", async (HttpContext http, IOwnerAccountProvisioner owners, CancellationToken ct) =>
        {
            await owners.SendVerificationEmailAsync(http.User.StaffUserId()!.Value, ct);
            return Results.Accepted();
        }).RequireAuthorization(AuthPolicies.Staff);

        group.MapGet("/me", async (HttpContext http, UserManager<StaffUser> users, IStaffAccess access, IPlatformOrganizations orgs, CancellationToken ct) =>
        {
            var user = await users.FindByIdAsync(http.User.StaffUserId()!.Value.ToString());
            if (user is null)
                return Results.Unauthorized();

            var assignments = await access.GetAssignmentsAsync(user.Id, ct);
            var orgInfo = await orgs.GetManyAsync(assignments.Where(a => a.OrganizationId is not null).Select(a => a.OrganizationId!.Value), ct);
            return Results.Ok(new
            {
                id = user.Id,
                email = user.Email,
                emailConfirmed = user.EmailConfirmed,
                twoFactorEnabled = user.TwoFactorEnabled,
                isPlatformAdmin = assignments.Any(a => a.Role == StaffRole.PlatformAdmin),
                organizations = orgInfo.Values.OrderBy(o => o.Name).Select(o => new
                {
                    o.Id,
                    o.Name,
                    o.IsSuspended,
                    o.IsOwnerVerified,
                    roles = assignments.Where(a => a.OrganizationId == o.Id).Select(a => new { a.Id, a.Role, a.ScopeType, a.ScopeId }),
                }),
            });
        }).RequireAuthorization(AuthPolicies.Staff);

        return endpoints;
    }
}
