using System.Diagnostics.Metrics;

namespace MenuLab.SharedKernel.Observability;

/// <summary>Sign-in outcomes recorded by <see cref="MenuLabMetrics.SignInAttempts"/>.</summary>
public static class SignInOutcomes
{
    public const string Succeeded = "succeeded";
    public const string Failed = "failed";
    public const string LockedOut = "locked_out";
    public const string Suspended = "refused_suspended";
}

/// <summary>Domain metrics of the observability spec, on the <c>MenuLab</c> meter. Tags carry IDs and categories only, never personal data.</summary>
public sealed class MenuLabMetrics
{
    public const string MeterName = "MenuLab";

    private readonly Counter<long> _signInAttempts;
    private readonly Counter<long> _guestSessionsCreated;
    private readonly Counter<long> _capabilityChanges;
    private readonly Counter<long> _capabilityRejections;

    public MenuLabMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);
        _signInAttempts = meter.CreateCounter<long>("menulab.sign_in.attempts", description: "Staff and guest sign-in attempts by audience and outcome.");
        _guestSessionsCreated = meter.CreateCounter<long>("menulab.guest_sessions.created", description: "Anonymous guest sessions created.");
        _capabilityChanges = meter.CreateCounter<long>("menulab.capability_settings.changes", description: "Guest capability setting and lock changes.");
        _capabilityRejections = meter.CreateCounter<long>("menulab.capability_settings.rejected_no_way_in", description: "Capability changes rejected because a Location would have no guest entry method.");
    }

    /// <param name="audience">"staff" or "guest".</param>
    /// <param name="method">"password", "two_factor", "passkey" or "external".</param>
    public void SignInAttempt(string audience, string outcome, string method) =>
        _signInAttempts.Add(1, new("menulab.audience", audience), new("menulab.sign_in.outcome", outcome), new("menulab.sign_in.method", method));

    public void GuestSessionCreated(Guid organizationId, Guid locationId) =>
        _guestSessionsCreated.Add(1, new(TelemetryTags.OrganizationId, organizationId.ToString()), new(TelemetryTags.LocationId, locationId.ToString()));

    public void CapabilityChanged(Guid organizationId, string level, string capability) =>
        _capabilityChanges.Add(1, new(TelemetryTags.OrganizationId, organizationId.ToString()), new("menulab.capability.level", level), new("menulab.capability.key", capability));

    public void CapabilityRejectedNoWayIn(Guid organizationId, string level, string capability) =>
        _capabilityRejections.Add(1, new(TelemetryTags.OrganizationId, organizationId.ToString()), new("menulab.capability.level", level), new("menulab.capability.key", capability));
}

public static class TelemetryTags
{
    public const string OrganizationId = "menulab.organization.id";
    public const string BrandId = "menulab.brand.id";
    public const string LocationId = "menulab.location.id";
    public const string Audience = "menulab.audience";
}
