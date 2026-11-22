using MenuLab.SharedKernel.Persistence;
using MenuLab.SharedKernel.Results;
using MenuLab.Tenancy.Domain;
using MenuLab.Tenancy.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MenuLab.Tenancy.Services;

/// <summary>Back-office management of the current tenant's Brands, Locations and tables. Every query is tenant-filtered.</summary>
public interface IOrganizationStructure
{
    Task<OrganizationDto?> GetOrganizationAsync(CancellationToken ct = default);
    Task<IReadOnlyList<BrandDto>> ListBrandsAsync(CancellationToken ct = default);
    Task<BrandDto?> GetBrandAsync(Guid brandId, CancellationToken ct = default);
    Task<Result<BrandDto>> CreateBrandAsync(BrandInput input, CancellationToken ct = default);
    Task<Result<BrandDto>> UpdateBrandAsync(Guid brandId, BrandInput input, CancellationToken ct = default);
    Task<Result> SetBrandActiveAsync(Guid brandId, bool active, CancellationToken ct = default);

    Task<IReadOnlyList<LocationDto>> ListLocationsAsync(Guid? brandId = null, CancellationToken ct = default);
    Task<LocationDto?> GetLocationAsync(Guid locationId, CancellationToken ct = default);
    Task<Result<LocationDto>> CreateLocationAsync(Guid brandId, LocationInput input, CancellationToken ct = default);
    Task<Result<LocationDto>> UpdateLocationAsync(Guid locationId, LocationInput input, CancellationToken ct = default);
    Task<Result> SetLocationActiveAsync(Guid locationId, bool active, CancellationToken ct = default);

    Task<Result<IReadOnlyList<TableDto>>> ListTablesAsync(Guid locationId, CancellationToken ct = default);
    Task<Result<TableDto>> CreateTableAsync(Guid locationId, string? label, CancellationToken ct = default);
    Task<Result<TableDto>> RenameTableAsync(Guid locationId, Guid tableId, string? label, CancellationToken ct = default);
    Task<Result> DeleteTableAsync(Guid locationId, Guid tableId, CancellationToken ct = default);

    /// <summary>Ancestors of a Brand or Location of the current tenant; null when it does not exist in this tenant.</summary>
    Task<ScopeRef?> ResolveBrandAsync(Guid brandId, CancellationToken ct = default);
    Task<ScopeRef?> ResolveLocationAsync(Guid locationId, CancellationToken ct = default);
}

