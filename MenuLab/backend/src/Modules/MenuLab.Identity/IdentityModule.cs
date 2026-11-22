using MenuLab.Identity.Access;
using MenuLab.Identity.Auth;
using MenuLab.Identity.Domain;
using MenuLab.Identity.Email;
using MenuLab.Identity.Persistence;
using MenuLab.SharedKernel.Email;
using MenuLab.SharedKernel.Persistence;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MenuLab.Identity;

public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<StaffIdentityDbContext>();
        services.AddModuleDbContext<GuestIdentityDbContext>();
        services.AddHttpContextAccessor();

        services.Configure<EmailOptions>(configuration.GetSection("Email"));
        services.Configure<AppOptions>(configuration.GetSection("App"));
        services.AddSingleton<IEmailSender, SmtpEmailSender>();

        // Shared Identity options for both audiences (D4): 12+ character passwords, lockout after 5 failures for 15 minutes.
        services.Configure<IdentityOptions>(o =>
        {
            o.Password.RequiredLength = 12;
            o.Password.RequireNonAlphanumeric = false;
            o.Password.RequireUppercase = false;
            o.Password.RequireLowercase = false;
            o.Password.RequireDigit = false;
            o.Lockout.MaxFailedAccessAttempts = 5;
            o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            o.Lockout.AllowedForNewUsers = true;
            o.User.RequireUniqueEmail = true;
            o.SignIn.RequireConfirmedEmail = false;
            o.Stores.SchemaVersion = IdentitySchemaVersions.Version3; // passkeys
        });
        services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(2));

        // Passkeys: the relying party is the public web origin (the browser talks to the web app, which proxies /api),
        // not the API's own host.
        services.AddOptions<IdentityPasskeyOptions>().Configure<IOptions<AppOptions>>((o, app) =>
        {
            var origin = new Uri(app.Value.PublicBaseUrl);
            o.ServerDomain = origin.Host;
            var expected = origin.GetLeftPart(UriPartial.Authority);
            o.ValidateOrigin = ctx => ValueTask.FromResult(!ctx.CrossOrigin && string.Equals(ctx.Origin, expected, StringComparison.OrdinalIgnoreCase));
        });

        services.AddIdentityCore<StaffUser>()
            .AddEntityFrameworkStores<StaffIdentityDbContext>()
            .AddSignInManager<StaffSignInManager>()
            .AddDefaultTokenProviders();
        services.AddScoped<IUserClaimsPrincipalFactory<StaffUser>>(sp => new AudienceClaimsFactory<StaffUser>(
            sp.GetRequiredService<UserManager<StaffUser>>(), sp.GetRequiredService<IOptions<IdentityOptions>>(), "staff"));

        services.AddIdentityCore<GuestUser>()
            .AddEntityFrameworkStores<GuestIdentityDbContext>()
            .AddSignInManager<GuestSignInManager>()
            .AddDefaultTokenProviders();
        services.AddScoped<IUserClaimsPrincipalFactory<GuestUser>>(sp => new AudienceClaimsFactory<GuestUser>(
            sp.GetRequiredService<UserManager<GuestUser>>(), sp.GetRequiredService<IOptions<IdentityOptions>>(), "guest"));

        services.AddAuthentication()
            .AddCookie(AuthSchemes.Staff, o => ConfigureCookie(o, "menulab.staff", TimeSpan.FromHours(12)))
            .AddCookie(AuthSchemes.Guest, o => ConfigureCookie(o, "menulab.guest", TimeSpan.FromDays(30)))
            .AddCookie(IdentityConstants.ExternalScheme, o => ConfigureCookie(o, "menulab.external", TimeSpan.FromMinutes(10)))
            .AddCookie(IdentityConstants.TwoFactorUserIdScheme, o => ConfigureCookie(o, "menulab.2fa", TimeSpan.FromMinutes(10)))
            .AddCookie(IdentityConstants.TwoFactorRememberMeScheme, o => ConfigureCookie(o, "menulab.2fa.remember", TimeSpan.FromDays(14)))
            .AddConfiguredExternalProviders(services, configuration);

        services.AddAuthorizationBuilder()
            .AddPolicy(AuthPolicies.Staff, p => p.AddAuthenticationSchemes(AuthSchemes.Staff).RequireAuthenticatedUser().RequireClaim(AuthSchemes.AudienceClaim, "staff"))
            .AddPolicy(AuthPolicies.Guest, p => p.AddAuthenticationSchemes(AuthSchemes.Guest).RequireAuthenticatedUser().RequireClaim(AuthSchemes.AudienceClaim, "guest"));

        services.AddScoped<IStaffAccess, StaffAccess>();
        services.AddScoped<IStaffAuthentication, StaffAuthentication>();
        services.AddScoped<IGuestAuthentication, GuestAuthentication>();
        services.AddScoped<IStaffExternalLogin, StaffExternalLogin>();
        services.AddScoped<IStaffInvitations, StaffInvitations>();
        services.AddScoped<Guests.IGuestSessions, Guests.GuestSessions>();
        services.AddScoped<IGuestExternalLogin, GuestExternalLogin>();
        services.AddSingleton<MenuLab.Governance.Services.IGuestProviderAvailability, GuestProviderAvailability>();
        services.AddScoped<MenuLab.Tenancy.Services.IOwnerAccountProvisioner, OwnerAccountProvisioner>();
        services.AddScoped<IAuthorizationHandler, ScopePermissionHandler>();

        return services;
    }

    /// <summary>HttpOnly, SameSite=Lax, Secure when served over HTTPS; API-style 401/403 instead of redirects.</summary>
    private static void ConfigureCookie(CookieAuthenticationOptions o, string name, TimeSpan lifetime)
    {
        o.Cookie.Name = name;
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.ExpireTimeSpan = lifetime;
        o.SlidingExpiration = true;
        o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
        o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
    }
}
