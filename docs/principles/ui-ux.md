# UI and UX (UI)

Owner: the product owner

Components, render modes, forms, mobile layout, empty and error states, and accessibility. The
MudBlazor and Blazor traps, with code, are in [`../dev/ui-gotchas.md`](../dev/ui-gotchas.md). How a
guardrail should behave is a product rule: see PR-PROD-07 and PR-PROD-08.

---

### PR-UI-01: Every page works on a phone

**Principle.** Every page is fully usable at 375, 768, 1024, 1280 and 1920 pixels wide: every
control visible and reachable, no horizontal page scroll.

**Why.** People use the app from phones in the field, and a desktop-only page shows up as "the
button isn't there".

**Applied here.** The top bar shows menus on desktop (`MudHidden Breakpoint="SmAndDown"`) and a
temporary drawer behind a menu button on phones (`MudHidden Breakpoint="MdAndUp"`). Stack buttons with
`<MudItem xs="12" sm="4">` and pad containers with `Class="px-2 px-md-4"`. MudBlazor breakpoints: xs
under 600, sm 600 to 960, md 960 to 1280, lg 1280 to 1920, xl 1920 and up. After a UI change, check
phone widths with the Playwright MCP's `browser_resize` against your worktree's stack.

**Discharges.** NF-ACC-01.

---

### PR-UI-02: Pages are InteractiveServer; layouts never get a render mode

**Principle.** Every page sets `@rendermode InteractiveServer`. A layout never sets a render mode. A
reusable component placed in a static layout sets its own. A read-only component sets none.

**Why.** A layout's `Body` is a `RenderFragment`, which can't be serialized across a render-mode
boundary, so a render mode on a layout fails with `Cannot pass the parameter 'Body' to component
'MainLayout'`. A child in a static layout that doesn't opt in renders but ignores every click.

**Applied here.** There is no WebAssembly project. A page that must be plain server HTML (a public
legal page, a page crawlers read) omits the render mode on purpose, and says so in a comment.

**Discharges.** None.

---

### PR-UI-03: Put a message beside the control that raised it

**Principle.** A refusal, warning or result renders next to the control that caused it, visible
without scrolling at phone width. A page-level banner is for page-level news only.

**Why.** "I tapped it and nothing happened" is the one report every misplaced message produces. In
the app this template came from, the refusal for a job's status buttons rendered about a hundred
lines of markup away, at the foot of a long card, so on a phone it was several hundred pixels
off-screen. The tell is that no request reached the server at all, because the refusal happened on
the client. A reminder that fired correctly at the top of a list was just as invisible to someone
scrolled to the bottom.

**Applied here.** Raise messages through one method that takes an anchor, so the anchor can't be
forgotten. When a "nothing happened" report comes in, check the logs for the request first: no
request means a client-side refusal is hiding; a request with a rejection means the message is
missing.

**Discharges.** NF-ERR-05, NF-ERR-06.

---

### PR-UI-04: Design the empty, loading, error and refused states

**Principle.** Every list and every screen that loads data has a deliberate loading state, empty
state, error state, and (where a permission or rule can refuse) refused state, each with wording that
tells the person what to do.

**Why.** These are the states seed data is least likely to produce, so they're the ones nobody sees
before a customer does. A generic "Unable to load" is a dead end.

**Applied here.** E2E tests cover the empty and refused states of every new surface (PR-TEST-09). The
error state shows the correlation id (PR-OPS-06).

**Discharges.** NF-ERR-02, NF-ERR-05.

---

### PR-UI-05: Bind MudBlazor values one way: `@bind-Value`, or `Value` plus `ValueChanged`

**Principle.** A MudBlazor input uses `@bind-Value` for plain binding, or `Value` with
`ValueChanged` when it needs custom logic. Never both. Generic components state `T`. Dialogs take
`IMudDialogInstance` as a cascading parameter.

**Why.** `@bind-Value` generates its own `ValueChanged`, so adding one fails with `The component
parameter 'ValueChanged' is used two or more times`. A generic component without `T` fails with
`The type of component 'MudChip' cannot be inferred`.

**Applied here.** `<MudSwitch @bind-Value="_on" T="bool" />` or
`<MudSwitch Value="_on" ValueChanged="@((bool v) => OnChanged(v))" T="bool" />`. Debounced search:
`<MudTextField @bind-Value="_q" DebounceInterval="300" OnDebounceIntervalElapsed="LoadAsync" />`. Close
a dialog with `MudDialog.Close(DialogResult.Ok(x))` or `DialogResult.Cancel()`.

**Discharges.** None.

---

### PR-UI-06: Validate forms with `EditForm` and annotations, not numeric clamps

**Principle.** Forms use `EditForm` with `DataAnnotationsValidator` and `[Range]` and friends on the
model. `MudNumericField` gets no `Min` or `Max`.

**Why.** `Min` and `Max` clamp the value before binding: 99999 silently becomes 50000, and the
validation that should have refused it never sees the real input.

**Applied here.** Set `For` on each field, and compute form validity with
`Validator.TryValidateObject`. The service validates again (PR-ARCH-04).

**Discharges.** NF-ERR-03.

---

### PR-UI-07: A `string` parameter always gets an `@`

**Principle.** Bind a component parameter to a field as `Param="@_field"`, every time.

**Why.** When the parameter's type is `string`, Razor compiles `Param="_field"` as literal text, and
the screen shows `_field` as the value. Every other type compiles the same syntax as an expression,
which is why the missing `@` builds clean and hides.

**Applied here.** Code review checks string parameters for the `@`.

**Discharges.** None.

---

### PR-UI-08: Pin overlays to the viewport

