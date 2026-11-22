using MenuLab.Governance.Domain;
using static MenuLab.Governance.Domain.CapabilityValue;
using static MenuLab.Governance.Domain.SettingLevel;

namespace MenuLab.UnitTests.Governance;

public class CapabilityResolverTests
{
    private static readonly CapabilityDefinition DefaultOn = new("test-on", "On by default", On, CapabilityKind.Feature);
    private static readonly CapabilityDefinition DefaultOff = new("test-off", "Off by default", Off, CapabilityKind.Feature);

    private static LevelSetting S(CapabilityValue v) => new(v, false);
    private static LevelSetting L(CapabilityValue v) => new(v, true);

    // ---- Spec scenarios ----

    [Fact]
    public void Nearest_explicit_setting_wins()
    {
        // Organization sets "view menu" on, Brand sets it off, Location inherits, no locks.
        var result = CapabilityResolver.Resolve(DefaultOn, S(On), S(Off), null);
        Assert.Equal(new EffectiveValue(Off, Brand, null), result);
    }

    [Fact]
    public void Lock_beats_nearer_setting()
    {
        // Organization locks "Google sign-in" on and the Location had set it off.
        var result = CapabilityResolver.Resolve(DefaultOff, L(On), null, S(Off));
        Assert.Equal(new EffectiveValue(On, Organization, Organization), result);
    }

    [Fact]
    public void Nothing_set_gives_the_platform_default()
    {
        Assert.Equal(new EffectiveValue(On, Platform, null), CapabilityResolver.Resolve(DefaultOn, null, null, null));
        Assert.Equal(new EffectiveValue(Off, Platform, null), CapabilityResolver.Resolve(DefaultOff, null, null, null));
    }

    [Fact]
    public void Location_turns_a_capability_off()
    {
        Assert.Equal(new EffectiveValue(Off, Location, null), CapabilityResolver.Resolve(DefaultOn, null, null, S(Off)));
    }

    [Fact]
    public void Organization_lock_beats_brand_lock()
    {
        Assert.Equal(new EffectiveValue(Off, Organization, Organization), CapabilityResolver.Resolve(DefaultOn, L(Off), L(On), S(On)));
    }

    [Fact]
    public void Brand_lock_within_an_unlocked_organization()
    {
        Assert.Equal(new EffectiveValue(On, Brand, Brand), CapabilityResolver.Resolve(DefaultOff, S(Off), L(On), S(Off)));
    }

    [Fact]
    public void Lower_setting_becomes_effective_again_when_the_lock_is_removed()
    {
        Assert.Equal(Off, CapabilityResolver.Resolve(DefaultOn, L(Off), null, S(On)).Value);
        Assert.Equal(new EffectiveValue(On, Location, null), CapabilityResolver.Resolve(DefaultOn, S(Off), null, S(On)));
    }

    [Fact]
    public void A_lock_at_location_level_is_ignored()
    {
        Assert.Equal(new EffectiveValue(Off, Location, null), CapabilityResolver.Resolve(DefaultOn, null, null, L(Off)));
    }

    // ---- Exhaustive matrix: every combination of (none | on | off | locked on | locked off) at each level ----

    public static TheoryData<int, int, int, int> AllCombinations()
    {
        var data = new TheoryData<int, int, int, int>();
        for (var d = 0; d < 2; d++)
            for (var o = 0; o < 5; o++)
                for (var b = 0; b < 5; b++)
                    for (var l = 0; l < 3; l++) // a Location cannot lock
                        data.Add(d, o, b, l);
        return data;
    }

    private static LevelSetting? Decode(int code) => code switch
    {
        0 => null,
        1 => S(On),
        2 => S(Off),
        3 => L(On),
        _ => L(Off),
    };

    [Theory]
    [MemberData(nameof(AllCombinations))]
    public void Resolution_follows_lock_then_nearest_then_default(int defaultCode, int orgCode, int brandCode, int locationCode)
    {
        var capability = defaultCode == 0 ? DefaultOn : DefaultOff;
        LevelSetting? org = Decode(orgCode), brand = Decode(brandCode), location = Decode(locationCode);

        var result = CapabilityResolver.Resolve(capability, org, brand, location);

        // Independent statement of the rule from the spec.
        EffectiveValue expected =
            org is { IsLocked: true } ? new(org.Value.Value, Organization, Organization)
            : brand is { IsLocked: true } ? new(brand.Value.Value, Brand, Brand)
            : location is not null ? new(location.Value.Value, Location, null)
            : brand is not null ? new(brand.Value.Value, Brand, null)
            : org is not null ? new(org.Value.Value, Organization, null)
            : new(capability.PlatformDefault, Platform, null);
        Assert.Equal(expected, result);
    }

    // ---- Always a way in ----

    private static Dictionary<string, EffectiveValue> Effective(params (string Key, CapabilityValue Value)[] values) =>
        CapabilityCatalog.All.ToDictionary(c => c.Key, c => new EffectiveValue(
            values.Any(v => v.Key == c.Key) ? values.First(v => v.Key == c.Key).Value : Off, Platform, null));

    [Fact]
    public void Anonymous_access_alone_is_a_way_in()
    {
        Assert.True(CapabilityResolver.HasGuestEntry(Effective((CapabilityCatalog.AnonymousAccess, On)), _ => false));
    }

    [Fact]
    public void Email_and_password_is_always_configured()
    {
        Assert.True(CapabilityResolver.HasGuestEntry(Effective((CapabilityCatalog.EmailPasswordSignIn, On)), _ => false));
    }

    [Fact]
    public void Social_sign_in_counts_only_when_the_provider_is_configured()
    {
        var effective = Effective((CapabilityCatalog.GoogleSignIn, On));
        Assert.False(CapabilityResolver.HasGuestEntry(effective, _ => false));
        Assert.True(CapabilityResolver.HasGuestEntry(effective, p => p == "Google"));
    }

    [Fact]
    public void Features_are_not_a_way_in()
    {
        Assert.False(CapabilityResolver.HasGuestEntry(Effective((CapabilityCatalog.ViewMenu, On)), _ => true));
    }
}
