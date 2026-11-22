using MenuLab.SharedKernel;
using MenuLab.SharedKernel.Tenancy;

namespace MenuLab.Governance.Domain;

/// <summary>The hierarchy level a setting belongs to. Platform is the catalog default, never stored.</summary>
public enum SettingLevel
{
    Platform,
    Organization,
    Brand,
    Location,
}

/// <summary>An explicit on/off setting of one capability at one level; absence means inherit. Only Organization/Brand may lock.</summary>
public sealed class CapabilitySetting : ITenantOwned
{
    private CapabilitySetting() { }

    public Guid Id { get; private set; }
    public Guid OrganizationId { get; private set; }
    public SettingLevel ScopeType { get; private set; }
    public Guid ScopeId { get; private set; }
    public string CapabilityKey { get; private set; } = "";
    public CapabilityValue Value { get; private set; }
    public bool IsLocked { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public Guid UpdatedBy { get; private set; }

    internal static CapabilitySetting Create(Guid organizationId, SettingLevel level, Guid scopeId, string key, CapabilityValue value, bool locked, Guid by, DateTimeOffset now) => new()
    {
        Id = Ids.New(), OrganizationId = organizationId, ScopeType = level, ScopeId = scopeId, CapabilityKey = key,
        Value = value, IsLocked = locked, UpdatedAt = now, UpdatedBy = by,
    };

    internal void Change(CapabilityValue value, bool locked, Guid by, DateTimeOffset now)
    {
        Value = value;
        IsLocked = locked;
        UpdatedAt = now;
        UpdatedBy = by;
    }
}

/// <summary>Audit trail of every setting or lock change.</summary>
public sealed class CapabilityAuditEntry : ITenantOwned
{
    private CapabilityAuditEntry() { }

    public Guid Id { get; private set; }
    public Guid OrganizationId { get; private set; }
    public SettingLevel ScopeType { get; private set; }
    public Guid ScopeId { get; private set; }
    public string CapabilityKey { get; private set; } = "";
    public CapabilityValue? OldValue { get; private set; }
    public bool OldIsLocked { get; private set; }
    public CapabilityValue? NewValue { get; private set; }
    public bool NewIsLocked { get; private set; }
    public Guid ChangedBy { get; private set; }
    public DateTimeOffset ChangedAt { get; private set; }

    internal static CapabilityAuditEntry Record(Guid organizationId, SettingLevel level, Guid scopeId, string key,
        CapabilityValue? oldValue, bool oldLocked, CapabilityValue? newValue, bool newLocked, Guid by, DateTimeOffset now) => new()
    {
        Id = Ids.New(), OrganizationId = organizationId, ScopeType = level, ScopeId = scopeId, CapabilityKey = key,
        OldValue = oldValue, OldIsLocked = oldLocked, NewValue = newValue, NewIsLocked = newLocked, ChangedBy = by, ChangedAt = now,
    };
}