internal sealed class OrganizationStructure(TenancyDbContext db, MenuLab.SharedKernel.Tenancy.ITenantContext tenant, TimeProvider clock) : IOrganizationStructure
{
    public async Task<OrganizationDto?> GetOrganizationAsync(CancellationToken ct = default)
    {
        var org = await db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == tenant.OrganizationId, ct);
        return org is null ? null : new(org.Id, org.Name, org.IsSuspended, org.IsOwnerVerified, org.CreatedAt, org.SuspendedAt, org.SuspendedBy);
    }

    // ---- Brands ----

    public async Task<IReadOnlyList<BrandDto>> ListBrandsAsync(CancellationToken ct = default) =>
        (await db.Brands.AsNoTracking().OrderBy(b => b.Name).ToListAsync(ct)).Select(BrandDto.From).ToList();

    public async Task<BrandDto?> GetBrandAsync(Guid brandId, CancellationToken ct = default) =>
        await db.Brands.AsNoTracking().FirstOrDefaultAsync(b => b.Id == brandId, ct) is { } b ? BrandDto.From(b) : null;

    public async Task<Result<BrandDto>> CreateBrandAsync(BrandInput input, CancellationToken ct = default)
    {
        var validated = ValidateBrand(input);
        if (!validated.IsSuccess)
            return validated.Error!;

        var brand = Brand.Create(tenant.OrganizationId!.Value, input.Name!, validated.Value, clock.GetUtcNow());
        db.Brands.Add(brand);
        await db.SaveChangesAsync(ct);
        return BrandDto.From(brand);
    }

    public async Task<Result<BrandDto>> UpdateBrandAsync(Guid brandId, BrandInput input, CancellationToken ct = default)
    {
        var brand = await db.Brands.FirstOrDefaultAsync(b => b.Id == brandId, ct);
        if (brand is null)
            return Error.NotFound("brand");

        var validated = ValidateBrand(input);
        if (!validated.IsSuccess)
            return validated.Error!;

        brand.Rename(input.Name!);
        brand.SetLocaleDefaults(validated.Value);
        await db.SaveChangesAsync(ct);
        return BrandDto.From(brand);
    }

    public async Task<Result> SetBrandActiveAsync(Guid brandId, bool active, CancellationToken ct = default)
    {
        var brand = await db.Brands.FirstOrDefaultAsync(b => b.Id == brandId, ct);
        if (brand is null)
            return Error.NotFound("brand");
        if (active) brand.Reactivate(); else brand.Deactivate();
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    private static Result<LocaleSettings> ValidateBrand(BrandInput input)
    {
        var v = new Validator().Required(input.Name, "name");
        var locale = LocaleValidator.Validate(input.LocaleDefaults);
        if (!locale.IsSuccess)
            v.Merge(locale.Error!.Fields!, "localeDefaults");
        return v.HasErrors ? v.ToError() : locale.Value;
    }

    // ---- Locations ----

    public async Task<IReadOnlyList<LocationDto>> ListLocationsAsync(Guid? brandId = null, CancellationToken ct = default) =>
        (await db.Locations.AsNoTracking().Where(l => brandId == null || l.BrandId == brandId).OrderBy(l => l.Name).ToListAsync(ct))
            .Select(LocationDto.From).ToList();

    public async Task<LocationDto?> GetLocationAsync(Guid locationId, CancellationToken ct = default) =>
        await db.Locations.AsNoTracking().FirstOrDefaultAsync(l => l.Id == locationId, ct) is { } l ? LocationDto.From(l) : null;

    public async Task<Result<LocationDto>> CreateLocationAsync(Guid brandId, LocationInput input, CancellationToken ct = default)
    {
        var brand = await db.Brands.FirstOrDefaultAsync(b => b.Id == brandId, ct);
        if (brand is null)
            return Error.NotFound("brand");

        var slug = string.IsNullOrWhiteSpace(input.Slug) ? Location.SlugFrom(input.Name ?? "") : input.Slug;
        var v = new Validator().Required(input.Name, "name");
        v.Check(input.Type is null || Enum.IsDefined(input.Type.Value), "type", "Unknown location type.");
        await ValidateSlugAsync(v, slug, exceptLocationId: null, ct);

        LocaleSettings? locale = null;
        if (input.Locale is not null)
        {
            var validated = LocaleValidator.Validate(input.Locale);
            if (validated.IsSuccess) locale = validated.Value; else v.Merge(validated.Error!.Fields!, "locale");
        }
        if (v.HasErrors)
            return v.ToError();

        // Locale defaults are copied from the Brand at creation (not live-linked) unless given explicitly.
        var location = Location.Create(brand, input.Name!, input.Type ?? LocationType.Restaurant, slug, clock.GetUtcNow(), locale);
        db.Locations.Add(location);
        return await SaveLocationAsync(location, ct);
    }

    public async Task<Result<LocationDto>> UpdateLocationAsync(Guid locationId, LocationInput input, CancellationToken ct = default)
    {
        var location = await db.Locations.FirstOrDefaultAsync(l => l.Id == locationId, ct);
        if (location is null)
            return Error.NotFound("location");

        var v = new Validator().Required(input.Name, "name");
        v.Check(input.Type is null || Enum.IsDefined(input.Type.Value), "type", "Unknown location type.");
        if (input.Slug is not null)
            await ValidateSlugAsync(v, input.Slug, location.Id, ct);

        // Moving to another Brand is only possible within the same Organization: Brands of other tenants are invisible here.
        if (input.BrandId is { } newBrandId && newBrandId != location.BrandId && !await db.Brands.AnyAsync(b => b.Id == newBrandId, ct))
            v.Add("brandId", "The brand does not exist in this organization.");

        LocaleSettings? locale = null;
        if (input.Locale is not null)
        {
            var validated = LocaleValidator.Validate(input.Locale);
            if (validated.IsSuccess) locale = validated.Value; else v.Merge(validated.Error!.Fields!, "locale");
        }
        if (v.HasErrors)
            return v.ToError();

        location.Rename(input.Name!);
        if (input.Type is { } type) location.ChangeType(type);
        if (input.Slug is not null) location.ChangeSlug(input.Slug);
        if (locale is not null) location.SetLocale(locale);
        if (input.BrandId is { } brandId && brandId != location.BrandId)
            db.Entry(location).Property(l => l.BrandId).CurrentValue = brandId;
        return await SaveLocationAsync(location, ct);
    }

    public async Task<Result> SetLocationActiveAsync(Guid locationId, bool active, CancellationToken ct = default)
    {
        var location = await db.Locations.FirstOrDefaultAsync(l => l.Id == locationId, ct);
        if (location is null)
            return Error.NotFound("location");
        if (active) location.Reactivate(); else location.Deactivate();
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    /// <summary>Slugs are unique across the platform, so this one check deliberately looks past the tenant filter.</summary>
    private async Task ValidateSlugAsync(Validator v, string slug, Guid? exceptLocationId, CancellationToken ct)
    {
        if (!Location.IsValidSlug(slug))
        {
            v.Add("slug", "Use 3–80 lowercase letters, digits and single hyphens.");
            return;
        }
        var normalized = Location.NormalizeSlug(slug);
        var taken = await db.Locations.IgnoreQueryFilters([TenantQueryFilters.FilterName])
            .AnyAsync(l => l.Slug == normalized && l.Id != exceptLocationId, ct);
        v.Check(!taken, "slug", "This address is already taken.");
    }

    private async Task<Result<LocationDto>> SaveLocationAsync(Location location, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return LocationDto.From(location);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return Error.Validation("slug", "This address is already taken.");
        }
    }

    // ---- Tables ----

    public async Task<Result<IReadOnlyList<TableDto>>> ListTablesAsync(Guid locationId, CancellationToken ct = default)
    {
        var location = await db.Locations.AsNoTracking().FirstOrDefaultAsync(l => l.Id == locationId, ct);
        if (location is null)
            return Error.NotFound("location");
        var tables = await db.Tables.AsNoTracking().Where(t => t.LocationId == locationId).OrderBy(t => t.Label).ToListAsync(ct);
        return tables.Select(t => ToDto(t, location.Slug)).ToList();
    }

    public async Task<Result<TableDto>> CreateTableAsync(Guid locationId, string? label, CancellationToken ct = default)
    {
        var location = await db.Locations.FirstOrDefaultAsync(l => l.Id == locationId, ct);
        if (location is null)
            return Error.NotFound("location");

        var v = new Validator().Required(label, "label", maxLength: 50);
        if (!v.HasErrors)
            v.Check(!await db.Tables.AnyAsync(t => t.LocationId == locationId && t.Label == label!.Trim(), ct), "label", "A table with this label already exists at this location.");
        if (v.HasErrors)
            return v.ToError();

        var table = Table.Create(location, label!, clock.GetUtcNow());
        db.Tables.Add(table);
        return await SaveTableAsync(table, location.Slug, ct);
    }

    public async Task<Result<TableDto>> RenameTableAsync(Guid locationId, Guid tableId, string? label, CancellationToken ct = default)
    {
        var location = await db.Locations.AsNoTracking().FirstOrDefaultAsync(l => l.Id == locationId, ct);
        var table = await db.Tables.FirstOrDefaultAsync(t => t.Id == tableId && t.LocationId == locationId, ct);
        if (location is null || table is null)
            return Error.NotFound("table");

        var v = new Validator().Required(label, "label", maxLength: 50);
        if (!v.HasErrors)
            v.Check(!await db.Tables.AnyAsync(t => t.LocationId == locationId && t.Id != tableId && t.Label == label!.Trim(), ct), "label", "A table with this label already exists at this location.");
        if (v.HasErrors)
            return v.ToError();

        table.Relabel(label!);
        return await SaveTableAsync(table, location.Slug, ct);
    }

    public async Task<Result> DeleteTableAsync(Guid locationId, Guid tableId, CancellationToken ct = default)
    {
        var table = await db.Tables.FirstOrDefaultAsync(t => t.Id == tableId && t.LocationId == locationId, ct);
        if (table is null)
            return Error.NotFound("table");
        db.Tables.Remove(table);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    private async Task<Result<TableDto>> SaveTableAsync(Table table, string slug, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return ToDto(table, slug);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return Error.Validation("label", "A table with this label already exists at this location.");
        }
    }

    private static TableDto ToDto(Table t, string slug) => new(t.Id, t.LocationId, t.Label, GuestPaths.ForTable(slug, t.Label));

    // ---- Scope resolution ----

    public async Task<ScopeRef?> ResolveBrandAsync(Guid brandId, CancellationToken ct = default) =>
        await db.Brands.AsNoTracking().Where(b => b.Id == brandId).Select(b => new ScopeRef(b.OrganizationId, b.Id, null)).FirstOrDefaultAsync(ct);

    public async Task<ScopeRef?> ResolveLocationAsync(Guid locationId, CancellationToken ct = default) =>
        await db.Locations.AsNoTracking().Where(l => l.Id == locationId).Select(l => new ScopeRef(l.OrganizationId, l.BrandId, l.Id)).FirstOrDefaultAsync(ct);

    private static bool IsUniqueViolation(DbUpdateException ex) => ex.InnerException is SqlException { Number: 2601 or 2627 };
}
