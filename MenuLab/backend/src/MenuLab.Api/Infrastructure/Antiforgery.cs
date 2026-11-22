using Microsoft.AspNetCore.Antiforgery;

namespace MenuLab.Api.Infrastructure;

/// <summary>
/// CSRF protection with Angular's convention (D4): the API issues a readable <c>XSRF-TOKEN</c> cookie and every unsafe
/// <c>/api</c> request must echo it in the <c>X-XSRF-TOKEN</c> header. Validation runs before authorization sets the user,
/// so tokens are not tied to who is signed in and stay valid across sign-in/sign-out.
/// </summary>
internal static class AntiforgeryExtensions
{
    public const string CookieName = "XSRF-TOKEN";
    public const string HeaderName = "X-XSRF-TOKEN";

    public static IServiceCollection AddMenuLabAntiforgery(this IServiceCollection services) =>
        services.AddAntiforgery(o =>
        {
            o.HeaderName = HeaderName;
            o.Cookie.Name = "menulab.af";
            o.Cookie.SameSite = SameSiteMode.Lax;
            o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        });

    public static IApplicationBuilder UseApiAntiforgery(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        var method = context.Request.Method;
        if (context.Request.Path.StartsWithSegments("/api")
            && !(HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method)))
        {
            var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();
            if (!await antiforgery.IsRequestValidAsync(context))
            {
                await Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Missing or invalid antiforgery token.",
                    extensions: new Dictionary<string, object?> { ["code"] = "antiforgery" }).ExecuteAsync(context);
                return;
            }
        }
        await next();
    });

    /// <summary><c>GET /api/antiforgery</c>: (re)issues the XSRF-TOKEN cookie. The web app calls it on start-up.</summary>
    public static IEndpointRouteBuilder MapAntiforgeryToken(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/antiforgery", (HttpContext context, IAntiforgery antiforgery) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(context);
            context.Response.Cookies.Append(CookieName, tokens.RequestToken!, new CookieOptions
            {
                HttpOnly = false, // Angular reads it and sends it back as the X-XSRF-TOKEN header
                SameSite = SameSiteMode.Lax,
                Secure = context.Request.IsHttps,
                Path = "/",
            });
            return Results.NoContent();
        }).AllowAnonymous();
        return endpoints;
    }
}
