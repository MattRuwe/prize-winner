using TemplateApp.ServiceDefaults;

namespace TemplateApp.Tests.Security;

/// <summary>
/// /health/version is what the deploy gate trusts to say which build is serving. Anything it
/// wrongly accepts fails every deploy; anything it wrongly reports hides a stale revision.
/// </summary>
[TestClass]
public class BuildIdentityTests
{
    [TestMethod]
    [DataRow("0123abc", true)]
    [DataRow("0123456789abcdef0123456789abcdef01234567", true)]
    [DataRow("unknown", false)]
    [DataRow("", false)]
    [DataRow("012345", false)]
    [DataRow("0123abg", false)]
    public void ShaValidation(string value, bool expected)
    {
        Assert.AreEqual(expected, BuildIdentity.IsPlausibleSha(value));
    }

    [TestMethod]
    public void TheFileWinsWhenItHoldsASha()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "abcdef1234567\n");
            Assert.AreEqual("abcdef1234567", BuildIdentity.ResolveFrom(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void AFileThatIsNotAShaIsNeverReported()
    {
        var path = Path.GetTempFileName();
        try
        {
            // An image built without the build argument writes the literal "unknown"; a truncated
            // write leaves garbage. Neither may be reported as if it were a commit.
            File.WriteAllText(path, "not-a-commit");
            var resolved = BuildIdentity.ResolveFrom(path);
            Assert.AreNotEqual("not-a-commit", resolved);
            Assert.IsTrue(resolved == BuildIdentity.Unknown || BuildIdentity.IsPlausibleSha(resolved), resolved);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
