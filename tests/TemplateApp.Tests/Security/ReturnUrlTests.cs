using TemplateApp.UI.Endpoints;

namespace TemplateApp.Tests.Security;

/// <summary>CAP-01-BR-06: after sign-in the person goes back where they were, and only somewhere on this site.</summary>
[TestClass]
public class ReturnUrlTests
{
    [TestMethod]
    [DataRow("/admin/users", "/admin/users")]
    [DataRow("/admin/users?page=2", "/admin/users?page=2")]
    [DataRow(null, "/")]
    [DataRow("", "/")]
    [DataRow("https://evil.example.com/", "/")]
    [DataRow("//evil.example.com/", "/")]
    [DataRow("/\\evil.example.com/", "/")]
    [DataRow("admin/users", "/")]
    public void AC_01_07_OnlyLocalPathsAreFollowed(string? returnUrl, string expected)
    {
        Assert.AreEqual(expected, AccountEndpoints.SafeReturnUrl(returnUrl));
    }
}
