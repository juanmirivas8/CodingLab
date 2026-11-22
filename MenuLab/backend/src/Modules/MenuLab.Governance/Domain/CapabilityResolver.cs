namespace MenuLab.Governance.Domain;

/// <summary>An explicit setting as seen by resolution: its value and whether it is locked.</summary>
public readonly record struct LevelSetting(CapabilityValue Value, bool IsLocked);

/// <summary>The effective value of a capability at a Location, where it comes from and which level (if any) locks it.</summary>
public sealed record EffectiveValue(CapabilityValue Value, SettingLevel Source, SettingLevel? LockedBy)
{
    public bool IsOn => Value == CapabilityValue.On;
}

/// <summary>
/// Pure resolution of a capability (D8), in the spec's order: the highest level holding a lock (Organization before Brand);
/// otherwise the nearest explicit setting (Location, then Brand, then Organization); otherwise the platform default.
/// A lock at Location level is not possible and is ignored.
/// </summary>
public static class CapabilityResolver
{
    public static EffectiveValue Resolve(CapabilityDefinition capability, LevelSetting? organization, LevelSetting? brand, LevelSetting? location)
    {
        if (organization is { IsLocked: true } orgLock)
            return new(orgLock.Value, SettingLevel.Organization, SettingLevel.Organization);
        if (brand is { IsLocked: true } brandLock)
            return new(brandLock.Value, SettingLevel.Brand, SettingLevel.Brand);
        if (location is { } l)
            return new(l.Value, SettingLevel.Location, null);
        if (brand is { } b)
            return new(b.Value, SettingLevel.Brand, null);
        if (organization is { } o)
            return new(o.Value, SettingLevel.Organization, null);
        return new(capability.PlatformDefault, SettingLevel.Platform, null);
    }

    /// <summary>
    /// Whether a Location has at least one way in: anonymous access, or a sign-in method that is both effective and
    /// configured on the platform (<paramref name="isProviderConfigured"/>; email and password is always configured).
    /// </summary>
    public static bool HasGuestEntry(IReadOnlyDictionary<string, EffectiveValue> effective, Func<string, bool> isProviderConfigured) =>
        CapabilityCatalog.All.Where(c => c.IsEntryMethod).Any(c =>
            effective.TryGetValue(c.Key, out var value) && value.IsOn && (c.ExternalProvider is null || isProviderConfigured(c.ExternalProvider)));
}
