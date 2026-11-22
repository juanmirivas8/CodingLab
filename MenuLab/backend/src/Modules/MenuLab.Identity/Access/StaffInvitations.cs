using System.Net;
using System.Security.Cryptography;
using System.Text;
using MenuLab.Identity.Auth;
using MenuLab.Identity.Domain;
using MenuLab.Identity.Persistence;
using MenuLab.SharedKernel.Email;
using MenuLab.SharedKernel.Persistence;
using MenuLab.SharedKernel.Results;
using MenuLab.SharedKernel.Tenancy;
using MenuLab.Tenancy.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MenuLab.Identity.Access;

public sealed record InvitationView(Guid Id, Guid OrganizationId, string OrganizationName, string Email, StaffRole Role, ScopeType ScopeType, Guid ScopeId,
    DateTimeOffset ExpiresAt, bool IsExpired, bool IsAccepted, bool AccountExists);

/// <summary>Staff invitations: one role at one scope, emailed as a link valid for 7 days and usable once.</summary>
public interface IStaffInvitations
{
    /// <summary>Creates and emails an invitation in the current tenant. The caller has already checked the actor may grant the role.</summary>
    Task<Result<InvitationView>> CreateAsync(string email, StaffRole role, Guid scopeId, Guid actorId, CancellationToken ct = default);
    Task<IReadOnlyList<InvitationView>> ListPendingAsync(CancellationToken ct = default);

    /// <summary>Looks an invitation up by its emailed token (before any tenant is known).</summary>
    Task<InvitationView?> FindAsync(string token, CancellationToken ct = default);

    /// <summary>
    /// Accepts the invitation. For a new account, creates it with the invited email (and <paramref name="password"/> when given;
    /// without one the caller registers a passkey or links an external login next). For an existing account,
    /// <paramref name="signedInStaffId"/> must be that account. Returns the staff user ID.
    /// </summary>
    Task<Result<Guid>> AcceptAsync(string token, string? password, Guid? signedInStaffId, UserLoginInfo? externalLogin = null, CancellationToken ct = default);
}

