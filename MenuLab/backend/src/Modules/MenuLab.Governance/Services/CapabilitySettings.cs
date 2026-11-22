using MenuLab.Governance.Domain;
using MenuLab.Governance.Persistence;
using MenuLab.SharedKernel.Observability;
using MenuLab.SharedKernel.Results;
using MenuLab.SharedKernel.Tenancy;
using MenuLab.Tenancy.Services;
using Microsoft.EntityFrameworkCore;

namespace MenuLab.Governance.Services;

/// <summary>Whether a guest login provider is configured on the platform. Implemented by the Identity module.</summary>
public interface IGuestProviderAvailability
{
    bool IsConfigured(string provider);
}

/// <summary>A capability as shown for one level of the back office, with the explanation of its effective value.</summary>
public sealed record CapabilityView(
    string Key,
    string Description,
    CapabilityKind Kind,
    CapabilityValue PlatformDefault,
    CapabilityValue? Setting,
    bool IsLocked,
    CapabilityValue Effective,
    SettingLevel Source,
    string? SourceName,
    SettingLevel? LockedBy,
    string? LockedByName,
    bool IsSettingOverridden,
    bool IsLockedAbove);

public sealed record CapabilityChange(Guid OrganizationId, SettingLevel Level, string Key);

/// <summary>Guest capability settings per level, locks, the "always a way in" rule and the audit trail (governance spec).</summary>
public interface ICapabilitySettings
{
    Task<Result<IReadOnlyList<CapabilityView>>> GetAsync(SettingLevel level, Guid scopeId, CancellationToken ct = default);

    /// <param name="value">On/Off, or null to inherit (remove this level's setting).</param>
    Task<Result> SetAsync(SettingLevel level, Guid scopeId, string key, CapabilityValue? value, bool locked, Guid actorId, CancellationToken ct = default);

    Task<IReadOnlyList<CapabilityAuditEntry>> AuditAsync(int take = 100, CancellationToken ct = default);
}

