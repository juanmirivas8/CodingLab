using MenuLab.SharedKernel;
using MenuLab.SharedKernel.Tenancy;

namespace MenuLab.Identity.Domain;

/// <summary>An emailed invitation to a role at a scope: valid 7 days, usable once. Only a hash of the token is stored.</summary>
public sealed class StaffInvitation : ITenantOwned
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    private StaffInvitation() { }

    public Guid Id { get; private set; }
    public Guid OrganizationId { get; private set; }
    public string Email { get; private set; } = "";
    public StaffRole Role { get; private set; }
    public ScopeType ScopeType { get; private set; }
    public Guid ScopeId { get; private set; }
    public string TokenHash { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? AcceptedAt { get; private set; }
    public Guid? AcceptedBy { get; private set; }

    internal static StaffInvitation Create(Guid organizationId, string email, StaffRole role, ScopeType scopeType, Guid scopeId, string tokenHash, Guid createdBy, DateTimeOffset now) => new()
    {
        Id = Ids.New(),
        OrganizationId = organizationId,
        Email = email.Trim(),
        Role = role,
        ScopeType = scopeType,
        ScopeId = scopeId,
        TokenHash = tokenHash,
        CreatedAt = now,
        CreatedBy = createdBy,
        ExpiresAt = now + Lifetime,
    };

    public bool IsUsable(DateTimeOffset now) => AcceptedAt is null && now < ExpiresAt;

    internal void Accept(Guid staffUserId, DateTimeOffset now)
    {
        AcceptedAt = now;
        AcceptedBy = staffUserId;
    }
}
