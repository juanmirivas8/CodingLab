using MenuLab.SharedKernel;

namespace MenuLab.Identity.Domain;

/// <summary>
/// Links one staff account, one role and one scope (D6). Not tenant-filtered: a staff account's assignments are
/// read across Organizations to find where they may work. Platform Admin has no Organization and no scope ID.
/// </summary>
public sealed class RoleAssignment
{
    private RoleAssignment() { }

    public Guid Id { get; private set; }
    public Guid StaffUserId { get; private set; }
    public StaffRole Role { get; private set; }
    public ScopeType ScopeType { get; private set; }
    public Guid? ScopeId { get; private set; }
    public Guid? OrganizationId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Guid? CreatedBy { get; private set; }

    internal static RoleAssignment Create(Guid staffUserId, StaffRole role, ScopeType scopeType, Guid? scopeId, Guid? organizationId, Guid? createdBy, DateTimeOffset now) => new()
    {
        Id = Ids.New(),
        StaffUserId = staffUserId,
        Role = role,
        ScopeType = scopeType,
        ScopeId = scopeId,
        OrganizationId = organizationId,
        CreatedAt = now,
        CreatedBy = createdBy,
    };
}
