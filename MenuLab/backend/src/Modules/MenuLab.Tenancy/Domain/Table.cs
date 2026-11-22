using MenuLab.SharedKernel;
using MenuLab.SharedKernel.Tenancy;

namespace MenuLab.Tenancy.Domain;

/// <summary>An optional seating spot in a Location, with its own QR address <c>/v/{slug}/t/{label}</c>.</summary>
public sealed class Table : ITenantOwned
{
    private Table() { }

    public Guid Id { get; private set; }
    public Guid OrganizationId { get; private set; }
    public Guid LocationId { get; private set; }
    public string Label { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }

    public static Table Create(Location location, string label, DateTimeOffset now) => new()
    {
        Id = Ids.New(),
        OrganizationId = location.OrganizationId,
        LocationId = location.Id,
        Label = label.Trim(),
        CreatedAt = now,
    };

    public void Relabel(string label) => Label = label.Trim();
}
