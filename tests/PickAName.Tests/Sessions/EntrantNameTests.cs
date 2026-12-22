using PickAName.Core.Sessions;
using PickAName.Tests.TestHelpers;

namespace PickAName.Tests.Sessions;

/// <summary>CAP-04-CALC-01, BR-01, BR-02: preparing and comparing entrant names (plan A3), against the spec's examples.</summary>
[TestClass]
public class EntrantNameTests
{
    // AC-04-04, CAP-04-CALC-01 step 2 (the spec's worked example: 7 characters)
    [TestMethod]
    public void AC_04_04_SpacesAreTrimmedAndRunsCollapsed()
    {
        var prepared = EntrantName.Prepare("  Sam   Lee ");

        Assert.AreEqual("Sam Lee", prepared.Text);
        Assert.AreEqual(7, prepared.Length);
        Assert.IsFalse(prepared.IsEmpty);
    }

    // AC-04-05, CAP-04-CALC-01 step 3
    [TestMethod]
    [DataRow(null, DisplayName = "null")]
    [DataRow("", DisplayName = "empty")]
    [DataRow("   ", DisplayName = "spaces")]
    [DataRow("\t\r\n", DisplayName = "a tab and a line break")]
    [DataRow("\u200B", DisplayName = "zero-width space alone")]
    [DataRow("\u200B \u2060", DisplayName = "zero-width space, space, word joiner")]
    [DataRow("\u3164", DisplayName = "Hangul filler")]
    [DataRow("\u2800", DisplayName = "braille blank")]
    [DataRow("\u115F\u1160\uFFA0", DisplayName = "other blank fillers")]
    public void AC_04_05_EmptySpacesAndInvisibleNamesAreEmpty(string? raw)
    {
        var prepared = EntrantName.Prepare(raw);

        Assert.IsTrue(prepared.IsEmpty);
        Assert.AreEqual("", prepared.Text);
        Assert.AreEqual(0, prepared.Length);
    }

    // AC-04-06, CAP-04-CALC-01 step 4
    [TestMethod]
    public void AC_04_06_LengthIsCountedInUserPerceivedCharacters()
    {
        // 30 "é", each written as e + U+0301: 60 UTF-16 units, 30 characters.
        var thirtyAccented = string.Concat(Enumerable.Repeat("e\u0301", 30));
        Assert.AreEqual(60, thirtyAccented.Length, "fixture: two code units each");
        Assert.AreEqual(30, EntrantName.Prepare(thirtyAccented).Length);

        // The spec's worked example: a family emoji (woman ZWJ woman ZWJ girl), a space and "Mia" = 1 + 1 + 3.
        Assert.AreEqual(5, EntrantName.Prepare("\U0001F469\u200D\U0001F469\u200D\U0001F467 Mia").Length);

        // A thumbs-up with a skin tone: two code points, one character.
        Assert.AreEqual(1, EntrantName.Prepare("\U0001F44D\U0001F3FD").Length);
    }

    // CAP-04-CALC-01 step 1
    [TestMethod]
    [DataRow("Sam\tLee", "Sam Lee", DisplayName = "tab")]
    [DataRow("Sam\r\nLee", "Sam Lee", DisplayName = "CR LF")]
    [DataRow("Sa\u0007m", "Sam", DisplayName = "bell")]
    public void CALC_01_LineBreaksTabsAndControlsAreHandled(string raw, string expected)
    {
        Assert.AreEqual(expected, EntrantName.Prepare(raw).Text);
    }

    // CAP-04-CALC-01 step 5: letter case is kept as typed.
    [TestMethod]
    public void CALC_01_TheKeptNameKeepsItsCase()
    {
        Assert.AreEqual("sAm LEE", EntrantName.Prepare(" sAm  LEE").Text);
    }

