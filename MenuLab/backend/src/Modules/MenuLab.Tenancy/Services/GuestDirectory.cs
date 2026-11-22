using MenuLab.SharedKernel.Persistence;
using MenuLab.Tenancy.Domain;
using MenuLab.Tenancy.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MenuLab.Tenancy.Services;

public enum GuestUnavailableReason
{
    NotFound,
    LocationInactive,
    BrandInactive,
    OrganizationSuspended,
    /// <summary>The Org Owner has not verified their email yet ("not yet available").</summary>
    NotYetAvailable,
}

/// <summary>What a guest address resolves to when the Location is reachable.</summary>
public sealed record GuestEntry(
    Guid OrganizationId, Guid BrandId, string BrandName, Guid LocationId, string LocationName, string Slug,
    LocationType Type, LocaleSettings Locale, Guid? TableId, string? TableLabel);

public sealed record GuestLookup(GuestEntry? Entry, GuestUnavailableReason? Reason)
{
    public bool IsAvailable => Entry is not null;
}

/// <summary>
/// Resolves guest addresses (<c>/v/{slug}</c>, <c>/v/{slug}/t/{label}</c>) before any tenant is known. Slugs are platform-wide,
/// so this narrowly named service looks past the tenant filter; callers then set the tenant from the result.
/// </summary>
public interface IGuestDirectory
{
    Task<GuestLookup> FindAsync(string slug, string? tableLabel = null, CancellationToken ct = default);

    /// <summary>Re-checks reachability of a known Location (e.g. for an existing guest session).</summary>
    Task<GuestLookup> FindByLocationIdAsync(Guid locationId, Guid? tableId = null, CancellationToken ct = default);
}

internal sealed class GuestDirectory(TenancyDbContext db) : IGuestDirectory
{
    public Task<GuestLookup> FindAsync(string slug, string? tableLabel = null, CancellationToken ct = default)
    {
        var normalized = Location.NormalizeSlug(slug);
        return LookupAsync(l => l.Slug == normalized, tableLabel, null, ct);
    }

    public Task<GuestLookup> FindByLocationIdAsync(Guid locationId, Guid? tableId = null, CancellationToken ct = default) =>
        LookupAsync(l => l.Id == locationId, null, tableId, ct);

    private async Task<GuestLookup> LookupAsync(System.Linq.Expressions.Expression<Func<Location, bool>> match, string? tableLabel, Guid? tableId, CancellationToken ct)
    {
        var row = await (
            from l in db.Locations.IgnoreQueryFilters([TenantQueryFilters.FilterName]).Where(match)
            join b in db.Brands.IgnoreQueryFilters([TenantQueryFilters.FilterName]) on l.BrandId equals b.Id
            join o in db.Organizations on l.OrganizationId equals o.Id
            select new { Location = l, Brand = b, Organization = o }).AsNoTracking().FirstOrDefaultAsync(ct);

        if (row is null)
            return new(null, GuestUnavailableReason.NotFound);
        if (row.Organization.IsSuspended)
            return new(null, GuestUnavailableReason.OrganizationSuspended);
        if (!row.Organization.IsOwnerVerified)
            return new(null, GuestUnavailableReason.NotYetAvailable);
        if (!row.Brand.IsActive)
            return new(null, GuestUnavailableReason.BrandInactive);
        if (!row.Location.IsActive)
            return new(null, GuestUnavailableReason.LocationInactive);

        Table? table = null;
        if (tableLabel is not null || tableId is not null)
        {
            var label = tableLabel?.Trim();
            table = await db.Tables.IgnoreQueryFilters([TenantQueryFilters.FilterName]).AsNoTracking()
                .FirstOrDefaultAsync(t => t.LocationId == row.Location.Id && (tableId != null ? t.Id == tableId : t.Label == label), ct);
            if (table is null)
                return new(null, GuestUnavailableReason.NotFound);
        }

        var location = row.Location;
        return new(new GuestEntry(location.OrganizationId, location.BrandId, row.Brand.Name, location.Id, location.Name, location.Slug,
            location.Type, location.Locale, table?.Id, table?.Label), null);
    }
}
