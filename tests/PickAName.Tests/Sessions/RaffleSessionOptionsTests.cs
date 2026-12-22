using Microsoft.Extensions.Options;
using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>CAP-03-CFG-01 to CFG-03: a value outside its range stops startup (plan A15).</summary>
[TestClass]
public class RaffleSessionOptionsTests
{
    // CAP-03-CFG-01 [5, 720], CFG-02 [10, 2000], CFG-03 [20, 200]: one below, at, and one above each end.
    [TestMethod]
    [DataRow("HostAbsenceLimitMinutes", 4, false)]
    [DataRow("HostAbsenceLimitMinutes", 5, true)]
    [DataRow("HostAbsenceLimitMinutes", 720, true)]
    [DataRow("HostAbsenceLimitMinutes", 721, false)]
    [DataRow("MaxEntrants", 9, false)]
    [DataRow("MaxEntrants", 10, true)]
    [DataRow("MaxEntrants", 2000, true)]
    [DataRow("MaxEntrants", 2001, false)]
    [DataRow("MaxNameLength", 19, false)]
    [DataRow("MaxNameLength", 20, true)]
    [DataRow("MaxNameLength", 200, true)]
    [DataRow("MaxNameLength", 201, false)]
    // CAP-04-CFG-01 [30, 1800] seconds, CFG-02 [10, 60] characters.
    [DataRow("EntrantRemovalDelaySeconds", 29, false)]
    [DataRow("EntrantRemovalDelaySeconds", 30, true)]
    [DataRow("EntrantRemovalDelaySeconds", 1800, true)]
    [DataRow("EntrantRemovalDelaySeconds", 1801, false)]
    [DataRow("MaxEntrantNameLength", 9, false)]
    [DataRow("MaxEntrantNameLength", 10, true)]
    [DataRow("MaxEntrantNameLength", 60, true)]
    [DataRow("MaxEntrantNameLength", 61, false)]
    // CAP-05-CFG-01 [1, 10] seconds, CFG-02 [0, 10] seconds.
    [DataRow("RevealDurationSeconds", 0, false)]
    [DataRow("RevealDurationSeconds", 1, true)]
    [DataRow("RevealDurationSeconds", 10, true)]
    [DataRow("RevealDurationSeconds", 11, false)]
    [DataRow("PostLandingLockoutSeconds", -1, false)]
    [DataRow("PostLandingLockoutSeconds", 0, true)]
    [DataRow("PostLandingLockoutSeconds", 10, true)]
    [DataRow("PostLandingLockoutSeconds", 11, false)]
    public void RangesAreEnforcedAtStartup(string key, int value, bool valid)
    {
        using var provider = CoreServices.Build(new Dictionary<string, string?>
        {
            ["App:BaseUrl"] = "https://www.picka.name",
            ["RaffleSessions:" + key] = value.ToString(),
        });
        var startup = provider.GetRequiredService<IStartupValidator>();

        if (valid)
        {
            startup.Validate();
            var options = provider.GetRequiredService<IOptions<RaffleSessionOptions>>().Value;
            Assert.AreEqual(value, (int)typeof(RaffleSessionOptions).GetProperty(key)!.GetValue(options)!);
        }
        else
        {
            var error = Assert.ThrowsExactly<OptionsValidationException>(() => startup.Validate());
            StringAssert.Contains(error.Message, key);
        }
    }

    // CAP-03-CFG-01 to CFG-03 defaults: 30 minutes, 500 entrants, 60 characters; CAP-04-CFG-01 and
    // CFG-02: 2 minutes, 30 characters; CAP-05-CFG-01 and CFG-02: 3 seconds, 2 seconds.
    [TestMethod]
    public void DefaultsAreTheSpecsValues()
    {
        using var provider = CoreServices.Build(new Dictionary<string, string?> { ["App:BaseUrl"] = "https://www.picka.name" });

        var options = provider.GetRequiredService<IOptions<RaffleSessionOptions>>().Value;

        Assert.AreEqual(30, options.HostAbsenceLimitMinutes);
        Assert.AreEqual(500, options.MaxEntrants);
        Assert.AreEqual(60, options.MaxNameLength);
        Assert.AreEqual(120, options.EntrantRemovalDelaySeconds);
        Assert.AreEqual(30, options.MaxEntrantNameLength);
        Assert.AreEqual(3, options.RevealDurationSeconds);
        Assert.AreEqual(2, options.PostLandingLockoutSeconds);
    }

    // CAP-04-CFG-01 and CFG-02, CAP-05-CFG-01 and CFG-02: the deployed defaults in appsettings.json are the spec's.
    [TestMethod]
    public void TheAppSettingsCarryTheSpecsEntryDefaults()
    {
        var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot.Path, "src/PickAName.UI/appsettings.json")));
        var section = json.RootElement.GetProperty("RaffleSessions");

        Assert.AreEqual(120, section.GetProperty("EntrantRemovalDelaySeconds").GetInt32());
        Assert.AreEqual(30, section.GetProperty("MaxEntrantNameLength").GetInt32());
        Assert.AreEqual(3, section.GetProperty("RevealDurationSeconds").GetInt32());
        Assert.AreEqual(2, section.GetProperty("PostLandingLockoutSeconds").GetInt32());
    }
}
