using MenuLab.Identity.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Security.Claims;

namespace MenuLab.Identity.Auth;

/// <summary>Signs staff into the <see cref="AuthSchemes.Staff"/> cookie instead of the default Identity cookie.</summary>
internal sealed class StaffSignInManager : SignInManager<StaffUser>
{
    public StaffSignInManager(UserManager<StaffUser> userManager, IHttpContextAccessor contextAccessor, IUserClaimsPrincipalFactory<StaffUser> claimsFactory,
        IOptions<IdentityOptions> optionsAccessor, ILogger<SignInManager<StaffUser>> logger, IAuthenticationSchemeProvider schemes, IUserConfirmation<StaffUser> confirmation)
        : base(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
    {
        AuthenticationScheme = AuthSchemes.Staff;
    }
}

/// <summary>Signs guests into the <see cref="AuthSchemes.Guest"/> cookie.</summary>
internal sealed class GuestSignInManager : SignInManager<GuestUser>
{
    public GuestSignInManager(UserManager<GuestUser> userManager, IHttpContextAccessor contextAccessor, IUserClaimsPrincipalFactory<GuestUser> claimsFactory,
        IOptions<IdentityOptions> optionsAccessor, ILogger<SignInManager<GuestUser>> logger, IAuthenticationSchemeProvider schemes, IUserConfirmation<GuestUser> confirmation)
        : base(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
    {
        AuthenticationScheme = AuthSchemes.Guest;
    }
}

/// <summary>Adds the audience claim so a principal always says which audience it belongs to.</summary>
internal sealed class AudienceClaimsFactory<TUser>(UserManager<TUser> userManager, IOptions<IdentityOptions> options, string audience)
    : UserClaimsPrincipalFactory<TUser>(userManager, options) where TUser : class
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(TUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(AuthSchemes.AudienceClaim, audience));
        return identity;
    }
}
