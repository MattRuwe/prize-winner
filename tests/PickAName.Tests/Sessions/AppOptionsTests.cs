using Microsoft.Extensions.Options;
using PickAName.Core;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>CAP-03 plan A6: App:BaseUrl is validated at startup; a trailing slash is trimmed (m7).</summary>
[TestClass]
public class AppOptionsTests
{
    [TestMethod]
    [DataRow("https://www.picka.name", "Production", "https://www.picka.name")]
    [DataRow("https://www.picka.name/", "Production", "https://www.picka.name")]
    [DataRow("  https://pickaname.example.io//  ", "Staging", "https://pickaname.example.io")]
    [DataRow("http://localhost:5100/", "Development", "http://localhost:5100")]
    public void BaseUrlIsValidated_AcceptedAndTrimmed(string configured, string environment, string expected)
    {
        using var provider = CoreServices.Build(new Dictionary<string, string?> { ["App:BaseUrl"] = configured }, environment);

        provider.GetRequiredService<IStartupValidator>().Validate();

        Assert.AreEqual(expected, provider.GetRequiredService<IOptions<AppOptions>>().Value.BaseUrl);
    }

    [TestMethod]
    [DataRow("/join", "Development", "App:BaseUrl must be an absolute http or https URL; got '/join'.")]
    [DataRow("ftp://www.picka.name", "Development", "App:BaseUrl must be an absolute http or https URL; got 'ftp://www.picka.name'.")]
    [DataRow("http://www.picka.name", "Production", "App:BaseUrl must use https outside Development; got 'http://www.picka.name'.")]
    [DataRow("", "Production", "App:BaseUrl is required (App__BaseUrl): the address join links are built from.")]
    [DataRow(null, "Development", "App:BaseUrl is required (App__BaseUrl): the address join links are built from.")]
    public void BaseUrlIsValidated_Refused(string? configured, string environment, string message)
    {
        using var provider = CoreServices.Build(new Dictionary<string, string?> { ["App:BaseUrl"] = configured }, environment);

        var error = Assert.ThrowsExactly<OptionsValidationException>(
            () => provider.GetRequiredService<IStartupValidator>().Validate());

        CollectionAssert.AreEqual(new[] { message }, error.Failures.ToArray());
    }

    // CAP-03-BR-16: the address people type is the site's own, without "https://" or "www.".
    [TestMethod]
    [DataRow("https://www.picka.name", "picka.name")]
    [DataRow("https://picka.name", "picka.name")]
    [DataRow("http://localhost:5100", "localhost:5100")]
    [DataRow("https://www.picka.name:8443", "picka.name:8443")]
    [DataRow("https://my.www.picka.name", "my.www.picka.name")]
    [DataRow("https://wwwpicka.name", "wwwpicka.name")]
    public void CAP_03_BR_16_TheAddressToType(string baseUrl, string expected) =>
        Assert.AreEqual(expected, new AppOptions { BaseUrl = baseUrl }.AddressToType);
}
