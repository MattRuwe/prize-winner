using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using PickAName.E2ETests.Fixtures;
using PickAName.E2ETests.PageObjects;

namespace PickAName.E2ETests.Tests;

/// <summary>CAP-07: confetti, reduced motion and the QR code (BR-09 to BR-11).</summary>
[TestClass]
public class SessionLooksEffectsTests : SessionLooksTestBase
{
    // ---------------------------------------------------------------------------------------------
    // Confetti (CAP-07-BR-09)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    [DataRow(Looks.NameStickers)]
    [DataRow(Looks.GameShow)]
    [DataRow(Looks.PrizeBalls)]
    public async Task AC_07_14_ConfettiFallsOnceOnHostAndPhone(string look)
    {
        var host = await CreateAsync(look);
        var second = await OpenHostTabAsync(host.SessionId, look);
        await second.WaitForStarfieldRunningAsync();
        var phone = await EnterOnPhoneAsync(host.SessionId, "Ana", watchConfetti: true);
        await host.WaitForStarfieldNameAsync("Ana", 15000);

        // Ana is the only entrant, so she wins.
        await host.ShowWinnerAsync();
        await second.ExpectRevealingAsync();
        Assert.AreEqual(0, await ConfettiWatch.FallsAsync(Page), "Confetti fell before the landing.");
        Assert.AreEqual("Ana", await host.WaitForLandingAsync());

        foreach (var page in new[] { Page, second.Page, phone.Page })
        {
            await ConfettiWatch.ExpectFallsAsync(page, 1);
        }

        await ConfettiWatch.ExpectNoPiecesAsync(Page);

        await Page.ReloadAsync();
        await phone.Page.ReloadAsync();
        await host.ExpectWinnerAsync("Ana");
        await Expect(phone.WinnerMessage).ToHaveTextAsync(YouWon);
        await ConfettiWatch.ExpectAskedAsync(phone.Page);
        await ExpectCaughtUpAsync(host, "Ben");
        await second.WaitForStarfieldNameAsync("Ben", 15000);

        Assert.AreEqual(0, await ConfettiWatch.FallsAsync(Page), "Confetti fell again after a refresh of the host tab.");
        Assert.AreEqual(0, await ConfettiWatch.FallsAsync(phone.Page), "Confetti fell again after a refresh of the phone.");
        Assert.AreEqual(1, await ConfettiWatch.FallsAsync(second.Page), "Confetti fell twice for one landing.");
    }

