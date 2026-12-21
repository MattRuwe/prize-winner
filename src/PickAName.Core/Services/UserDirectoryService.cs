using Microsoft.EntityFrameworkCore;
using PickAName.Core.Data;

namespace PickAName.Core.Services;

/// <summary>One row in the user directory (CAP-02-UC-02).</summary>
public sealed record DirectoryEntry(string UserId, string DisplayName, string Email, IReadOnlyList<string> Roles, bool IsLockedOut);

/// <summary>
/// CAP-02-UC-02: who has an account, and which roles they hold.
///
/// <para>
/// The pattern every service follows: take the factory, open one context per public operation, and
/// dispose it before returning. See <see cref="AppDbContext"/> for why.
/// </para>
/// </summary>
public sealed class UserDirectoryService(
    IDbContextFactory<AppDbContext> contextFactory,
    TimeProvider clock)
{
    public async Task<IReadOnlyList<DirectoryEntry>> ListAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);

        var users = db.Users.AsNoTracking();

        var rows = await users
            .OrderBy(u => u.DisplayName)
            .Select(u => new
            {
                u.Id,
                u.DisplayName,
                u.Email,
                u.LockoutEnd,
                Roles = db.UserRoles
                    .Where(ur => ur.UserId == u.Id)
                    .Join(db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name!)
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        var now = clock.GetUtcNow();
        return rows
            .Select(r => new DirectoryEntry(
                r.Id,
                r.DisplayName,
                r.Email ?? string.Empty,
                r.Roles.Order(StringComparer.Ordinal).ToList(),
                r.LockoutEnd is { } end && end > now))
            .ToList();
    }
}
