using Microsoft.EntityFrameworkCore;
using Violet.Domain.Users;
using Violet.Infrastructure.Persistence;

namespace Violet.Api.Auth;

internal static class DevelopmentAuthUserSeed
{
    /// <summary>
    /// Ensures the fixed dev user row exists when running with auth disabled.
    /// </summary>
    public static async Task EnsureUserAsync(VioletDbContext db, Guid userId, CancellationToken cancellationToken)
    {
        var exists = await db.Users
            .IgnoreQueryFilters()
            .AnyAsync(u => u.Id == userId, cancellationToken)
            .ConfigureAwait(false);
        if (exists)
        {
            return;
        }

        var user = User.CreateWithFixedId(
            userId,
            displayName: "Local Dev",
            email: "dev@localhost",
            ianaTimeZone: "UTC");
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
