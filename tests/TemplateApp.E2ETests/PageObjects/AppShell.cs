namespace TemplateApp.E2ETests.PageObjects;

/// <summary>The top bar every signed-in page has.</summary>
public sealed class AppShell(IPage page)
{
    public ILocator CurrentUser => page.GetByTestId("current-user");
    public ILocator UsersLink => page.GetByTestId("nav-users");
    public ILocator SignOut => page.GetByTestId("sign-out");
    public ILocator AccessDenied => page.GetByTestId("access-denied");
}

/// <summary>The user directory (CAP-02-UC-02).</summary>
public sealed class UsersPage(IPage page)
{
    public ILocator Table => page.GetByTestId("users-table");
    public ILocator Rows => Table.Locator("tbody tr");

    public ILocator RowFor(string email) => Rows.Filter(new() { HasText = email });
}
