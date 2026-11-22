using MenuLab.SharedKernel;
using Microsoft.AspNetCore.Identity;

namespace MenuLab.Identity.Domain;

/// <summary>A back-office account (restaurant staff or Platform Admin). Stored apart from guests (D4).</summary>
public sealed class StaffUser : IdentityUser<Guid>
{
    public StaffUser()
    {
        Id = Ids.New();
        SecurityStamp = Guid.NewGuid().ToString("N");
    }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>A platform-wide guest account, usable at any Location that allows account sign-in.</summary>
public sealed class GuestUser : IdentityUser<Guid>
{
    public GuestUser()
    {
        Id = Ids.New();
        SecurityStamp = Guid.NewGuid().ToString("N");
    }

    public DateTimeOffset CreatedAt { get; set; }
}
