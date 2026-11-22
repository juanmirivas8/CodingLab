using System.Security.Claims;
using System.Text.Encodings.Web;
using MenuLab.Identity.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MenuLab.IntegrationTests.Infrastructure;

/// <summary>
/// Test-only external provider. Its challenge immediately "returns from the provider": it signs the user described by the
/// query string (<c>fake_sub</c>, <c>fake_email</c>, <c>fake_verified</c>) into the external cookie and redirects to the
/// callback, just as Google or Microsoft would after a successful login.
/// </summary>
public sealed class FakeExternalHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string Name = "Fake";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(AuthenticateResult.NoResult());

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var query = Request.Query;
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, query["fake_sub"].ToString()),
            new(ClaimTypes.Email, query["fake_email"].ToString()),
            new(ClaimTypes.Name, "Fake User"),
        };
        if (query["fake_verified"] == "true")
            claims.Add(new Claim(ExternalClaims.EmailVerified, "true"));

        await Context.SignInAsync(IdentityConstants.ExternalScheme, new ClaimsPrincipal(new ClaimsIdentity(claims, Name)), properties);
        Response.Redirect(properties.RedirectUri!);
    }
}

public static class FakeExternalProviderExtensions
{
    /// <summary>Registers the fake provider for staff and guests, as if its credentials were configured.</summary>
    public static IServiceCollection AddFakeExternalProvider(this IServiceCollection services)
    {
        services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, FakeExternalHandler>(FakeExternalHandler.Name, _ => { });
        services.Configure<ExternalProviderOptions>(o => o.Providers.Add(new ExternalProvider(FakeExternalHandler.Name, ForStaff: true, ForGuests: true)));
        return services;
    }
}
