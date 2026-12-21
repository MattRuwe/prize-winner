using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using TemplateApp.Core.Data;
using TemplateApp.Core.Entities;
using TemplateApp.Core.Services;
using TemplateApp.Tests.Services;
using TemplateApp.Tests.TestHelpers;

namespace TemplateApp.Tests.Multitenancy;

/// <summary>CAP-03: one tenant never sees or changes another's data.</summary>
[TestClass]
public class TenantIsolationTests
{
    private const int TenantA = 1;
    private const int TenantB = 2;

    private static TenantTestDbContext Context(DbContextOptions<AppDbContext> options, int? tenantId) =>
        new(options) { CurrentTenantId = tenantId };

    private static async Task<DbContextOptions<AppDbContext>> SeedNotesAsync()
    {
        var options = TestDb.Options();
        await using var db = Context(options, null);
        db.Notes.AddRange(
            new TenantNote { TenantId = TenantA, Text = "A's note" },
            new TenantNote { TenantId = TenantB, Text = "B's note" });
        await db.SaveChangesAsync();
        return options;
    }

    [TestMethod]
    public async Task AC_03_03_ATenantSeesOnlyItsOwnRecords()
    {
        var options = await SeedNotesAsync();
        await using var db = Context(options, TenantA);

        var texts = await db.Notes.Select(n => n.Text).ToListAsync();

        CollectionAssert.AreEqual(new[] { "A's note" }, texts);
    }

    [TestMethod]
    public async Task AC_03_04_AContextActingForNoTenantSeesNothing()
    {
        var options = await SeedNotesAsync();
        await using var db = Context(options, null);

        Assert.AreEqual(0, await db.Notes.CountAsync());
        Assert.AreEqual(2, await db.Notes.IgnoreQueryFilters().CountAsync(), "The rows exist; the filter hides them.");
    }

    [TestMethod]
    public async Task AC_03_05_ANewRecordBelongsToTheTenantThatCreatedIt()
    {
        var options = TestDb.Options();
        await using (var db = Context(options, TenantB))
        {
            db.Notes.Add(new TenantNote { Text = "new" });
            await db.SaveChangesAsync();
        }

        await using var check = Context(options, null);
        Assert.AreEqual(TenantB, (await check.Notes.IgnoreQueryFilters().SingleAsync()).TenantId);
    }

    [TestMethod]
    public async Task AC_03_06_WritingIntoAnotherTenantIsRefused()
    {
        await using var db = Context(TestDb.Options(), TenantA);
        db.Notes.Add(new TenantNote { TenantId = TenantB, Text = "intrusion" });

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [TestMethod]
    public async Task AC_03_07_ANewRecordWithNoTenantAnywhereIsRefused()
    {
        await using var db = Context(TestDb.Options(), null);
        db.Notes.Add(new TenantNote { Text = "orphan" });

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [TestMethod]
    public async Task AC_03_08_TheUserDirectoryListsOnlyTheTenantsPeople()
    {
        var options = TestDb.Options();
        await using (var db = new AppDbContext(options))
        {
            db.Users.AddRange(
                new AppUser { Id = "a", UserName = "a@x.test", Email = "a@x.test", DisplayName = "In A", TenantId = TenantA },
                new AppUser { Id = "b", UserName = "b@x.test", Email = "b@x.test", DisplayName = "In B", TenantId = TenantB });
            await db.SaveChangesAsync();
        }

        var service = new UserDirectoryService(new TestDb.Factory(options), UserDirectoryServiceTests.TenantFor(TenantB), new FakeTimeProvider());
        var names = (await service.ListAsync()).Select(e => e.DisplayName).ToList();

        CollectionAssert.AreEqual(new[] { "In B" }, names);
    }

    [TestMethod]
    public async Task AC_03_09_TheDirectoryActingForNoTenantListsNobody()
    {
        var options = TestDb.Options();
        await using (var db = new AppDbContext(options))
        {
            db.Users.Add(new AppUser { Id = "a", UserName = "a@x.test", Email = "a@x.test", DisplayName = "In A", TenantId = TenantA });
            await db.SaveChangesAsync();
        }

        var service = new UserDirectoryService(new TestDb.Factory(options), new TenantContext(), new FakeTimeProvider());

        Assert.IsEmpty(await service.ListAsync());
    }
}
