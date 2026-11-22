using MenuLab.SharedKernel;
using MenuLab.SharedKernel.Tenancy;

namespace MenuLab.Identity.Domain;

/// <summary>
/// An anonymous (or upgraded) guest visit bound to one Location and optionally a table (D5). Not an Identity user.
/// Expires after 4 hours without activity; upgrading sets <see cref="GuestUserId"/> and keeps the Location/table.
/// </summary>
public sealed class GuestSession : ITenantOwned
{
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromHours(4);

    private GuestSession() { }

    public Guid Id { get; private set; }
    public Guid OrganizationId { get; private set; }
    public Guid LocationId { get; private set; }
    public Guid? TableId { get; private set; }
    public Guid? GuestUserId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset LastSeenAt { get; private set; }

    internal static GuestSession Start(Guid organizationId, Guid locationId, Guid? tableId, DateTimeOffset now) => new()
    {
        Id = Ids.New(),
        OrganizationId = organizationId,
        LocationId = locationId,
        TableId = tableId,
        CreatedAt = now,
        LastSeenAt = now,
    };

    public bool IsExpired(DateTimeOffset now) => now - LastSeenAt > IdleTimeout;

    internal void Touch(DateTimeOffset now) => LastSeenAt = now;

    internal void MoveToTable(Guid? tableId) => TableId = tableId ?? TableId;

    internal void AttachGuest(Guid guestUserId) => GuestUserId = guestUserId;

    internal void DetachGuest() => GuestUserId = null;
}