    [TestMethod]
    public async Task AC_07_15_ClassicHasTrophiesAndNoConfetti()
    {
        var host = await CreateAsync(Looks.Classic);
        var phone = await EnterOnPhoneAsync(host.SessionId, "Ana", watchConfetti: true);
        await host.WaitForStarfieldNameAsync("Ana", 15000);

        await host.ShowWinnerAsync();

        await Expect(host.WinnerOverlay).ToHaveTextAsync("🏆 Ana 🏆");
        await host.ExpectWinnerAsync("Ana");
        await Expect(phone.WinnerMessage).ToHaveTextAsync(YouWon);
        await ExpectCaughtUpAsync(host, "Ben");
        foreach (var page in new[] { Page, phone.Page })
        {
            Assert.AreEqual(0, await ConfettiWatch.FallsAsync(page));
            Assert.AreEqual(0, await ConfettiWatch.PiecesAsync(page));
            await Expect(page.GetByTestId("confetti")).ToHaveCountAsync(0);
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AC_07_16_RemovalOrNextDrawClearsWinnerAndConfetti(bool byRemoval)
    {
        var host = await CreateAsync(Looks.PrizeBalls);
        await EnterOnPhoneAsync(host.SessionId, "Sam");
        await host.WaitForStarfieldNameAsync("Sam", 15000);
        // The removal box is open in another tab before the draw, so the removal comes while confetti falls.
        var other = await OpenHostTabAsync(host.SessionId, Looks.PrizeBalls);
        var panel = new ManagePeoplePanel(other.Page);
        await panel.OpenAsync();
        await panel.PickAsync("Sam");
        await DrawAndLandAsync(host);
        await ConfettiWatch.ExpectFallsAsync(Page, 1);

        if (byRemoval)
        {
            await Expect(panel.Remove).ToBeEnabledAsync();
            Assert.IsGreaterThan(0, await ConfettiWatch.PiecesAsync(Page), "The confetti was gone before the removal.");
            await panel.Remove.ClickAsync();
            await host.ExpectNoWinnerAsync(WithinTwoSeconds);
        }
        else
        {
            await Expect(host.ShowWinner).ToBeEnabledAsync();
            Assert.IsGreaterThan(0, await ConfettiWatch.PiecesAsync(Page), "The confetti was gone before the next draw.");
            await host.ShowWinnerAsync();
        }

        // Left alone it would lie there for seconds more; a landing's confetti lasts about 4 (plan A8).
        await ConfettiWatch.ExpectNoPiecesAsync(Page, 500);
        await Expect(host.WinnerCard).ToHaveCountAsync(0);
        Assert.AreEqual(1, await ConfettiWatch.FallsAsync(Page));
    }

    [TestMethod]
    public async Task AC_07_23_NoConfettiForAMissedLandingOnTheHostAndOnceOnThePhone()
    {
        var hostConnection = await CircuitConnection.InterceptAsync(Page);
        var host = await CreateAsync(Looks.GameShow);
        var second = await OpenHostTabAsync(host.SessionId, Looks.GameShow);
        await second.WaitForStarfieldRunningAsync();
        var phonePage = await NewPhoneAsync();
        await ConfettiWatch.InstallAsync(phonePage.Context);
        var phoneConnection = await CircuitConnection.InterceptAsync(phonePage);
        var phone = new EntryPage(phonePage);
        await phone.OpenFormAsync(host.SessionId);
        await phone.EnterAsync("Ana");
        await second.WaitForStarfieldNameAsync("Ana", 15000);

        await host.ShowWinnerAsync();
        await hostConnection.DropAsync();
        await phoneConnection.DropAsync();
        await ExpectStillRevealingAsync(host.SessionId, "the connections dropped");
        Assert.AreEqual("Ana", await second.WaitForLandingAsync());
        await ConfettiWatch.ExpectFallsAsync(second.Page, 1);
        await Expect(phone.WinnerMessage).ToHaveCountAsync(0);

        await hostConnection.RestoreAsync();
        await phoneConnection.RestoreAsync();

        await host.ExpectWinnerAsync("Ana", 30000);
        await ExpectCaughtUpAsync(host, "Ben");
        Assert.AreEqual(0, await ConfettiWatch.FallsAsync(Page), "Confetti fell for a landing this tab missed.");
        await Expect(phone.WinnerMessage).ToHaveTextAsync(YouWon, new() { Timeout = 30000 });
        await ConfettiWatch.ExpectFallsAsync(phone.Page, 1);

        var newTab = new EntryPage(await NewPhoneTabAsync(phone.Page));
        await newTab.OpenAsync(host.SessionId);
        await Expect(newTab.WinnerMessage).ToHaveTextAsync(YouWon);
        await ConfettiWatch.ExpectAskedAsync(newTab.Page);
        Assert.AreEqual(0, await ConfettiWatch.FallsAsync(newTab.Page), "Confetti fell again in a new tab.");
    }

    // ---------------------------------------------------------------------------------------------
    // Reduced motion and the QR code (CAP-07-BR-10, BR-11)
    // ---------------------------------------------------------------------------------------------

    [TestMethod]
    [DataRow(Looks.NameStickers)]
    [DataRow(Looks.GameShow)]
    [DataRow(Looks.PrizeBalls)]
    public async Task AC_07_17_ReducedMotionStaysStill(string look)
    {
        var phonePage = await NewPhoneAsync();
        foreach (var page in new[] { Page, phonePage })
        {
            await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        }

        await ConfettiWatch.InstallAsync(phonePage.Context);
        var host = await CreateAsync(look);
        var phone = new EntryPage(phonePage);
        await phone.OpenFormAsync(host.SessionId);
        await phone.EnterAsync("Ana");
        await host.WaitForStarfieldNameAsync("Ana", 15000);

        // A draw with Ana alone, so the phone shows the win too.
        await LookChecks.WatchAsync(Page);
        await LookChecks.WatchAsync(phonePage);
        var sincePress = Stopwatch.StartNew();
        await host.ShowWinnerAsync();
        Assert.AreEqual("Ana", await host.WaitForLandingAsync());
        Assert.IsGreaterThanOrEqualTo(2900L, sincePress.ElapsedMilliseconds, "Landed too early.");
        await host.ExpectWinnerAsync("Ana");
        await Expect(phone.WinnerMessage).ToHaveTextAsync(YouWon);
        await ConfettiWatch.ExpectAskedAsync(phonePage);

        // And one with names taking turns before and after it.
        await TestApi.AddNamesAsync(host.SessionId, People(200));
        await ExpectEveryoneKnownAsync(host, 201);
        await Expect(host.ShowWinner).ToBeEnabledAsync();
        await host.ShowWinnerAsync();
        await host.ExpectWinnerAsync(await host.WaitForLandingAsync());
        await ExpectCaughtUpAsync(host, "Zed");

        var watched = await LookChecks.StopWatchingAsync(Page);
        Assert.IsGreaterThan(20, watched.Frames, "The reveals were hardly watched.");
        CollectionAssert.AreEqual(Array.Empty<string>(), watched.Moving, $"Moving on the host: {string.Join("; ", watched.Moving)}");
        CollectionAssert.AreEqual(Array.Empty<string>(), (await LookChecks.StopWatchingAsync(phonePage)).Moving);
        Assert.AreEqual(0, await ConfettiWatch.FallsAsync(Page));
        Assert.AreEqual(0, await ConfettiWatch.FallsAsync(phonePage));
        // The reveal still showed: names lit up in turn, by color.
        Assert.IsGreaterThanOrEqualTo(3, (await host.HighlightChangesAsync()).Length);
    }

    [TestMethod]
    [DataRow(Looks.NameStickers)]
    [DataRow(Looks.GameShow)]
    [DataRow(Looks.PrizeBalls)]
    [DataRow(Looks.Classic)]
    public async Task AC_07_19_QrCodeIsDarkOnWhiteWithAMargin(string look)
    {
        // That it opens the join link when scanned is AC-03-01's unit test (JoinLinkQrCodeTests), and a real phone's.
        var host = await CreateAsync(look, shrink: false);
        await ExpectReadableQrAsync(host, $"{look}, enlarged");

        await host.ShrinkQrAsync();
        await ExpectReadableQrAsync(host, $"{look}, standard");
    }
}
