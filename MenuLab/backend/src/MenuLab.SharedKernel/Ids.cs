namespace MenuLab.SharedKernel;

/// <summary>Identifier generation: GUID version 7 — time-ordered, generated in the app, not guessable like integers.</summary>
public static class Ids
{
    public static Guid New() => Guid.CreateVersion7();

    public static Guid New(DateTimeOffset timestamp) => Guid.CreateVersion7(timestamp);
}
