using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using PickAName.E2ETests.Fixtures;
using PickAName.E2ETests.PageObjects;

namespace PickAName.E2ETests.Tests;

/// <summary>CAP-07: picking a look, every page following it, and what it leaves alone (BR-01 to BR-05, BR-13).</summary>
[TestClass]
public class SessionLooksTests : SessionLooksTestBase
{
    // ---------------------------------------------------------------------------------------------
    // Picking a look (CAP-07-UC-01)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    [DataRow(1280, 800)]
    [DataRow(375, 667)]
    public async Task AC_07_01_PickerOffersFourWithNameStickersPicked(int width, int height)
    {
        await Page.SetViewportSizeAsync(width, height);
        var form = new CreateSessionPage(Page);
        await form.OpenAsync();

        await Expect(form.LookOptions).ToHaveCountAsync(4);
        var labels = new[] { "Name stickers", "Game show", "Prize balls", "Classic" };
        for (var i = 0; i < labels.Length; i++)
        {
            await Expect(form.LookOptions.Nth(i)).ToHaveAccessibleNameAsync(labels[i]);
            await Expect(form.LookOptions.Nth(i)).ToBeCheckedAsync(new() { Checked = i == 0 });
        }

        await Looks.ExpectAsync(Page, Looks.NameStickers);
    }

    [TestMethod]
    [DataRow(1280, 800)]
    [DataRow(375, 667)]
    public async Task AC_07_02_PickingALookRestylesTheFormAndKeepsWhatWasTyped(int width, int height)
    {
        await Page.SetViewportSizeAsync(width, height);
        var form = new CreateSessionPage(Page);
        await form.OpenAsync();
        await form.FillAsync("Holiday Party", keepDisconnectedEntrants: false, look: Looks.NameStickers);
        var before = await PageColorsAsync();

        await form.PickLookAsync(Looks.GameShow, WithinOneSecond);

        Assert.AreNotEqual(before, await PageColorsAsync(), "The page kept its colors.");
        await Expect(form.Look(Looks.NameStickers)).Not.ToBeCheckedAsync();
        await Expect(form.NameInput).ToHaveValueAsync("Holiday Party");
        await Expect(form.KeepSwitch).Not.ToBeCheckedAsync();

        // Typed and switched over the circuit too: the session is created with them.
        await form.CreateButton.ClickAsync();
        var host = new HostScreenPage(Page, Looks.GameShow);
        await Expect(host.SessionName).ToHaveTextAsync("Holiday Party");
        Assert.IsFalse(await TestApi.KeepDisconnectedEntrantsAsync(host.SessionId));
        await Looks.ExpectAsync(Page, Looks.GameShow);
    }

    [TestMethod]
    public async Task AC_07_08_RefusedCreateKeepsThePickedLook()
    {
        var form = new CreateSessionPage(Page);
        await form.OpenAsync();

        await form.SubmitExpectingRefusalAsync(new string('a', 61), Looks.GameShow);

        await Expect(form.NameError).ToHaveTextAsync(NameTooLong);
        await Expect(form.Look(Looks.GameShow)).ToBeCheckedAsync();
        await Looks.ExpectAsync(Page, Looks.GameShow);
        Assert.AreEqual(0, await TestApi.LiveSessionCountAsync());
    }

    // ---------------------------------------------------------------------------------------------
    // Every page of the session follows (CAP-07-BR-03, BR-04, BR-13)
    // ---------------------------------------------------------------------------------------------

    // Also AC-07-07: nothing on the host screen changes the look.
    [TestMethod]
    [DataRow(Looks.NameStickers, 1280, 800)]
    [DataRow(Looks.GameShow, 1280, 800)]
    [DataRow(Looks.PrizeBalls, 1280, 800)]
    [DataRow(Looks.Classic, 1280, 800)]
    [DataRow(Looks.NameStickers, 375, 667)]
    [DataRow(Looks.GameShow, 375, 667)]
    [DataRow(Looks.PrizeBalls, 375, 667)]
    [DataRow(Looks.Classic, 375, 667)]
    public async Task AC_07_03_HostScreenShowsTheLookInBothViews(string look, int width, int height)
    {
        await Page.SetViewportSizeAsync(width, height);
        var host = await CreateAsync(look, shrink: false);
        var form = new CreateSessionPage(Page);

        await host.ExpectEnlargedAsync();
        await Looks.ExpectAsync(Page, look);
        await Expect(form.LookPicker).ToHaveCountAsync(0);
        await Expect(form.LookOptions).ToHaveCountAsync(0);

        await host.ShrinkQrAsync();
        await Looks.ExpectAsync(Page, look);
        await host.WaitForStarfieldRunningAsync();
        await Expect(Page.GetByRole(AriaRole.Radio)).ToHaveCountAsync(0);
        await Expect(host.Starfield).ToHaveCountAsync(look == Looks.Classic ? 1 : 0);
        await Expect(host.NameBoard).ToHaveCountAsync(look == Looks.Classic ? 0 : 1);
    }

