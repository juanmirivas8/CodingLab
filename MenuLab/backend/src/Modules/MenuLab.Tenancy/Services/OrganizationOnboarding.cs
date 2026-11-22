using MenuLab.SharedKernel.Persistence;
using MenuLab.SharedKernel.Results;
using MenuLab.SharedKernel.Tenancy;
using MenuLab.Tenancy.Domain;
using MenuLab.Tenancy.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MenuLab.Tenancy.Services;

public sealed record SignupInput(
    string? OrganizationName,
    bool SingleVenue,
    string? BrandName,
    string? LocationName,
    LocationType? LocationType,
    string? Slug,
    LocaleSettings? Locale,
    OwnerAccountInput? Owner);

/// <summary>The owner's staff account: an email and a password, or an external login (Google/Microsoft) already completed.</summary>
public sealed record OwnerAccountInput(string? Email, string? Password, ExternalOwnerLogin? ExternalLogin = null);

public sealed record ExternalOwnerLogin(string Provider, string ProviderKey, string? DisplayName, bool EmailVerifiedByProvider);

public sealed record SignupResult(Guid OrganizationId, Guid BrandId, Guid LocationId, string Slug, Guid OwnerId, bool OwnerEmailVerified);

public sealed record OwnerAccountResult(Guid StaffUserId, bool EmailVerified);

/// <summary>Creates the owner's staff account and Org Owner assignment. Implemented by the Identity module.</summary>
public interface IOwnerAccountProvisioner
{
    Task<Result<OwnerAccountResult>> CreateOwnerAsync(Guid organizationId, OwnerAccountInput owner, CancellationToken ct = default);
    Task SendVerificationEmailAsync(Guid staffUserId, CancellationToken ct = default);
}

/// <summary>Self-service sign-up: one Organization, Brand, Location, owner account and Org Owner role — all or nothing.</summary>
public interface IOrganizationOnboarding
{
    Task<Result<SignupResult>> SignUpAsync(SignupInput input, CancellationToken ct = default);
}

internal sealed class OrganizationOnboarding(
    TenancyDbContext db,
    MenuLabConnection connection,
    ITenantContext tenant,
    IOwnerAccountProvisioner owners,
    TimeProvider clock) : IOrganizationOnboarding
{
    public async Task<Result<SignupResult>> SignUpAsync(SignupInput input, CancellationToken ct = default)
    {
        // Single-venue shortcut: Brand = Organization name, Location = Brand name.
        var brandName = input.SingleVenue ? input.OrganizationName : input.BrandName;
        var locationName = input.SingleVenue ? brandName : input.LocationName;

        var v = new Validator().Required(input.OrganizationName, "organizationName");
        if (!input.SingleVenue)
        {
            v.Required(input.BrandName, "brandName");
            v.Required(input.LocationName, "locationName");
        }
        v.Check(input.LocationType is null || Enum.IsDefined(input.LocationType.Value), "locationType", "Unknown location type.");

        var locale = LocaleValidator.Validate(input.Locale);
        if (!locale.IsSuccess)
            v.Merge(locale.Error!.Fields!, "locale");

        var owner = input.Owner;
        if (owner?.ExternalLogin is null)
        {
            v.Required(owner?.Email, "owner.email", maxLength: 256);
            v.Check(owner?.Email is null || owner.Email.Contains('@'), "owner.email", "Enter a valid email address.");
            v.Check(!string.IsNullOrEmpty(owner?.Password), "owner.password", "Choose a password.");
        }

        string? slug = null;
        if (!string.IsNullOrWhiteSpace(input.Slug))
        {
            if (!Location.IsValidSlug(input.Slug))
                v.Add("slug", "Use 3–80 lowercase letters, digits and single hyphens.");
            else if (await SlugTakenAsync(Location.NormalizeSlug(input.Slug), ct))
                v.Add("slug", "This address is already taken.");
            else
                slug = input.Slug;
        }
        if (v.HasErrors)
            return v.ToError();

        slug ??= await FreeSlugAsync(Location.SlugFrom(locationName!), ct);
        var now = clock.GetUtcNow();

        await using var transaction = await connection.BeginTransactionAsync(ct);
        var organization = Organization.Create(input.OrganizationName!, now);
        tenant.SetTenant(organization.Id);
        var brand = Brand.Create(organization.Id, brandName!, locale.Value, now);
        var location = Location.Create(brand, locationName!, input.LocationType ?? LocationType.Restaurant, slug, now);
        db.AddRange(organization, brand, location);
        await db.SaveChangesAsync(ct);

        var created = await owners.CreateOwnerAsync(organization.Id, owner!, ct);
        if (!created.IsSuccess)
            return Prefix(created.Error!); // disposing the transaction rolls back the Organization, Brand and Location

        if (created.Value.EmailVerified)
        {
            organization.MarkOwnerVerified(now);
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);

        if (!created.Value.EmailVerified)
            await owners.SendVerificationEmailAsync(created.Value.StaffUserId, ct);

        return new SignupResult(organization.Id, brand.Id, location.Id, location.Slug, created.Value.StaffUserId, created.Value.EmailVerified);
    }

    private Task<bool> SlugTakenAsync(string slug, CancellationToken ct) =>
        db.Locations.IgnoreQueryFilters([TenantQueryFilters.FilterName]).AnyAsync(l => l.Slug == slug, ct);

    /// <summary>The suggested slug, or the first free "-2", "-3", … variant.</summary>
    private async Task<string> FreeSlugAsync(string suggested, CancellationToken ct)
    {
        var candidate = suggested;
        for (var i = 2; await SlugTakenAsync(candidate, ct); i++)
            candidate = $"{suggested}-{i}";
        return candidate;
    }

    /// <summary>Owner account errors are reported under <c>owner.*</c> fields.</summary>
    private static Error Prefix(Error error) =>
        error.Fields is null ? error : Error.Validation(error.Fields.ToDictionary(f => f.Key.StartsWith("owner.") ? f.Key : $"owner.{f.Key}", f => f.Value), error.Message);
}
