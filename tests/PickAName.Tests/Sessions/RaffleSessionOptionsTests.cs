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

    // CAP-03-CFG-01 to CFG-03 defaults: 30 minutes, 500 entrants, 60 characters.
    [TestMethod]
    public void DefaultsAreTheSpecsValues()
    {
        using var provider = CoreServices.Build(new Dictionary<string, string?> { ["App:BaseUrl"] = "https://www.picka.name" });

        var options = provider.GetRequiredService<IOptions<RaffleSessionOptions>>().Value;

        Assert.AreEqual(30, options.HostAbsenceLimitMinutes);
        Assert.AreEqual(500, options.MaxEntrants);
        Assert.AreEqual(60, options.MaxNameLength);
    }
}