internal sealed class StaffInvitations(
    StaffIdentityDbContext db,
    UserManager<StaffUser> users,
    IStaffAccess access,
    IOrganizationStructure structure,
    IPlatformOrganizations organizations,
    ITenantContext tenant,
    MenuLabConnection connection,
    IEmailSender email,
    IOptions<AppOptions> app,
    TimeProvider clock) : IStaffInvitations
{
    public async Task<Result<InvitationView>> CreateAsync(string emailAddress, StaffRole role, Guid scopeId, Guid actorId, CancellationToken ct = default)
    {
        var orgId = tenant.OrganizationId!.Value;
        var scopeType = Enum.IsDefined(role) ? StaffRoles.LevelOf(role) : ScopeType.Platform;
        var v = new Validator().Required(emailAddress, "email", maxLength: 256);
        v.Check(emailAddress is null || emailAddress.Contains('@'), "email", "Enter a valid email address.");
        v.Check(role != StaffRole.PlatformAdmin && Enum.IsDefined(role), "role", "This role cannot be granted by invitation.");
        if (v.HasErrors)
            return v.ToError();

        var level = StaffAccess.ValidateLevel(role, scopeType, scopeId, orgId);
        if (!level.IsSuccess)
            return level.Error!;
        if (!await ScopeExistsAsync(scopeType, scopeId, orgId, ct))
            return Error.Validation("scopeId", "The scope does not exist in this organization.");

        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var invitation = StaffInvitation.Create(orgId, emailAddress!, role, scopeType, scopeId, Hash(token), actorId, clock.GetUtcNow());
        db.Invitations.Add(invitation);
        await db.SaveChangesAsync(ct);

        var orgName = (await structure.GetOrganizationAsync(ct))?.Name ?? "an organization";
        var link = $"{app.Value.PublicBaseUrl}/admin/invitations/accept?token={token}";
        await email.SendAsync(invitation.Email, $"You're invited to {orgName} on MenuLab",
            $"<p>You have been invited to join <strong>{WebUtility.HtmlEncode(orgName)}</strong> as {role}.</p><p><a href=\"{WebUtility.HtmlEncode(link)}\">Accept the invitation</a> (valid for 7 days, usable once).</p>", ct);

        return await ToViewAsync(invitation, orgName, ct);
    }

    public async Task<IReadOnlyList<InvitationView>> ListPendingAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var orgName = (await structure.GetOrganizationAsync(ct))?.Name ?? "";
        var pending = await db.Invitations.AsNoTracking().Where(i => i.AcceptedAt == null).OrderByDescending(i => i.CreatedAt).ToListAsync(ct);
        var views = new List<InvitationView>();
        foreach (var invitation in pending)
            views.Add(await ToViewAsync(invitation, orgName, ct));
        return views;
    }

    public async Task<InvitationView?> FindAsync(string token, CancellationToken ct = default)
    {
        var invitation = await FindEntityAsync(token, ct);
        if (invitation is null)
            return null;
        var orgs = await organizations.GetManyAsync([invitation.OrganizationId], ct);
        return await ToViewAsync(invitation, orgs.GetValueOrDefault(invitation.OrganizationId)?.Name ?? "", ct);
    }

    public async Task<Result<Guid>> AcceptAsync(string token, string? password, Guid? signedInStaffId, UserLoginInfo? externalLogin = null, CancellationToken ct = default)
    {
        var invitation = await FindEntityAsync(token, ct);
        if (invitation is null)
            return Error.NotFound("invitation");
        if (invitation.AcceptedAt is not null)
            return Error.Conflict("invitation_used", "This invitation has already been used.");
        if (!invitation.IsUsable(clock.GetUtcNow()))
            return Error.Conflict("invitation_expired", "This invitation has expired. Ask for a new one.");

        // From here on we act inside the invitation's Organization.
        tenant.SetTenant(invitation.OrganizationId);
        var existing = await users.FindByEmailAsync(invitation.Email);

        await using var transaction = await connection.BeginTransactionAsync(ct);
        StaffUser user;
        if (existing is not null)
        {
            if (signedInStaffId != existing.Id)
                return Error.Unauthorized("sign_in_required", "Sign in with the invited account to accept this invitation.");
            user = existing;
        }
        else
        {
            user = new StaffUser { UserName = invitation.Email, Email = invitation.Email, EmailConfirmed = true, CreatedAt = clock.GetUtcNow() };
            var created = string.IsNullOrEmpty(password) ? await users.CreateAsync(user) : await users.CreateAsync(user, password);
            if (!created.Succeeded)
                return IdentityErrors.ToError(created);
            if (externalLogin is not null)
            {
                var linked = await users.AddLoginAsync(user, externalLogin);
                if (!linked.Succeeded)
                    return IdentityErrors.ToError(linked);
            }
        }

        var assigned = await access.AssignAsync(user.Id, invitation.Role, invitation.ScopeType, invitation.ScopeId, invitation.OrganizationId, invitation.CreatedBy, ct);
        if (!assigned.IsSuccess)
            return assigned.Error!;

        db.Attach(invitation);
        invitation.Accept(user.Id, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return user.Id;
    }

    private Task<StaffInvitation?> FindEntityAsync(string token, CancellationToken ct)
    {
        var hash = Hash(token ?? "");
        return db.Invitations.IgnoreQueryFilters([TenantQueryFilters.FilterName]).AsNoTracking().FirstOrDefaultAsync(i => i.TokenHash == hash, ct);
    }

    private async Task<bool> ScopeExistsAsync(ScopeType scopeType, Guid scopeId, Guid orgId, CancellationToken ct) => scopeType switch
    {
        ScopeType.Organization => scopeId == orgId,
        ScopeType.Brand => (await structure.ResolveBrandAsync(scopeId, ct))?.OrganizationId == orgId,
        ScopeType.Location => (await structure.ResolveLocationAsync(scopeId, ct))?.OrganizationId == orgId,
        _ => false,
    };

    private async Task<InvitationView> ToViewAsync(StaffInvitation i, string orgName, CancellationToken ct) => new(
        i.Id, i.OrganizationId, orgName, i.Email, i.Role, i.ScopeType, i.ScopeId, i.ExpiresAt,
        IsExpired: clock.GetUtcNow() >= i.ExpiresAt, IsAccepted: i.AcceptedAt is not null,
        AccountExists: await users.FindByEmailAsync(i.Email) is not null);

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
