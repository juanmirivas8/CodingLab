namespace MenuLab.Tenancy.Domain;

/// <summary>Fixed list of Location types, used for display and defaults only.</summary>
public enum LocationType
{
    Restaurant,
    Bar,
    Cafe,
    FoodTruck,
    Kiosk,
    Other,
}

/// <summary>Whether shown prices include tax (EU VAT style) or tax is added later (US sales-tax style).</summary>
public enum TaxDisplayMode
{
    TaxInclusive,
    TaxExclusive,
}
