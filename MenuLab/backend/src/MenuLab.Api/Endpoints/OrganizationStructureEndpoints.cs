using MenuLab.Api.Infrastructure;
using MenuLab.Identity.Access;
using MenuLab.SharedKernel.Http;
using MenuLab.Tenancy.Services;

namespace MenuLab.Api.Endpoints;

public sealed record TableRequest(string? Label);

/// <summary>Back office: Brands, Locations and tables of one Organization (organization-structure spec).</summary>
internal static class OrganizationStructureEndpoints
{
    public static RouteGroupBuilder MapOrganizationStructureEndpoints(this RouteGroupBuilder org)
    {
        org.MapGet("", async (HttpContext http, IOrganizationStructure structure, CancellationToken ct) =>
            await structure.GetOrganizationAsync(ct) is { } o ? Results.Ok(o) : BackOffice.NotFound("organization"));

        // ---- Brands ----
        org.MapGet("/brands", async (HttpContext http, IOrganizationStructure structure, CancellationToken ct) =>
        {
            var assignments = http.Assignments();
            var locations = await structure.ListLocationsAsync(null, ct);
            var brands = await structure.ListBrandsAsync(ct);
            // Visible: Brands the staff member covers, or that contain a Location they cover.
            return Results.Ok(brands.Where(b =>
                StaffScope.Can(assignments, StaffPermission.View, new ScopeRef(http.OrgScope().OrganizationId, b.Id))
                || locations.Any(l => l.BrandId == b.Id && StaffScope.Can(assignments, StaffPermission.View, new ScopeRef(http.OrgScope().OrganizationId, b.Id, l.Id)))));
        });

        org.MapPost("/brands", async (BrandInput input, HttpContext http, IOrganizationStructure structure, CancellationToken ct) =>
            await http.RequireAsync(StaffPermission.ManageOrganization, http.OrgScope())
            ?? (await structure.CreateBrandAsync(input, ct)).ToHttp(b => Results.Created($"{http.Request.Path}/{b.Id}", b)));

        org.MapGet("/brands/{brandId:guid}", async (Guid brandId, HttpContext http, IOrganizationStructure structure, CancellationToken ct) =>
            await structure.ResolveBrandAsync(brandId, ct) is not { } scope ? BackOffice.NotFound("brand")
            : await http.RequireAsync(StaffPermission.View, scope) ?? Results.Ok(await structure.GetBrandAsync(brandId, ct)));

        org.MapPut("/brands/{brandId:guid}", async (Guid brandId, BrandInput input, HttpContext http, IOrganizationStructure structure, CancellationToken ct) =>
            await structure.ResolveBrandAsync(brandId, ct) is not { } scope ? BackOffice.NotFound("brand")
            : await http.RequireAsync(StaffPermission.EditBrand, scope) ?? (await structure.UpdateBrandAsync(brandId, input, ct)).ToHttp());

        org.MapPost("/brands/{brandId:guid}/deactivate", (Guid brandId, HttpContext http, IOrganizationStructure s, CancellationToken ct) => SetBrandActive(brandId, false, http, s, ct));
        org.MapPost("/brands/{brandId:guid}/reactivate", (Guid brandId, HttpContext http, IOrganizationStructure s, CancellationToken ct) => SetBrandActive(brandId, true, http, s, ct));

        // ---- Locations ----
        org.MapGet("/locations", async (Guid? brandId, HttpContext http, IOrganizationStructure structure, CancellationToken ct) =>
        {
            var assignments = http.Assignments();
            var locations = await structure.ListLocationsAsync(brandId, ct);
            return Results.Ok(locations.Where(l => StaffScope.Can(assignments, StaffPermission.View, new ScopeRef(http.OrgScope().OrganizationId, l.BrandId, l.Id))));
        });

        org.MapPost("/brands/{brandId:guid}/locations", async (Guid brandId, LocationInput input, HttpContext http, IOrganizationStructure structure, CancellationToken ct) =>
            await structure.ResolveBrandAsync(brandId, ct) is not { } scope ? BackOffice.NotFound("brand")
            : await http.RequireAsync(StaffPermission.EditBrand, scope)
              ?? (await structure.CreateLocationAsync(brandId, input, ct)).ToHttp(l => Results.Created($"/api/orgs/{scope.OrganizationId}/locations/{l.Id}", l)));

        org.MapGet("/locations/{locationId:guid}", async (Guid locationId, HttpContext http, IOrganizationStructure structure, CancellationToken ct) =>
            await structure.ResolveLocationAsync(locationId, ct) is not { } scope ? BackOffice.NotFound("location")
            : await http.RequireAsync(StaffPermission.View, scope) ?? Results.Ok(await structure.GetLocationAsync(locationId, ct)));

        org.MapPut("/locations/{locationId:guid}", async (Guid locationId, LocationInput input, HttpContext http, IOrganizationStructure structure, CancellationToken ct) =>
        {
            if (await structure.ResolveLocationAsync(locationId, ct) is not { } scope)
                return BackOffice.NotFound("location");
            // Moving a Location between Brands is an Organization-level change.
            var permission = input.BrandId is { } target && target != scope.BrandId ? StaffPermission.ManageOrganization : StaffPermission.EditLocation;
            return await http.RequireAsync(permission, permission == StaffPermission.ManageOrganization ? http.OrgScope() : scope)
                ?? (await structure.UpdateLocationAsync(locationId, input, ct)).ToHttp();
        });

        org.MapPost("/locations/{locationId:guid}/deactivate", (Guid locationId, HttpContext http, IOrganizationStructure s, CancellationToken ct) => SetLocationActive(locationId, false, http, s, ct));
        org.MapPost("/locations/{locationId:guid}/reactivate", (Guid locationId, HttpContext http, IOrganizationStructure s, CancellationToken ct) => SetLocationActive(locationId, true, http, s, ct));

        // ---- Tables ----
        org.MapGet("/locations/{locationId:guid}/tables", async (Guid locationId, HttpContext http, IOrganizationStructure structure, CancellationToken ct) =>
            await structure.ResolveLocationAsync(locationId, ct) is not { } scope ? BackOffice.NotFound("location")
            : await http.RequireAsync(StaffPermission.View, scope) ?? (await structure.ListTablesAsync(locationId, ct)).ToHttp());

        org.MapPost("/locations/{locationId:guid}/tables", async (Guid locationId, TableRequest request, HttpContext http, IOrganizationStructure structure, CancellationToken ct) =>
            await structure.ResolveLocationAsync(locationId, ct) is not { } scope ? BackOffice.NotFound("location")
            : await http.RequireAsync(StaffPermission.ManageTables, scope)
              ?? (await structure.CreateTableAsync(locationId, request.Label, ct)).ToHttp(t => Results.Created($"{http.Request.Path}/{t.Id}", t)));

        org.MapPut("/locations/{locationId:guid}/tables/{tableId:guid}", async (Guid locationId, Guid tableId, TableRequest request, HttpContext http, IOrganizationStructure structure, CancellationToken ct) =>
            await structure.ResolveLocationAsync(locationId, ct) is not { } scope ? BackOffice.NotFound("location")
            : await http.RequireAsync(StaffPermission.ManageTables, scope) ?? (await structure.RenameTableAsync(locationId, tableId, request.Label, ct)).ToHttp());

        org.MapDelete("/locations/{locationId:guid}/tables/{tableId:guid}", async (Guid locationId, Guid tableId, HttpContext http, IOrganizationStructure structure, CancellationToken ct) =>
            await structure.ResolveLocationAsync(locationId, ct) is not { } scope ? BackOffice.NotFound("location")
            : await http.RequireAsync(StaffPermission.ManageTables, scope) ?? (await structure.DeleteTableAsync(locationId, tableId, ct)).ToHttp());

        return org;
    }

    /// <summary>Deactivating/reactivating Brands is reserved to Org Owner and Org Admin.</summary>
    private static async Task<IResult> SetBrandActive(Guid brandId, bool active, HttpContext http, IOrganizationStructure structure, CancellationToken ct) =>
        await structure.ResolveBrandAsync(brandId, ct) is null ? BackOffice.NotFound("brand")
        : await http.RequireAsync(StaffPermission.ManageOrganization, http.OrgScope()) ?? (await structure.SetBrandActiveAsync(brandId, active, ct)).ToHttp();

    private static async Task<IResult> SetLocationActive(Guid locationId, bool active, HttpContext http, IOrganizationStructure structure, CancellationToken ct) =>
        await structure.ResolveLocationAsync(locationId, ct) is null ? BackOffice.NotFound("location")
        : await http.RequireAsync(StaffPermission.ManageOrganization, http.OrgScope()) ?? (await structure.SetLocationActiveAsync(locationId, active, ct)).ToHttp();
}
