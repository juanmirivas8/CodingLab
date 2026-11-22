using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MenuLab.Identity.Persistence;

/// <summary>Renames the default AspNet* Identity tables to <c>identity.{prefix}Users</c>, <c>{prefix}UserClaims</c>, …</summary>
internal static class IdentityTables
{
    public static void Map<TUser>(ModelBuilder builder, string prefix) where TUser : IdentityUser<Guid>
    {
        builder.Entity<TUser>(b =>
        {
            b.ToTable($"{prefix}Users");
            b.Property(u => u.Id).ValueGeneratedNever();
        });
        builder.Entity<IdentityUserClaim<Guid>>().ToTable($"{prefix}UserClaims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable($"{prefix}UserLogins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable($"{prefix}UserTokens");
        builder.Entity<IdentityUserPasskey<Guid>>().ToTable($"{prefix}UserPasskeys");
    }
}
