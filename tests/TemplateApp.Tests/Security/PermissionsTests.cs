using System.Security.Claims;
using TemplateApp.Shared.Constants;
using TemplateApp.UI.Security;

namespace TemplateApp.Tests.Security;

/// <summary>CAP-02: permissions, roles and the authorization handler.</summary>
[TestClass]
public class PermissionsTests
{
    private static ClaimsPrincipal SignedIn(params string[] roles) =>
        new(new ClaimsIdentity(roles.Select(r => new Claim(ClaimTypes.Role, r)), authenticationType: "Test"));

    [TestMethod]
    public void AC_02_01_AdministratorHoldsEveryPermission()
    {
        CollectionAssert.AreEquivalent(Permissions.All.ToList(), Permissions.GrantedBy([Roles.Administrator]).ToList());
    }

    [TestMethod]
    public void AC_02_02_MemberHoldsOnlyTheDashboard()
    {
        CollectionAssert.AreEquivalent(new[] { Permissions.Dashboard }, Permissions.GrantedBy([Roles.Member]).ToList());
    }

    [TestMethod]
    public void AC_02_03_PermissionsAreTheUnionOfRoles()
    {
        var granted = Permissions.GrantedBy([Roles.Member, Roles.Administrator]);
        Assert.HasCount(Permissions.All.Count, granted);
    }

    [TestMethod]
    public void AC_02_04_AnUnknownRoleGrantsNothing()
    {
        Assert.IsEmpty(Permissions.GrantedBy(["NotARole"]));
    }

    [TestMethod]
    public void AC_02_05_ASignedOutPersonHasNoPermission()
    {
        var anonymous = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, Roles.Administrator) }));
        Assert.IsFalse(PermissionAuthorizationHandler.HasPermission(anonymous, Permissions.Dashboard),
            "An unauthenticated identity must not be authorized, whatever claims it carries.");
    }

    [TestMethod]
    public void AC_02_06_MemberIsRefusedTheUserDirectory()
    {
        Assert.IsFalse(PermissionAuthorizationHandler.HasPermission(SignedIn(Roles.Member), Permissions.UsersView));
        Assert.IsTrue(PermissionAuthorizationHandler.HasPermission(SignedIn(Roles.Administrator), Permissions.UsersView));
    }

    [TestMethod]
    public void EveryBuiltInRoleIsInTheRoleList()
    {
        CollectionAssert.AreEquivalent(Roles.All.ToList(), Permissions.BuiltInRoles.Keys.ToList());
    }

    [TestMethod]
    public void PermissionKeysAreLowercaseAndDotted()
    {
        // CAP-02-BR-05: keys are permanent identifiers; one shape keeps them greppable.
        foreach (var permission in Permissions.All)
        {
            Assert.MatchesRegex(@"^[a-z]+(\.[a-z-]+)*$", permission);
        }
    }
}
