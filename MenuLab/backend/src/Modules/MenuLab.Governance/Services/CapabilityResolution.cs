using MenuLab.Governance.Domain;
using MenuLab.Governance.Persistence;
using MenuLab.Tenancy.Services;
using Microsoft.EntityFrameworkCore;

namespace MenuLab.Governance.Services;

/// <summary>A capability as resolved for one Location.</summary>
public sealed record LocationCapability(CapabilityDefinition Definition, EffectiveValue Effective, LevelSetting? LocationSetting)
{
    /// <summary>The Location has its own setting, but a higher lock overrides it (it becomes effective again when unlocked).</summary>
    public bool IsLocationSettingOverridden => LocationSetting is not null && Effective.LockedBy is not null;
}

/// <summary>Batch resolution of every capability for a Location in one query over its three levels.</summary>
public interface ICapabilityResolution
{
    Task<IReadOnlyDictionary<string, LocationCapability>> ForLocationAsync(ScopeRef location, CancellationToken ct = default);
}

internal sealed class CapabilityResolution(GovernanceDbContext db) : ICapabilityResolution
{
    public async Task<IReadOnlyDictionary<string, LocationCapability>> ForLocationAsync(ScopeRef location, CancellationToken ct = default)
    {
        var settings = await db.Settings.AsNoTracking()
            .Where(s => (s.ScopeType == SettingLevel.Organization && s.ScopeId == location.OrganizationId)
                     || (s.ScopeType == SettingLevel.Brand && s.ScopeId == location.BrandId)
                     || (s.ScopeType == SettingLevel.Location && s.ScopeId == location.LocationId))
            .ToListAsync(ct);
        return Resolve(settings);
    }

    internal static IReadOnlyDictionary<string, LocationCapability> Resolve(IEnumerable<CapabilitySetting> settings, (SettingLevel Level, string Key, LevelSetting? Setting)? overrideWith = null)
    {
        var byLevel = settings.ToDictionary(s => (s.ScopeType, s.CapabilityKey), s => (LevelSetting?)new LevelSetting(s.Value, s.IsLocked));
        if (overrideWith is { } o)
        {
            if (o.Setting is null) byLevel.Remove((o.Level, o.Key));
            else byLevel[(o.Level, o.Key)] = o.Setting;
        }

        return CapabilityCatalog.All.ToDictionary(c => c.Key, c =>
        {
            var org = byLevel.GetValueOrDefault((SettingLevel.Organization, c.Key));
            var brand = byLevel.GetValueOrDefault((SettingLevel.Brand, c.Key));
            var location = byLevel.GetValueOrDefault((SettingLevel.Location, c.Key));
            return new LocationCapability(c, CapabilityResolver.Resolve(c, org, brand, location), location);
        });
    }
}
