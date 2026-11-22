using MenuLab.Tenancy.Domain;

namespace MenuLab.Tenancy.Services;

public sealed record BrandInput(string? Name, LocaleSettings? LocaleDefaults);

public sealed record LocationInput(string? Name, LocationType? Type, string? Slug, LocaleSettings? Locale, Guid? BrandId = null);

public sealed record BrandDto(Guid Id, string Name, bool IsActive, LocaleSettings LocaleDefaults)
{
    internal static BrandDto From(Brand b) => new(b.Id, b.Name, b.IsActive, b.LocaleDefaults);
}

public sealed record LocationDto(Guid Id, Guid BrandId, string Name, LocationType Type, string Slug, bool IsActive, LocaleSettings Locale, string GuestPath)
{
    internal static LocationDto From(Location l) => new(l.Id, l.BrandId, l.Name, l.Type, l.Slug, l.IsActive, l.Locale, GuestPaths.ForLocation(l.Slug));
}

public sealed record TableDto(Guid Id, Guid LocationId, string Label, string GuestPath);

public sealed record OrganizationDto(Guid Id, string Name, bool IsSuspended, bool IsOwnerVerified, DateTimeOffset CreatedAt, DateTimeOffset? SuspendedAt, Guid? SuspendedBy);

/// <summary>Ancestors of a back-office scope, used for scoped authorization and telemetry.</summary>
public sealed record ScopeRef(Guid OrganizationId, Guid? BrandId = null, Guid? LocationId = null);

/// <summary>The guest QR addresses: <c>/v/{slug}</c> for a Location, <c>/v/{slug}/t/{label}</c> for a table.</summary>
public static class GuestPaths
{
    public static string ForLocation(string slug) => $"/v/{slug}";

    public static string ForTable(string slug, string label) => $"/v/{slug}/t/{Uri.EscapeDataString(label)}";
}
