using MenuLab.Api.Infrastructure;
using MenuLab.Identity.Access;
using MenuLab.Identity.Auth;
using MenuLab.SharedKernel.Http;
using MenuLab.Tenancy.Services;

namespace MenuLab.Api.Endpoints;

/// <summary>Platform Admin functions: list Organizations, suspend and reinstate them. Nothing else across tenants.</summary>
internal static class PlatformEndpoints
{
    public static IEndpointRouteBuilder MapPlatformEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/platform").RequireAuthorization(AuthPolicies.Staff);
        group.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            var access = http.RequestServices.GetRequiredService<IStaffAccess>();
            return await access.IsPlatformAdminAsync(http.User.StaffUserId()!.Value, http.RequestAborted)
                ? await next(context)
                : BackOffice.Forbidden();
        });

        group.MapGet("/organizations", async (IPlatformOrganizations orgs, CancellationToken ct) => Results.Ok(await orgs.ListAsync(ct)));

        group.MapPost("/organizations/{orgId:guid}/suspend", async (Guid orgId, HttpContext http, IPlatformOrganizations orgs, CancellationToken ct) =>
            (await orgs.SuspendAsync(orgId, http.User.StaffUserId()!.Value, ct)).ToHttp());

        group.MapPost("/organizations/{orgId:guid}/reinstate", async (Guid orgId, HttpContext http, IPlatformOrganizations orgs, CancellationToken ct) =>
            (await orgs.ReinstateAsync(orgId, http.User.StaffUserId()!.Value, ct)).ToHttp());

        return endpoints;
    }
}
