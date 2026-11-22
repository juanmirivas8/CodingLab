using MenuLab.SharedKernel.Results;
using MenuLab.Tenancy.Domain;
using MenuLab.Tenancy.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MenuLab.Tenancy.Services;

/// <summary>
/// Platform-level access to Organizations (D3): the only place that reads Organizations across tenants.
/// Used for the Platform Admin list and suspension, and for checking suspension/verification status by ID.
/// </summary>
public interface IPlatformOrganizations
{
    Task<IReadOnlyList<OrganizationDto>> ListAsync(CancellationToken ct = default);
    Task<IReadOnlyDictionary<Guid, OrganizationDto>> GetManyAsync(IEnumerable<Guid> organizationIds, CancellationToken ct = default);
    Task<Result> SuspendAsync(Guid organizationId, Guid platformAdminId, CancellationToken ct = default);
    Task<Result> ReinstateAsync(Guid organizationId, Guid platformAdminId, CancellationToken ct = default);
    Task MarkOwnerVerifiedAsync(Guid organizationId, CancellationToken ct = default);
}

internal sealed class PlatformOrganizations(TenancyDbContext db, TimeProvider clock) : IPlatformOrganizations
{
    public async Task<IReadOnlyList<OrganizationDto>> ListAsync(CancellationToken ct = default) =>
        (await db.Organizations.AsNoTracking().OrderBy(o => o.Name).ToListAsync(ct)).Select(ToDto).ToList();

    public async Task<IReadOnlyDictionary<Guid, OrganizationDto>> GetManyAsync(IEnumerable<Guid> organizationIds, CancellationToken ct = default)
    {
        var ids = organizationIds.Distinct().ToList();
        return (await db.Organizations.AsNoTracking().Where(o => ids.Contains(o.Id)).ToListAsync(ct)).ToDictionary(o => o.Id, ToDto);
    }

    public async Task<Result> SuspendAsync(Guid organizationId, Guid platformAdminId, CancellationToken ct = default)
    {
        var org = await db.Organizations.FirstOrDefaultAsync(o => o.Id == organizationId, ct);
        if (org is null)
            return Error.NotFound("organization");
        org.Suspend(platformAdminId, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> ReinstateAsync(Guid organizationId, Guid platformAdminId, CancellationToken ct = default)
    {
        var org = await db.Organizations.FirstOrDefaultAsync(o => o.Id == organizationId, ct);
        if (org is null)
            return Error.NotFound("organization");
        org.Reinstate(platformAdminId, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task MarkOwnerVerifiedAsync(Guid organizationId, CancellationToken ct = default)
    {
        var org = await db.Organizations.FirstOrDefaultAsync(o => o.Id == organizationId, ct);
        if (org is null || org.IsOwnerVerified)
            return;
        org.MarkOwnerVerified(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
    }

    private static OrganizationDto ToDto(Organization o) => new(o.Id, o.Name, o.IsSuspended, o.IsOwnerVerified, o.CreatedAt, o.SuspendedAt, o.SuspendedBy);
}