    // AC-04-07, CAP-04-DEC-02, CAP-04-CALC-01 step 6 (full case folding)
    [TestMethod]
    [DataRow("Sam", "sam")]
    [DataRow("Sam", "SAM")]
    [DataRow("\u039F\u0394\u03A5\u03A3\u03A3\u0395\u03A5\u03A3", "\u03BF\u03B4\u03C5\u03C3\u03C3\u03B5\u03C5\u03C2", DisplayName = "Greek capitals, Greek small with final sigma")]
    [DataRow("STRASSE", "Stra\u00DFe", DisplayName = "STRASSE, Strasse with sharp s")]
    [DataRow("Stra\u00DFe", "STRA\u1E9EE", DisplayName = "sharp s, capital sharp s")]
    [DataRow("STRASSE", "STRA\u1E9EE", DisplayName = "STRASSE, capital sharp s")]
    [DataRow("\uFB01ona", "FIONA", DisplayName = "fi ligature, FIONA")]
    public void AC_04_07_CaseIsIgnored(string a, string b)
    {
        Assert.AreEqual(EntrantName.Key(EntrantName.Prepare(a).Text), EntrantName.Key(EntrantName.Prepare(b).Text));
    }

    // CAP-04-CALC-01 step 6: invisible formatting characters are ignored.
    [TestMethod]
    [DataRow("Sam", "Sa\u200Bm", DisplayName = "zero-width space inside")]
    [DataRow("Sam", "Sam\u2060", DisplayName = "word joiner at the end")]
    public void CALC_01_FormatCharactersAreIgnoredInTheKey(string a, string b)
    {
        Assert.AreEqual(EntrantName.Key(EntrantName.Prepare(a).Text), EntrantName.Key(EntrantName.Prepare(b).Text));
    }

    // AC-04-08, CAP-04-CALC-01 step 6
    [TestMethod]
    public void AC_04_08_AccentFormsMatch()
    {
        var composed = "Jos\u00E9";        // é as one character
        var decomposed = "JOSE\u0301";      // E + combining acute

        Assert.AreEqual(EntrantName.Key(composed), EntrantName.Key(decomposed));
    }

    // PR-TEST-04, CAP-04-CALC-01 step 6: accents still count, and spaces and digits are characters.
    [TestMethod]
    [DataRow("Jose", "Jos\u00E9")]
    [DataRow("Sam Lee", "SamLee")]
    [DataRow("Sam", "Sam1")]
    public void NearMissesDoNotMatch(string a, string b)
    {
        Assert.AreNotEqual(EntrantName.Key(EntrantName.Prepare(a).Text), EntrantName.Key(EntrantName.Prepare(b).Text));
    }

    // AC-04-11, CAP-04-DEC-03: no word list.
    [TestMethod]
    public void AC_04_11_NoWordListIsApplied()
    {
        var f = new SessionFixture();
        var s = f.Create();

        var result = f.TryEnter(s.SessionId, "Damn Sam");

        Assert.AreEqual(EntryOutcome.Entered, result.Outcome);
        CollectionAssert.AreEqual(new[] { "Damn Sam" }, f.Service.Find(s.SessionId)!.EntrantNames.ToArray());
    }

    // Plan A3: a browser can send a lone surrogate; it is dropped, never thrown on.
    [TestMethod]
    public void LoneSurrogatesAreDroppedNeverThrown()
    {
        Assert.AreEqual("Sam", EntrantName.Prepare("Sam\uD800").Text);
        Assert.AreEqual("Sam", EntrantName.Prepare("Sa\uD800m").Text);
        Assert.IsTrue(EntrantName.Prepare("\uDC00").IsEmpty);
        Assert.AreEqual(EntrantName.Key("Sam"), EntrantName.Key(EntrantName.Prepare("Sam\uD800").Text));
    }

    // Plan A3: folding is per rune, so letters outside the Basic Multilingual Plane fold too.
    [TestMethod]
    public void CaseIsFoldedPerRune()
    {
        // Deseret capital long I (U+10400) and small long I (U+10428).
        Assert.AreEqual(EntrantName.Key("\U00010400"), EntrantName.Key("\U00010428"));
    }
}
