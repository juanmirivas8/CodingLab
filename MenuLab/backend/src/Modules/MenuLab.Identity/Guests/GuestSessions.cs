using MenuLab.Identity.Domain;
using MenuLab.Identity.Persistence;
using MenuLab.SharedKernel.Observability;
using MenuLab.Tenancy.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace MenuLab.Identity.Guests;

public sealed record GuestSessionView(Guid Id, Guid LocationId, Guid? TableId, Guid? GuestUserId, DateTimeOffset CreatedAt, DateTimeOffset LastSeenAt, bool IsNew);

/// <summary>
/// Anonymous guest sessions (D5): one per Location, referenced from a signed HttpOnly cookie <c>menulab.gs.{locationId}</c>,
/// expiring after 4 hours without activity (checked on the server).
/// </summary>
public interface IGuestSessions
{
    /// <summary>Resumes this browser's session for the Location (moving it to <paramref name="entry"/>'s table, if any) or starts a new one.</summary>
    Task<GuestSessionView> StartOrResumeAsync(GuestEntry entry, CancellationToken ct = default);

    /// <summary>This browser's live session for the Location, without creating one.</summary>
    Task<GuestSessionView?> CurrentAsync(Guid locationId, CancellationToken ct = default);

    /// <summary>Upgrades the session to a guest account, keeping its Location and table.</summary>
    Task AttachGuestAsync(Guid sessionId, Guid guestUserId, CancellationToken ct = default);
}

internal sealed class GuestSessions(GuestIdentityDbContext db, IHttpContextAccessor http, IDataProtectionProvider protection, TimeProvider clock, MenuLabMetrics metrics) : IGuestSessions
{
    private readonly IDataProtector _protector = protection.CreateProtector("MenuLab.GuestSession.v1");

    public static string CookieName(Guid locationId) => $"menulab.gs.{locationId:N}";

    public async Task<GuestSessionView> StartOrResumeAsync(GuestEntry entry, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var session = await LoadLiveAsync(entry.LocationId, now, ct);
        var isNew = session is null;
        if (session is null)
        {
            session = GuestSession.Start(entry.OrganizationId, entry.LocationId, entry.TableId, now);
            db.GuestSessions.Add(session);
        }
        else
        {
            session.Touch(now);
            session.MoveToTable(entry.TableId);
        }
        await db.SaveChangesAsync(ct);

        WriteCookie(session);
        var view = ToView(session, isNew);
        if (isNew)
            metrics.GuestSessionCreated(entry.OrganizationId, entry.LocationId);
        return view;
    }

    public async Task<GuestSessionView?> CurrentAsync(Guid locationId, CancellationToken ct = default)
    {
        var session = await LoadLiveAsync(locationId, clock.GetUtcNow(), ct);
        return session is null ? null : ToView(session, isNew: false);
    }

    public async Task AttachGuestAsync(Guid sessionId, Guid guestUserId, CancellationToken ct = default)
    {
        var session = await db.GuestSessions.FirstOrDefaultAsync(s => s.Id == sessionId, ct);
        if (session is null)
            return;
        session.AttachGuest(guestUserId);
        session.Touch(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The session named by this browser's cookie, if it exists, belongs to the Location and has not been idle for over 4 hours.</summary>
    private async Task<GuestSession?> LoadLiveAsync(Guid locationId, DateTimeOffset now, CancellationToken ct)
    {
        var cookie = http.HttpContext?.Request.Cookies[CookieName(locationId)];
        if (string.IsNullOrEmpty(cookie))
            return null;

        Guid sessionId;
        try { sessionId = Guid.Parse(_protector.Unprotect(cookie)); }
        catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or FormatException) { return null; }

        var session = await db.GuestSessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.LocationId == locationId, ct);
        return session is null || session.IsExpired(now) ? null : session;
    }

    private void WriteCookie(GuestSession session)
    {
        var context = http.HttpContext;
        context?.Response.Cookies.Append(CookieName(session.LocationId), _protector.Protect(session.Id.ToString()), new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = context.Request.IsHttps,
            Path = "/",
            MaxAge = TimeSpan.FromDays(1), // the server enforces the 4-hour idle limit
        });
    }

    private static GuestSessionView ToView(GuestSession s, bool isNew) => new(s.Id, s.LocationId, s.TableId, s.GuestUserId, s.CreatedAt, s.LastSeenAt, isNew);
}