    [TestMethod]
    public async Task AC_07_04_RefreshAndSecondTabKeepTheLook()
    {
        var host = await CreateAsync(Looks.PrizeBalls);

        await Page.ReloadAsync();
        await host.ExpectStandardAsync();
        await Looks.ExpectAsync(Page, Looks.PrizeBalls);

        var second = await OpenHostTabAsync(host.SessionId, Looks.PrizeBalls);
        await second.ExpectStandardAsync();
        await Looks.ExpectAsync(second.Page, Looks.PrizeBalls);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task AC_07_05_PhoneFollowsTheLookByLinkAndByCode(bool byCode)
    {
        var host = await CreateAsync(Looks.GameShow, shrink: false);
        var phone = new EntryPage(await NewPhoneAsync());
        if (byCode)
        {
            var home = new HomePage(phone.Page);
            await home.OpenInteractiveAsync();
            await home.JoinWithCodeAsync(await host.JoinCodeTextAsync());
            await Expect(phone.Form).ToBeVisibleAsync();
        }
        else
        {
            await phone.OpenFormAsync(host.SessionId);
        }

        await Looks.ExpectAsync(phone.Page, Looks.GameShow);

        await phone.EnterAsync("Ana");
        await Looks.ExpectAsync(phone.Page, Looks.GameShow);

        await phone.Page.ReloadAsync();
        await Expect(phone.EnteredName).ToHaveTextAsync("Ana");
        await Looks.ExpectAsync(phone.Page, Looks.GameShow);
    }

    [TestMethod]
    [DataRow(1280, 800)]
    [DataRow(375, 667)]
    public async Task AC_07_06_HomeAndUnknownSessionAreNameStickers(int width, int height)
    {
        await Page.SetViewportSizeAsync(width, height);
        await new HomePage(Page).OpenInteractiveAsync();
        await Looks.ExpectAsync(Page, Looks.NameStickers);

        var join = new JoinPage(Page);
        await join.OpenAsync("k7Qm2xVt9LpR");
        await Expect(join.SessionEnded).ToBeVisibleAsync();
        await Looks.ExpectAsync(Page, Looks.NameStickers);
    }

    [TestMethod]
    public async Task AC_07_22_EndedSessionKeepsItsLookUntilRefresh()
    {
        var host = await CreateAsync(Looks.GameShow);
        var phone = await EnterOnPhoneAsync(host.SessionId, "Ana");

        await host.OpenEndConfirmAsync();
        await host.EndConfirm.ClickAsync();

        await Expect(phone.SessionEnded).ToHaveTextAsync(SessionEnded);
        await Looks.ExpectAsync(phone.Page, Looks.GameShow);

        await phone.Page.ReloadAsync();
        await Expect(phone.SessionEnded).ToHaveTextAsync(SessionEnded);
        await Looks.ExpectAsync(phone.Page, Looks.NameStickers);
    }

    // ---------------------------------------------------------------------------------------------
    // What a look doesn't change (CAP-07-BR-05)
    // ---------------------------------------------------------------------------------------------

    // One expected list for all four looks: the same entrants and wins give the same controls, the same draw
    // and the same words.
    [TestMethod]
    [DataRow(Looks.NameStickers)]
    [DataRow(Looks.GameShow)]
    [DataRow(Looks.PrizeBalls)]
    [DataRow(Looks.Classic)]
    public async Task AC_07_10_ControlsAreTheSameInEveryLook(string look)
    {
        var host = await CreateAsync(look, shrink: false);
        string[] enlarged = ["Copy link", "Shrink QR code", "Manage people", "End session"];
        CollectionAssert.AreEqual(enlarged, await ControlsAsync(host.Root));
        await host.ShrinkQrAsync();
        await host.WaitForStarfieldRunningAsync();

        var phone = new EntryPage(await NewPhoneAsync());
        await phone.OpenFormAsync(host.SessionId);
        CollectionAssert.AreEqual(new[] { "Join Session" }, await ControlsAsync(phone.Root));
        await phone.EnterAsync("Ana");
        CollectionAssert.AreEqual(Array.Empty<string>(), await ControlsAsync(phone.Root));
        await TestApi.AddEntrantAsync(host.SessionId, "Ben");
        await host.WaitForStarfieldNameAsync("Ben", 15000);
        await Expect(host.ShowWinner).ToBeEnabledAsync();
        string[] standard = ["Copy link", "Enlarge QR code", "Show Winner", "Manage people", "End session"];
        CollectionAssert.AreEqual(standard, await ControlsAsync(host.Root));

        // CAP-05-CFG-01: 3 seconds from the press, in every look. The clock started before the click.
        var sincePress = Stopwatch.StartNew();
        await host.ShowWinnerAsync();
        string[] revealing = ["Copy link", "Enlarge QR code (disabled)", "Show Winner (disabled)", "Manage people", "End session"];
        CollectionAssert.AreEqual(revealing, await ControlsAsync(host.Root));
        var first = await host.WaitForLandingAsync();
        Assert.IsGreaterThanOrEqualTo(2900L, sincePress.ElapsedMilliseconds, "Landed too early.");
        Assert.IsLessThan(3000L + (long)WithinTwoSeconds, sincePress.ElapsedMilliseconds, "Landed too late.");
        await host.ExpectWinnerAsync(first);

        // The first winner isn't eligible again until everyone has won (CAP-05-BR-04).
        await Expect(host.ShowWinner).ToBeEnabledAsync();
        await host.ShowWinnerAsync();
        var second = await host.WaitForLandingAsync();
        CollectionAssert.AreEquivalent(new[] { "Ana", "Ben" }, new[] { first, second });
        await Expect(host.PoolResetNotice).ToHaveTextAsync("Everyone has won once. The next draw includes everyone again.");
        await Expect(host.ShowWinner).ToBeEnabledAsync();
        CollectionAssert.AreEqual(standard, await ControlsAsync(host.Root));
        await Expect(phone.WinnerMessage).ToHaveTextAsync(YouWon);
        CollectionAssert.AreEqual(Array.Empty<string>(), await ControlsAsync(phone.Root));
    }
}
