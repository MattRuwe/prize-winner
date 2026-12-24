namespace PickAName.E2ETests.PageObjects;

/// <summary>
/// The Manage people panel over the host screen (CAP-06-UC-01, UC-02; ManagePeople.razor), in the tab that
/// opened it. Hidden, it isn't in the page at all.
/// </summary>
public sealed class ManagePeoplePanel(IPage page)
{
    private readonly HostScreenPage _host = new(page);

    public ILocator Root => page.GetByTestId("manage-panel");

    public ILocator Close => Root.GetByTestId("manage-close");

    public ILocator SearchBox => Root.GetByTestId("manage-search");

    /// <summary>The names listed, in the order shown.</summary>
    public ILocator Names => Root.GetByTestId("manage-person-name");

    public ILocator RemoveButtons => Root.GetByTestId("manage-remove");

    /// <summary>"Winner", beside everyone whose win has landed.</summary>
    public ILocator Winners => Root.GetByTestId("manage-person-winner");

    /// <summary>"No one has joined yet."</summary>
    public ILocator Empty => Root.GetByTestId("manage-empty");

    /// <summary>"No one by that name."</summary>
    public ILocator NoMatch => Root.GetByTestId("manage-no-match");

    /// <summary>CAP-06-WARN-04's live region: empty with nothing to say.</summary>
    public ILocator Notice => Root.GetByTestId("manage-notice");

    /// <summary>The Blocked list; not in the page when no one is blocked (CAP-06-UC-02 1.alt.1).</summary>
    public ILocator Blocked => Root.GetByTestId("manage-blocked");

    public ILocator BlockedNames => Blocked.GetByTestId("manage-blocked-name");

    /// <summary>The remove box, CAP-06-WARN-01.</summary>
    public ILocator Box => Root.GetByTestId("remove-box");

    public ILocator Question => Box.GetByTestId("remove-question");

    public ILocator Choices => Box.GetByTestId("remove-choices");

    /// <summary>"Their win will be cleared.", only for someone with a landed win.</summary>
    public ILocator WinLine => Box.GetByTestId("remove-win");

    public ILocator Remove => Box.GetByTestId("remove-confirm");

    public ILocator RemoveAndBlock => Box.GetByTestId("remove-block");

    public ILocator Cancel => Box.GetByTestId("remove-cancel");

    /// <summary>One person's row, by their exact name.</summary>
    public ILocator Person(string name) =>
        Root.GetByTestId("manage-person").Filter(new() { Has = page.GetByText(name, new() { Exact = true }) });

    /// <summary>One row of the Blocked list, by its exact name.</summary>
    public ILocator BlockedPerson(string name) =>
        Root.GetByTestId("manage-blocked-person").Filter(new() { Has = page.GetByText(name, new() { Exact = true }) });

    public ILocator UnblockButton(string name) => BlockedPerson(name).GetByTestId("manage-unblock");

    /// <summary>Chooses Manage people and returns once the panel shows, the search box empty and focused.</summary>
    public async Task OpenAsync()
    {
        await _host.ManagePeople.ClickAsync();
        await Assertions.Expect(Root).ToBeVisibleAsync();
        await Assertions.Expect(SearchBox).ToHaveValueAsync("");
        await Assertions.Expect(SearchBox).ToBeFocusedAsync();
        await Assertions.Expect(_host.ManagePeople).ToHaveAttributeAsync("aria-expanded", "true");
    }

    /// <summary>Waits until this tab shows only the button (CAP-06-BR-11).</summary>
    public async Task ExpectHiddenAsync()
    {
        await Assertions.Expect(Root).ToHaveCountAsync(0);
        await Assertions.Expect(_host.ManagePeople).ToHaveAttributeAsync("aria-expanded", "false");
    }

    /// <summary>Types in the search box, replacing what was there.</summary>
    public async Task SearchAsync(string text)
    {
        await SearchBox.FillAsync(text);
        await Assertions.Expect(SearchBox).ToHaveValueAsync(text);
    }

    /// <summary>Chooses Remove beside a name and returns once the box asks about them, with the focus on Cancel.</summary>
    public async Task PickAsync(string name)
    {
        await Person(name).GetByTestId("manage-remove").ClickAsync();
        await Assertions.Expect(Question).ToHaveTextAsync($"Remove {name}?");
        await Assertions.Expect(Cancel).ToBeFocusedAsync();
    }

    /// <summary>Removes someone, with a block or not, and returns once they are off this tab's list.</summary>
    public async Task RemoveAsync(string name, bool block = false)
    {
        await PickAsync(name);
        await (block ? RemoveAndBlock : Remove).ClickAsync();
        await Assertions.Expect(Box).ToHaveCountAsync(0);
        await Assertions.Expect(Person(name)).ToHaveCountAsync(0);
    }
}
