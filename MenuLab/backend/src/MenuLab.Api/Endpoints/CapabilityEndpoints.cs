using MenuLab.Api.Infrastructure;
using MenuLab.Governance.Domain;
using MenuLab.Governance.Services;
using MenuLab.Identity.Access;
using MenuLab.SharedKernel.Http;
using MenuLab.Tenancy.Services;

namespace MenuLab.Api.Endpoints;

/// <param name="Value">"On", "Off", or null to inherit.</param>
public sealed record CapabilitySettingRequest(CapabilityValue? Value, bool Locked = false);

/// <summary>Guest capability settings at Organization, Brand and Location level (guest-capabilities spec).</summary>
internal static class CapabilityEndpoints
{
    public static RouteGroupBuilder MapCapabilityEndpoints(this RouteGroupBuilder org)
    {
        org.MapGet("/capabilities", (HttpContext http, ICapabilitySettings settings, CancellationToken ct) =>
            GetAsync(http, settings, SettingLevel.Organization, http.OrgScope().OrganizationId, http.OrgScope(), ct));
        org.MapPut("/capabilities/{key}", (string key, CapabilitySettingRequest request, HttpContext http, ICapabilitySettings settings, CancellationToken ct) =>
            SetAsync(http, settings, SettingLevel.Organization, http.OrgScope().OrganizationId, http.OrgScope(), key, request, ct));

        org.MapGet("/brands/{brandId:guid}/capabilities", async (Guid brandId, HttpContext http, ICapabilitySettings settings, IOrganizationStructure structure, CancellationToken ct) =>
            await structure.ResolveBrandAsync(brandId, ct) is { } scope ? await GetAsync(http, settings, SettingLevel.Brand, brandId, scope, ct) : BackOffice.NotFound("brand"));
        org.MapPut("/brands/{brandId:guid}/capabilities/{key}", async (Guid brandId, string key, CapabilitySettingRequest request, HttpContext http, ICapabilitySettings settings, IOrganizationStructure structure, CancellationToken ct) =>
            await structure.ResolveBrandAsync(brandId, ct) is { } scope ? await SetAsync(http, settings, SettingLevel.Brand, brandId, scope, key, request, ct) : BackOffice.NotFound("brand"));

        org.MapGet("/locations/{locationId:guid}/capabilities", async (Guid locationId, HttpContext http, ICapabilitySettings settings, IOrganizationStructure structure, CancellationToken ct) =>
            await structure.ResolveLocationAsync(locationId, ct) is { } scope ? await GetAsync(http, settings, SettingLevel.Location, locationId, scope, ct) : BackOffice.NotFound("location"));
        org.MapPut("/locations/{locationId:guid}/capabilities/{key}", async (Guid locationId, string key, CapabilitySettingRequest request, HttpContext http, ICapabilitySettings settings, IOrganizationStructure structure, CancellationToken ct) =>
            await structure.ResolveLocationAsync(locationId, ct) is { } scope ? await SetAsync(http, settings, SettingLevel.Location, locationId, scope, key, request, ct) : BackOffice.NotFound("location"));

        org.MapGet("/capabilities/audit", async (HttpContext http, ICapabilitySettings settings, CancellationToken ct) =>
            await http.RequireAsync(StaffPermission.ManageCapabilities, http.OrgScope()) ?? Results.Ok(await settings.AuditAsync(100, ct)));

        return org;
    }

    private static async Task<IResult> GetAsync(HttpContext http, ICapabilitySettings settings, SettingLevel level, Guid scopeId, ScopeRef scope, CancellationToken ct)
    {
        if (await http.RequireAsync(StaffPermission.View, scope) is { } denied)
            return denied;
        var canEdit = StaffScope.Can(http.Assignments(), StaffPermission.ManageCapabilities, scope);
        return (await settings.GetAsync(level, scopeId, ct)).ToHttp(views => Results.Ok(new
        {
            level,
            canEdit,
            canLock = canEdit && level != SettingLevel.Location,
            capabilities = views,
        }));
    }

    private static async Task<IResult> SetAsync(HttpContext http, ICapabilitySettings settings, SettingLevel level, Guid scopeId, ScopeRef scope, string key, CapabilitySettingRequest request, CancellationToken ct) =>
        await http.RequireAsync(StaffPermission.ManageCapabilities, scope)
        ?? (await settings.SetAsync(level, scopeId, key, request.Value, request.Locked, http.User.StaffUserId()!.Value, ct)).ToHttp();
}
