using PickAName.E2ETests.Fixtures;

namespace PickAName.E2ETests.PageObjects;

/// <summary>
/// The entrant's phone at a session's join link (CAP-04-UC-01, UC-02; EntrantView.razor): the entry
/// form, the entered view, or CAP-03-WARN-04. The form and the entered view render only once the
/// circuit is interactive, so seeing either means the page can be driven.
/// </summary>
public sealed class EntryPage(IPage page)
{
    public IPage Page => page;

    public ILocator Root => page.GetByTestId("entrant-view");

    public ILocator Form => Root.GetByTestId("entry-form");

    /// <summary>"Session: &lt;name&gt;", on the form or the entered view.</summary>
    public ILocator SessionName => Root.GetByTestId("session-name");

    public ILocator NameInput => Form.GetByTestId("entrant-name-input");

    public ILocator JoinButton => Form.GetByTestId("join-button");

    /// <summary>CAP-04-WARN-01 to WARN-03, under the field.</summary>
    public ILocator NameError => Form.GetByTestId("name-error");

    /// <summary>CAP-04-WARN-04, beside Join Session.</summary>
    public ILocator EntryError => Form.GetByTestId("entry-error");

    /// <summary>CAP-04-WARN-05 or CAP-06-WARN-02, above the form.</summary>
    public ILocator RemovedNotice => Form.GetByTestId("removed-notice");

    /// <summary>CAP-06-WARN-03, in place of the form while the device is blocked (CAP-06-BR-07).</summary>
    public ILocator BlockedNotice => Root.GetByTestId("blocked-notice");

    /// <summary>CAP-04-WARN-06, beside Join Session while the connection is down.</summary>
    public ILocator OfflineNote => Form.GetByTestId("offline-note");

    public ILocator EnteredView => Root.GetByTestId("entered-view");

    public ILocator EnteredName => EnteredView.GetByTestId("entered-name");

    /// <summary>"You are the winner!" under the name (CAP-05-BR-09).</summary>
    public ILocator WinnerMessage => EnteredView.GetByTestId("winner-message");

    /// <summary>CAP-03-WARN-04.</summary>
    public ILocator SessionEnded => page.GetByTestId("session-ended");

    /// <summary>CAP-04-WARN-06 over the page (ReconnectModal.razor).</summary>
    public ILocator ReconnectMessage => page.GetByTestId("reconnect-message");

    public static string JoinUrl(string sessionId) => $"{TestConfig.BaseUrl}/join/{sessionId}";

    public async Task OpenAsync(string sessionId) => await page.GotoAsync(JoinUrl(sessionId));

    /// <summary>Opens the join link and waits for the entry form, which means the circuit is attached.</summary>
    public async Task OpenFormAsync(string sessionId)
    {
        await OpenAsync(sessionId);
        await Assertions.Expect(Form).ToBeVisibleAsync();
    }

    /// <summary>Types the name, replacing what was in the field.</summary>
    public async Task FillAsync(string name)
    {
        await NameInput.FillAsync(name);
        await Assertions.Expect(NameInput).ToHaveValueAsync(name);
    }

    /// <summary>Enters and returns once the entered view shows the name it was entered with.</summary>
    public async Task EnterAsync(string name, string? shownAs = null)
    {
        await FillAsync(name);
        await JoinButton.ClickAsync();
        await Assertions.Expect(EnteredView).ToBeVisibleAsync();
        await Assertions.Expect(EnteredName).ToHaveTextAsync(shownAs ?? name);
    }

    /// <summary>Presses Join Session expecting a refusal: the caller asserts the message.</summary>
    public async Task SubmitExpectingRefusalAsync(string name)
    {
        await FillAsync(name);
        await JoinButton.ClickAsync();
    }
}
