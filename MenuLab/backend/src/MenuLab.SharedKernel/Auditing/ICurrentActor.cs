namespace MenuLab.SharedKernel.Auditing;

public enum Audience
{
    Anonymous,
    Staff,
    Guest,
}

/// <summary>Who is acting in the current request. People are referenced by internal IDs only, never by email.</summary>
public interface ICurrentActor
{
    Audience Audience { get; }

    /// <summary>The staff or guest user ID, or null for anonymous callers.</summary>
    Guid? UserId { get; }
}

/// <summary>"Who did it and when", stored with audited changes.</summary>
public readonly record struct AuditStamp(Guid? ActorId, DateTimeOffset At)
{
    public static AuditStamp Now(ICurrentActor actor, TimeProvider clock) => new(actor.UserId, clock.GetUtcNow());
}
