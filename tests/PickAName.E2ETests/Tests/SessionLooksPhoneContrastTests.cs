using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using PickAName.E2ETests.Fixtures;
using PickAName.E2ETests.PageObjects;

namespace PickAName.E2ETests.Tests;

/// <summary>CAP-07-BR-10: contrast, keyboard and flashing on every page on a phone-sized screen. Apart from the other screen size, since shards split by test and keep its data rows together.</summary>
[TestClass]
public class SessionLooksPhoneContrastTests : SessionLooksTestBase
{
    [TestMethod]
    [DataRow(Looks.NameStickers)]
    [DataRow(Looks.GameShow)]
    [DataRow(Looks.PrizeBalls)]
    [DataRow(Looks.Classic)]
    public Task AC_07_18_ContrastKeyboardAndNoFastFlashing(string look) => CheckContrastKeyboardAndFlashingAsync(look, 375, 667);
}
