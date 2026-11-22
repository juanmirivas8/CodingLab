namespace MenuLab.Identity.Auth;

/// <summary>Authentication schemes and policies. Staff and guests never share a cookie or a scheme (D4).</summary>
public static class AuthSchemes
{
    public const string Staff = "menulab.staff";
    public const string Guest = "menulab.guest";

    /// <summary>Claim carrying the audience ("staff" or "guest") inside each principal.</summary>
    public const string AudienceClaim = "menulab:aud";
}

public static class AuthPolicies
{
    public const string Staff = "staff";
    public const string Guest = "guest";
}