**Principle.** Every `Variant="Temporary"` drawer is added to the shared viewport-pinning rule in
`app.css`. The `.mud-popover-provider` pin in `app.css` stays. Critical CSS loads in `App.razor`, not
`<HeadContent>`. No `MudAppBar Fixed="true"`; use `position: sticky`.

**Why.** `MudLayout` is the page's scroll container, so an absolutely positioned drawer or popover is
placed against the scrolled content, not the screen. Open it after scrolling and it renders above
the viewport, invisible, while the dimmed scrim still appears, so people report "the menu didn't
open" and it works whenever they're at the top. CSS in `<HeadContent>` loads after the first render
and flickers. `Fixed="true"` uses the outer viewport width and pushes buttons off-screen on phones.

**Applied here.** See `../dev/ui-gotchas.md`. `!important` is required in the pinning rule because
MudBlazor's stylesheet loads after `app.css` with equal specificity.

**Discharges.** NF-ACC-01.

---

### PR-UI-09: Read a picked file's bytes the moment it's picked

**Principle.** Any flow that reads a file a person picked captures its bytes in the browser on the
input's change event, before anything goes to the server. Nothing streams an `IBrowserFile` after
the pick.

**Why.** `IBrowserFile.OpenReadStream()` pulls bytes lazily over SignalR, and the phone can revoke
the file handle first, failing with `NotReadableError`. It works on a desktop and fails on phones,
worst for cloud-backed photos on Android. A re-encode with `RequestImageFileAsync` doesn't fix it,
because the canvas still reads the revocable handle.

**Applied here.** A JS helper reads every picked file into memory on `change` and calls back with
metadata; the server pulls each file's bytes from it. Refuse oversize files before reading them, and
give an actionable message when a read fails ("save the photo to your phone first, then pick it
again"). See `../dev/ui-gotchas.md`.

**Discharges.** NF-ERR-05.

---

### PR-UI-10: Open a file picker from a `<label>`, never through the server

**Principle.** The visible upload button is a `<label for>` bound to a hidden `<input type="file">`
(`MudButton HtmlTag="label"`). Nothing opens a picker by a click handler that round-trips to the
server and calls `input.click()` from JS.

**Why.** Browsers open a picker only during the person's own gesture. Android Chrome allows a few
seconds' grace, so the round trip works there. iPhones refuse silently: the button ripples and no
chooser opens, and since nothing reaches the server, there's nothing to find in the logs. In the app
this template came from, every Android user could upload photos and the one iPhone user couldn't.

**Applied here.** Disable the input as well as the button while busy, because a label ignores the
button's `Disabled`. `MudFileUpload` already does this right.

**Discharges.** NF-ACC-01.

---

### PR-UI-11: Confirm destructive actions, naming what will be lost

**Principle.** An action that deletes, deactivates, sends, charges or can't be undone asks for a
confirm that names the consequence ("This removes Pat's access to every page. Their history stays.").

**Why.** A confirm that says "Are you sure?" gets clicked through. One that names the consequence is
the cheapest safeguard there is.

**Applied here.** Use a `MudDialog` with the consequence as its message and the action as the
confirm button's text.

**Discharges.** NF-DATA-02.

---

### PR-UI-12: Accessibility: label every input, reach every control by keyboard, keep contrast

**Principle.** Every input has a visible label tied to it. Every control is reachable and operable
by keyboard, in a sensible order. Text meets the contrast level in NF-ACC-02. Icons that act have an
accessible name.

**Why.** Accessibility is a requirement, not a polish pass, and the same labels and roles are what
tests locate by (PR-TEST-10), so an inaccessible page is also a hard page to test.

**Applied here.** Prefer MudBlazor components with `Label` set. Give an icon button `aria-label` (and
`Title`). Give anything a test drives a `data-testid`, without changing what people read. Check with
the browser's accessibility tree through the Playwright MCP.

**Discharges.** NF-ACC-02.

---

### PR-UI-13: MudBlazor providers live in one interactive component

**Principle.** `MudThemeProvider`, `MudPopoverProvider`, `MudDialogProvider` and `MudSnackbarProvider`
are declared once, in the interactive component the layout renders, not per page.

**Why.** Providers in a static layout don't work, and providers on every page duplicate dialogs and
snackbars.

**Applied here.** In this template they're in `Components/Layout/TopBar.razor`, which `MainLayout`
renders with `InteractiveServer`. `GuestLayout` (the sign-in page and other pages for people who
aren't signed in) brings its own.

**Discharges.** None.

---

### PR-UI-14: Sample names stay in the background; the one highlighted name is "Your name"

**Principle.** Decorative names (the still sky on the home and create pages, any mockup or empty
state) are first names, all quiet and close in size, drawn at random for each visit. Most are ones an
American audience recognizes; some are from other backgrounds. When one is highlighted as a winner, it
reads "Your name", never a real person's name.

**Why.** The brightest name on the home page was read as the site's name, and a single featured name
picks one culture over the others (stakeholder, 2026-12-22). "Your name" says what the site does
without featuring anyone. The names around it were a fixed list from many backgrounds until the main
audience, mostly American, didn't see themselves in it (stakeholder, 2026-12-27).

**Applied here.** `Components/Looks/SampleNames.cs` holds the one list, hundreds long so the same names
seldom come back. The page draws from it once and `StillSky.razor` puts the names in the look's places
(CAP-07), so they stay the same while the page connects and when another look is picked. A new name has
at most 6 letters, or it may not fit. The live host screen is unaffected: its names are always the
people in the room. Before anyone has entered, its stickers, tiles and balls are blank.

**Discharges.** None.
