using PickAName.E2ETests.Fixtures;

namespace PickAName.E2ETests.PageObjects;

/// <summary>A session's join link as any browser sees it (plan A6).</summary>
public sealed class JoinPage(IPage page)
{
    public ILocator Root => page.GetByTestId("join-page");

    /// <summary>CAP-03-WARN-04.</summary>
    public ILocator SessionEnded => Root.GetByTestId("session-ended");

    /// <summary>The entrant experience: CAP-04's entry form (no host controls).</summary>
    public ILocator EntryForm => Root.GetByTestId("entry-form");

    /// <summary>"Session: &lt;name&gt;" on the entry form (AC-04-01).</summary>
    public ILocator EntrantSessionName => EntryForm.GetByTestId("session-name");

    public ILocator HostScreen => Root.GetByTestId("host-screen");

    public ILocator HostControls => page.GetByTestId("end-session");

    public async Task OpenAsync(string sessionId) =>
        await page.GotoAsync($"{TestConfig.BaseUrl}/join/{sessionId}");

    public async Task OpenLinkAsync(string joinLink) => await page.GotoAsync(joinLink);
}
