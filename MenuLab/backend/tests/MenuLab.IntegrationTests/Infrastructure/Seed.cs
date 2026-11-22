using System.Net.Http.Json;
using MenuLab.Identity.Access;
using MenuLab.Identity.Domain;
using MenuLab.SharedKernel.Tenancy;
using MenuLab.Tenancy.Domain;
using MenuLab.Tenancy.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace MenuLab.IntegrationTests.Infrastructure;

public sealed record SeededOrg(Guid OrganizationId, Guid BrandId, Guid LocationId, string LocationSlug, Guid OwnerId, string OwnerEmail);

/// <summary>Creates test data directly through module services, bypassing HTTP. Every call uses fresh IDs and emails.</summary>
public static class Seed
{
    public const string Password = "correct horse battery staple";

    public static string UniqueEmail(string prefix = "user") => $"{prefix}-{Guid.NewGuid():N}@example.test";

    public static LocaleSettings SpanishLocale => new("es", ["es", "en"], "EUR", "Europe/Madrid", TaxDisplayMode.TaxInclusive);

    /// <summary>An Organization with one Brand and one Location, owned by a new staff account (email verified unless told otherwise).</summary>
    public static async Task<SeededOrg> OrganizationAsync(this MenuLabApiFactory factory, string? ownerEmail = null, bool ownerVerified = true)
    {
        using var scope = factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<TenancyDbContext>();
        var now = DateTimeOffset.UtcNow;

        var org = Organization.Create($"Org {Guid.NewGuid():N}"[..20], now);
        if (ownerVerified) org.MarkOwnerVerified(now);
        sp.GetRequiredService<ITenantContext>().SetTenant(org.Id);
        var brand = Brand.Create(org.Id, "Pizza Roma", SpanishLocale, now);
        var location = Location.Create(brand, "Centro", LocationType.Restaurant, $"loc-{Guid.NewGuid():N}"[..20], now);
        db.AddRange(org, brand, location);
        await db.SaveChangesAsync();

        var email = ownerEmail ?? UniqueEmail("owner");
        var owner = await factory.StaffUserAsync(email, emailConfirmed: ownerVerified);
        await factory.AssignAsync(owner, StaffRole.OrgOwner, ScopeType.Organization, org.Id, org.Id);
        return new(org.Id, brand.Id, location.Id, location.Slug, owner, email);
    }

    public static async Task<Guid> StaffUserAsync(this MenuLabApiFactory factory, string email, bool emailConfirmed = true, string password = Password)
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<StaffUser>>();
        var user = new StaffUser { UserName = email, Email = email, EmailConfirmed = emailConfirmed, CreatedAt = DateTimeOffset.UtcNow };
        var result = await users.CreateAsync(user, password);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(e => e.Description)));
        return user.Id;
    }

    public static async Task<Guid> AssignAsync(this MenuLabApiFactory factory, Guid staffUserId, StaffRole role, ScopeType scopeType, Guid? scopeId, Guid? organizationId)
    {
        using var scope = factory.Services.CreateScope();
        if (organizationId is { } org)
            scope.ServiceProvider.GetRequiredService<ITenantContext>().SetTenant(org);
        var result = await scope.ServiceProvider.GetRequiredService<IStaffAccess>().AssignAsync(staffUserId, role, scopeType, scopeId, organizationId, null);
        Assert.True(result.IsSuccess, result.Error?.Message);
        return result.Value.Id;
    }

    public static async Task<HttpResponseMessage> SignInStaffAsync(this TestClient client, string email, string password = Password)
    {
        var response = await client.Http.PostAsJsonAsync("/api/auth/staff/signin", new { email, password });
        return response;
    }

    public static async Task<TestClient> StaffBrowserAsync(this MenuLabApiFactory factory, string email)
    {
        var client = factory.CreateBrowser();
        var response = await client.SignInStaffAsync(email);
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        return client;
    }
}

public static class SeedPlatform
{
    public static async Task<(Guid Id, string Email)> PlatformAdminAsync(this MenuLabApiFactory factory)
    {
        var email = Seed.UniqueEmail("platform");
        var id = await factory.StaffUserAsync(email);
        await factory.AssignAsync(id, MenuLab.Identity.Domain.StaffRole.PlatformAdmin, MenuLab.Identity.Domain.ScopeType.Platform, null, null);
        return (id, email);
    }
}
