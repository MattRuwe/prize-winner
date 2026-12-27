using System.Text.RegularExpressions;
using PickAName.E2ETests.Fixtures;

namespace PickAName.E2ETests.PageObjects;

/// <summary>The create form at <c>/new</c> (CAP-03-UC-01 steps 2 to 5).</summary>
public sealed partial class CreateSessionPage(IPage page)
{
    public ILocator Root => page.GetByTestId("create-session");

    public ILocator NameInput => page.GetByLabel("Session name");

    public ILocator KeepSwitch => page.GetByLabel("Keep entrants who disconnect");

    /// <summary>The look picker's four radio buttons, in the order shown (CAP-07-UC-01 step 1).</summary>
    public ILocator LookOptions => LookPicker.GetByRole(AriaRole.Radio);

    public ILocator LookPicker => Root.GetByTestId("look-picker");

    public ILocator Look(string look) => LookPicker.GetByTestId($"look-{look}");

    public ILocator CreateButton => page.GetByTestId("create-button");

    /// <summary>CAP-03-WARN-01 under the name field.</summary>
    public ILocator NameError => page.GetByTestId("name-error");

    /// <summary>CAP-03-WARN-03 after Create Session (UC-01 5.alt.1).</summary>
    public ILocator AlreadyHosting => Root.GetByTestId("already-hosting");

    public ILocator AlreadyHostingMessage => Root.GetByTestId("already-hosting-message");

    [GeneratedRegex(@"/join/[A-Za-z0-9]{12}$")]
    public static partial Regex HostScreenUrl();

    public async Task OpenAsync(string? replaceSessionId = null)
    {
        var query = replaceSessionId is null ? "" : $"?replace={replaceSessionId}";
        await page.GotoAsync($"{TestConfig.BaseUrl}/new{query}");
        await WaitInteractiveAsync();
    }

    /// <summary>Waits for the circuit: keystrokes before it attaches are lost.</summary>
    public Task WaitInteractiveAsync() =>
        Assertions.Expect(Root).ToHaveAttributeAsync("data-interactive", "yes");

    /// <summary>Picks a look and returns once the page shows in it (CAP-07-UC-01 steps 2 and 3).</summary>
    public async Task PickLookAsync(string look, float? timeoutMs = null)
    {
        await Look(look).CheckAsync();
        await Looks.ExpectAsync(page, look, timeoutMs);
        await Assertions.Expect(Look(look)).ToBeCheckedAsync();
    }

    /// <summary>
    /// Types the name, sets the switch and picks the look, without creating. Classic unless the test names
    /// another, so the tests of the starfield and the draw keep checking what they were written for
    /// (session-looks plan A9).
    /// </summary>
    public async Task FillAsync(string? name, bool keepDisconnectedEntrants = true, string look = Looks.Classic)
    {
        await PickLookAsync(look);
        await NameInput.FillAsync(name ?? "");
        await Assertions.Expect(NameInput).ToHaveValueAsync(name ?? "");
        if (!keepDisconnectedEntrants)
        {
            await KeepSwitch.SetCheckedAsync(false);
            await Assertions.Expect(KeepSwitch).Not.ToBeCheckedAsync();
        }
    }

    /// <summary>Creates a session, in Classic unless told otherwise, and returns once this tab shows its host screen.</summary>
    public async Task<HostScreenPage> CreateAsync(string? name, bool keepDisconnectedEntrants = true, string look = Looks.Classic)
    {
        await FillAsync(name, keepDisconnectedEntrants, look);
        await CreateButton.ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(HostScreenUrl());
        var host = new HostScreenPage(page, look);
        await Assertions.Expect(host.Root).ToBeVisibleAsync();
        return host;
    }

    /// <summary>Presses Create Session expecting a refusal: the page stays on the form.</summary>
    public async Task SubmitExpectingRefusalAsync(string? name, string look = Looks.Classic)
    {
        await FillAsync(name, look: look);
        await CreateButton.ClickAsync();
    }
}