internal sealed class CapabilitySettings(
    GovernanceDbContext db,
    IOrganizationStructure structure,
    IGuestProviderAvailability providers,
    TimeProvider clock,
    MenuLabMetrics metrics,
    Microsoft.Extensions.Logging.ILogger<CapabilitySettings> logger) : ICapabilitySettings
{

    private sealed record Hierarchy(OrganizationDto Organization, IReadOnlyList<BrandDto> Brands, IReadOnlyList<LocationDto> Locations, List<CapabilitySetting> Settings)
    {
        public string NameOf(SettingLevel level, ScopeRef scope) => level switch
        {
            SettingLevel.Organization => Organization.Name,
            SettingLevel.Brand => Brands.FirstOrDefault(b => b.Id == scope.BrandId)?.Name ?? "",
            SettingLevel.Location => Locations.FirstOrDefault(l => l.Id == scope.LocationId)?.Name ?? "",
            _ => "MenuLab",
        };
    }

    public async Task<Result<IReadOnlyList<CapabilityView>>> GetAsync(SettingLevel level, Guid scopeId, CancellationToken ct = default)
    {
        var h = await LoadAsync(ct);
        if (ScopeOf(h, level, scopeId) is not { } scope)
            return Error.NotFound("scope");

        var views = CapabilityCatalog.All.Select(c =>
        {
            var org = Setting(h, SettingLevel.Organization, scope.OrganizationId, c.Key);
            var brand = level >= SettingLevel.Brand ? Setting(h, SettingLevel.Brand, scope.BrandId, c.Key) : null;
            var location = level == SettingLevel.Location ? Setting(h, SettingLevel.Location, scope.LocationId, c.Key) : null;
            var own = level switch { SettingLevel.Organization => org, SettingLevel.Brand => brand, _ => location };
            var effective = CapabilityResolver.Resolve(c, org, brand, location);
            var lockedAbove = effective.LockedBy is { } by && by < level;
            return new CapabilityView(c.Key, c.Description, c.Kind, c.PlatformDefault, own?.Value, own?.IsLocked ?? false,
                effective.Value, effective.Source, effective.Source == SettingLevel.Platform ? null : h.NameOf(effective.Source, scope),
                effective.LockedBy, effective.LockedBy is { } l ? h.NameOf(l, scope) : null,
                IsSettingOverridden: own is not null && lockedAbove, IsLockedAbove: lockedAbove);
        }).ToList();
        return views;
    }

    public async Task<Result> SetAsync(SettingLevel level, Guid scopeId, string key, CapabilityValue? value, bool locked, Guid actorId, CancellationToken ct = default)
    {
        if (CapabilityCatalog.Find(key) is null)
            return Error.NotFound("capability");
        if (locked && level == SettingLevel.Location)
            return Error.Validation("locked", "Only an Organization or a Brand can lock a capability.");
        if (locked && value is null)
            return Error.Validation("value", "Choose on or off before locking.");

        var h = await LoadAsync(ct);
        if (ScopeOf(h, level, scopeId) is not { } scope)
            return Error.NotFound("scope");

        // A lock above this level forbids changing the capability here.
        foreach (var above in new[] { SettingLevel.Organization, SettingLevel.Brand }.Where(a => a < level))
        {
            var aboveId = above == SettingLevel.Organization ? scope.OrganizationId : scope.BrandId;
            if (Setting(h, above, aboveId, key) is { IsLocked: true })
                return Error.Conflict("locked", $"This capability is locked by the {above} {h.NameOf(above, scope)}.");
        }

        var change = new CapabilityChange(scope.OrganizationId, level, key);
        var proposed = value is null ? (LevelSetting?)null : new LevelSetting(value.Value, locked);
        var blocked = AffectedLocations(h, level, scope)
            .Where(l => !HasWayIn(h, l, level, key, proposed))
            .Select(l => l.Name).ToList();
        if (blocked.Count > 0)
        {
            metrics.CapabilityRejectedNoWayIn(change.OrganizationId, change.Level.ToString(), change.Key);
            Microsoft.Extensions.Logging.LoggerExtensions.LogWarning(logger, "Capability {CapabilityKey} change at {Level} rejected: {BlockedLocations} Location(s) would have no guest entry method", key, level, blocked.Count);
            return Error.Conflict("no_way_in", $"Guests would have no way to enter {string.Join(", ", blocked)}. Keep anonymous access or at least one configured sign-in method on.");
        }

        var now = clock.GetUtcNow();
        var existing = h.Settings.FirstOrDefault(s => s.ScopeType == level && s.ScopeId == scopeId && s.CapabilityKey == key);
        if (existing?.Value == value && (existing?.IsLocked ?? false) == locked)
            return Result.Success(); // nothing changes, nothing to audit

        db.AuditEntries.Add(CapabilityAuditEntry.Record(scope.OrganizationId, level, scopeId, key,
            existing?.Value, existing?.IsLocked ?? false, value, locked, actorId, now));
        if (value is null)
        {
            if (existing is not null) db.Settings.Remove(existing);
        }
        else if (existing is null)
        {
            db.Settings.Add(CapabilitySetting.Create(scope.OrganizationId, level, scopeId, key, value.Value, locked, actorId, now));
        }
        else
        {
            existing.Change(value.Value, locked, actorId, now);
        }

        await db.SaveChangesAsync(ct); // setting and audit entry in one transaction
        metrics.CapabilityChanged(change.OrganizationId, change.Level.ToString(), change.Key);
        Microsoft.Extensions.Logging.LoggerExtensions.LogInformation(logger, "Capability {CapabilityKey} set to {Value} (locked: {Locked}) at {Level} {ScopeId} by {ActorId}", key, value?.ToString() ?? "inherit", locked, level, scopeId, actorId);
        return Result.Success();
    }

    public async Task<IReadOnlyList<CapabilityAuditEntry>> AuditAsync(int take = 100, CancellationToken ct = default) =>
        await db.AuditEntries.AsNoTracking().OrderByDescending(a => a.ChangedAt).Take(take).ToListAsync(ct);

    private async Task<Hierarchy> LoadAsync(CancellationToken ct)
    {
        var org = await structure.GetOrganizationAsync(ct) ?? throw new InvalidOperationException("No tenant organization.");
        var settings = await db.Settings.ToListAsync(ct); // tenant-filtered: this Organization only
        return new Hierarchy(org, await structure.ListBrandsAsync(ct), await structure.ListLocationsAsync(null, ct), settings);
    }

    private static ScopeRef? ScopeOf(Hierarchy h, SettingLevel level, Guid scopeId) => level switch
    {
        SettingLevel.Organization when scopeId == h.Organization.Id => new ScopeRef(scopeId),
        SettingLevel.Brand when h.Brands.Any(b => b.Id == scopeId) => new ScopeRef(h.Organization.Id, scopeId),
        SettingLevel.Location when h.Locations.FirstOrDefault(l => l.Id == scopeId) is { } l => new ScopeRef(h.Organization.Id, l.BrandId, l.Id),
        _ => null,
    };

    private static LevelSetting? Setting(Hierarchy h, SettingLevel level, Guid? scopeId, string key) =>
        h.Settings.FirstOrDefault(s => s.ScopeType == level && s.ScopeId == scopeId && s.CapabilityKey == key) is { } s
            ? new LevelSetting(s.Value, s.IsLocked) : null;

    /// <summary>Active Locations (of active Brands) whose effective values a change at this scope can affect.</summary>
    private static IEnumerable<LocationDto> AffectedLocations(Hierarchy h, SettingLevel level, ScopeRef scope) =>
        h.Locations.Where(l => l.IsActive && h.Brands.Any(b => b.Id == l.BrandId && b.IsActive) && level switch
        {
            SettingLevel.Organization => true,
            SettingLevel.Brand => l.BrandId == scope.BrandId,
            _ => l.Id == scope.LocationId,
        });

    private bool HasWayIn(Hierarchy h, LocationDto location, SettingLevel level, string key, LevelSetting? proposed)
    {
        var scopeIds = new Dictionary<SettingLevel, Guid> { [SettingLevel.Organization] = h.Organization.Id, [SettingLevel.Brand] = location.BrandId, [SettingLevel.Location] = location.Id };
        var relevant = h.Settings.Where(s => scopeIds.TryGetValue(s.ScopeType, out var id) && s.ScopeId == id);
        var resolved = CapabilityResolution.Resolve(relevant, (level, key, proposed));
        return CapabilityResolver.HasGuestEntry(resolved.ToDictionary(r => r.Key, r => r.Value.Effective), providers.IsConfigured);
    }
}
