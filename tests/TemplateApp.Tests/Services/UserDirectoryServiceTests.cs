using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Time.Testing;
using TemplateApp.Core.Data;
using TemplateApp.Core.Entities;
using TemplateApp.Core.Services;
using TemplateApp.Shared.Constants;
using TemplateApp.Tests.TestHelpers;

namespace TemplateApp.Tests.Services;

/// <summary>CAP-02-UC-02: the user directory.</summary>
[TestClass]
public class UserDirectoryServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 3, 8, 12, 0, 0, TimeSpan.Zero);

    // [opt:multitenancy]
    private const int TenantA = 1;
    // [/opt:multitenancy]

    private static async Task<TestDb.Factory> SeedAsync(params AppUser[] users)
    {
        var options = TestDb.Options();
        await using var db = new AppDbContext(options);
        var admin = new IdentityRole(Roles.Administrator) { Id = "role-admin" };
        var member = new IdentityRole(Roles.Member) { Id = "role-member" };
        db.Roles.AddRange(admin, member);
        db.Users.AddRange(users);
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = users[0].Id, RoleId = admin.Id });
        foreach (var user in users.Skip(1))
        {
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = member.Id });
        }
        await db.SaveChangesAsync();
        return new TestDb.Factory(options);
    }

    private static AppUser User(string id, string name, DateTimeOffset? lockoutEnd = null) => new()
    {
        Id = id,
        UserName = $"{id}@example.com",
        Email = $"{id}@example.com",
        DisplayName = name,
        LockoutEnd = lockoutEnd,
        // [opt:multitenancy]
        TenantId = TenantA,
        // [/opt:multitenancy]
    };

    private static UserDirectoryService Service(TestDb.Factory factory) => new(
        factory,
        // [opt:multitenancy]
        TenantFor(TenantA),
        // [/opt:multitenancy]
        new FakeTimeProvider(Now));

    // [opt:multitenancy]
    internal static TenantContext TenantFor(int tenantId)
    {
        var tenant = new TenantContext();
        tenant.Set(tenantId);
        return tenant;
    }
    // [/opt:multitenancy]

    [TestMethod]
    public async Task UC_02_02_ListsEveryoneByNameWithTheirRoles()
    {
        var factory = await SeedAsync(User("a", "Zoe Admin"), User("b", "Ada Member"));

        var entries = await Service(factory).ListAsync();

        Assert.HasCount(2, entries);
        Assert.AreEqual("Ada Member", entries[0].DisplayName);
        CollectionAssert.AreEqual(new[] { Roles.Member }, entries[0].Roles.ToList());
        Assert.AreEqual("Zoe Admin", entries[1].DisplayName);
        CollectionAssert.AreEqual(new[] { Roles.Administrator }, entries[1].Roles.ToList());
    }

    [TestMethod]
    public async Task AC_01_05_ALockedOutAccountShowsAsLockedUntilTheLockoutEnds()
    {
        var factory = await SeedAsync(
            User("a", "Admin"),
            User("b", "Locked", lockoutEnd: Now.AddMinutes(1)),
            User("c", "Expired", lockoutEnd: Now.AddMinutes(-1)));

        var entries = await Service(factory).ListAsync();

        Assert.IsTrue(entries.Single(e => e.DisplayName == "Locked").IsLockedOut);
        Assert.IsFalse(entries.Single(e => e.DisplayName == "Expired").IsLockedOut);
        Assert.IsFalse(entries.Single(e => e.DisplayName == "Admin").IsLockedOut);
    }
}
