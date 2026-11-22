using System.Net;
using System.Net.Http.Json;
using MenuLab.IntegrationTests.Infrastructure;

namespace MenuLab.IntegrationTests.Identity;

public class AudienceSeparationTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Guest_cookie_gives_no_back_office_access_even_with_a_staff_email()
    {
        var org = await api.OrganizationAsync();
        var guest = api.CreateBrowser();

        // Same email as the Org Owner, registered on the guest side.
        var register = await guest.Http.PostAsJsonAsync("/api/auth/guest/register", new { email = org.OwnerEmail, password = Seed.Password }, Ct);
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        Assert.NotNull(guest.Cookie("menulab.guest"));
        Assert.Null(guest.Cookie("menulab.staff"));

        Assert.Equal(HttpStatusCode.OK, (await guest.Http.GetAsync("/api/auth/guest/me", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.Http.GetAsync($"/api/orgs/{org.OrganizationId}/brands", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.Http.GetAsync($"/api/orgs/{org.OrganizationId}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.Http.GetAsync("/api/auth/staff/me", Ct)).StatusCode);
    }

    [Fact]
    public async Task Guest_cookie_copied_into_the_staff_cookie_name_is_rejected()
    {
        var guest = api.CreateBrowser();
        await guest.Http.PostAsJsonAsync("/api/auth/guest/register", new { email = Seed.UniqueEmail("guest"), password = Seed.Password }, Ct);
        var guestCookie = guest.Cookie("menulab.guest")!;

        var forged = api.CreateBrowser();
        forged.Cookies.Add(new Uri("http://localhost"), new Cookie("menulab.staff", guestCookie));

        Assert.Equal(HttpStatusCode.Unauthorized, (await forged.Http.GetAsync("/api/auth/staff/me", Ct)).StatusCode);
    }

    [Fact]
    public async Task Staff_sign_in_with_the_guest_password_fails()
    {
        var email = Seed.UniqueEmail("guest");
        var guest = api.CreateBrowser();
        await guest.Http.PostAsJsonAsync("/api/auth/guest/register", new { email, password = Seed.Password }, Ct);

        var response = await api.CreateBrowser().SignInStaffAsync(email);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
