using MenuLab.SharedKernel;

namespace MenuLab.Tenancy.Domain;

/// <summary>The legal business holding the account: the tenant.</summary>
public sealed class Organization
{
    private Organization() { }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? OwnerVerifiedAt { get; private set; }
    public DateTimeOffset? SuspendedAt { get; private set; }
    public Guid? SuspendedBy { get; private set; }
    public DateTimeOffset? ReinstatedAt { get; private set; }
    public Guid? ReinstatedBy { get; private set; }

    public bool IsSuspended => SuspendedAt is not null;
    public bool IsOwnerVerified => OwnerVerifiedAt is not null;

    public static Organization Create(string name, DateTimeOffset now) => new()
    {
        Id = Ids.New(),
        Name = name.Trim(),
        CreatedAt = now,
    };

    public void Rename(string name) => Name = name.Trim();

    public void MarkOwnerVerified(DateTimeOffset now) => OwnerVerifiedAt ??= now;

    public void Suspend(Guid by, DateTimeOffset now)
    {
        if (IsSuspended)
            return;
        SuspendedAt = now;
        SuspendedBy = by;
    }

    public void Reinstate(Guid by, DateTimeOffset now)
    {
        if (!IsSuspended)
            return;
        SuspendedAt = null;
        SuspendedBy = null;
        ReinstatedAt = now;
        ReinstatedBy = by;
    }
}
