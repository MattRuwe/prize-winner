# UI Gotchas: Blazor Server, MudBlazor, Forms, Phones and Uploads

> Read this before adding a page, a dialog, a drawer or popover, a form, a file upload, or a component
> parameter bound to a field. The rules are PR-UI-01 to PR-UI-13 in
> [`../principles/ui-ux.md`](../principles/ui-ux.md).

## Render Modes

**Pages use `InteractiveServer`.** There's no WebAssembly project.

| Component | Render mode | Why |
|-----------|-------------|-----|
| Layout (`MainLayout.razor`, `GuestLayout.razor`) | **Never** add `@rendermode` | `Body` is a `RenderFragment`, which can't cross a render-mode boundary |
| Page | `@rendermode InteractiveServer` | Its content inherits it |
| Reusable component in a static layout (`TopBar.razor`) | **Must** add `@rendermode InteractiveServer` | A child of a static layout must opt in, or it ignores clicks |
| Read-only display component | omit | No events |
| A page that must be plain server HTML (a public legal page, a page crawlers read) | omit, on purpose, with a comment | Real redirects and full text for crawlers |

A render mode on a layout fails with `Cannot pass the parameter 'Body' to component 'MainLayout'`.

**`HttpContext` is null in an interactive callback.** Anything that sets a cookie or needs the
request happens on an HTTP response, never over the circuit: middleware during the page request (the
host cookie, CAP-03 plan A4), or an HTTP endpoint the page posts to.

## MudBlazor Providers

`MudThemeProvider`, `MudPopoverProvider`, `MudDialogProvider` and `MudSnackbarProvider` live in
`Components/Layout/TopBar.razor` (interactive), not per page. `GuestLayout.razor` brings its own,
because it has no top bar. A page that adds another provider gets doubled dialogs.

## Binding MudBlazor Values

**Use `@bind-Value` for plain binding, or `Value` plus `ValueChanged` for custom logic. Never both.**
`@bind-Value` generates `ValueChanged`, so adding one fails with
`The component parameter 'ValueChanged' is used two or more times`.

```razor
<MudSwitch @bind-Value="_isActive" T="bool" />
<MudSwitch Value="_flag" ValueChanged="@((bool v) => OnChangedAsync(v))" T="bool" />
<MudTextField @bind-Value="_search" DebounceInterval="300" OnDebounceIntervalElapsed="LoadAsync" />
```

- Generic components like `MudChip<T>` need `T` stated, or fail with
  `The type of component 'MudChip' cannot be inferred`.
- Dialogs take the **interface** as a cascading parameter:
  `[CascadingParameter] IMudDialogInstance MudDialog { get; set; }`, then
  `MudDialog.Close(DialogResult.Ok(x))` or `MudDialog.Close(DialogResult.Cancel())`.

## A `string` Parameter Needs `@`

**Always write `Param="@_field"`.** When the parameter's declared type is `string` or `string?`,
Razor compiles `Param="_field"` as literal text, and the screen shows `_field` as the value. For any
other type, including a generic `T`, the same syntax compiles as an expression, which is why most
bindings without `@` work and this one hides. It builds clean.

## Forms and Validation

**Don't use `MudNumericField` `Min` and `Max`.** They clamp the value before binding: 99999 becomes
50000 before validation ever sees it. Use `EditForm` with `DataAnnotationsValidator` and `[Range]` on
the model, set `For` on each field, and compute form validity with `Validator.TryValidateObject`.
Show validation messages beside the field (NF-ERR-03). The service validates again.

## Custom Events

A custom event (`@onjoinsubmit`, CAP-04 plan A16) needs three things, and missing any one fails in
the browser, not the build:

- **The `[EventHandler]` attributes sit on a public static class named `EventHandlers`.** Under any
  other name the Razor compiler doesn't see them, compiles `@onjoinsubmit` as a plain attribute, and
  the browser fails the render batch with `'@onjoinsubmit' is not a valid attribute name`; the circuit
  dies and the page sits on its prerendered markup.
- **The browser registers it** in `wwwroot/PickAName.UI.lib.module.js`, `afterWebStarted(blazor)`.
- **`:preventDefault` acts only while the circuit is connected.** With the connection down Blazor drops
  the event before preventing the default, so a `<form>` submit becomes a real GET to the same address
  and the reload loses what was typed. Stop such a form's submit in your own capture listener as well
  (`data-join-form` in the same file).

## Browser State Across a Dropped Connection

A JS interop call made while the circuit's connection is down is lost: Blazor re-sends unacknowledged
render batches when the connection comes back, but not JS calls, and the call's task fails or hangs
until the interop timeout. So markup catches up by itself and anything kept in the page's JS doesn't.
A component that keeps browser state (the host screen's starfield, CAP-05 plan pre-build review Phase
4, M1) remembers only what the browser confirmed applying, and replays from its current state on
`CircuitIdentity.ConnectionUp`, which `HostPresenceCircuitHandler.OnConnectionUpAsync` raises.

## Phones

**Every page works at 375, 768, 1024, 1280 and 1920 pixels wide.**

- The top bar shows menus on desktop (`MudHidden Breakpoint="Breakpoint.SmAndDown"`) and a temporary
  drawer behind a menu button on phones (`MudHidden Breakpoint="Breakpoint.MdAndUp"`).
- Stack buttons with `<MudItem xs="12" sm="4">`; pad containers with `Class="px-2 px-md-4"`.
- Breakpoints: xs under 600, sm 600 to 960, md 960 to 1280, lg 1280 to 1920, xl 1920 and up.
- **Put a message beside the control that raised it** (PR-UI-03). On a phone, a message at the top or
  bottom of a long page is invisible, and people report "I tapped it and nothing happened." The tell
  is that no request reached the server.

## Positioning Traps

`MudLayout` is the page's scroll container (`overflow: hidden auto`). Anything positioned
`absolute` inside it is placed against the scrolled content, not the screen.

- **Temporary drawers.** A `MudDrawer` with `Variant="DrawerVariant.Temporary"` that `MudLayout`
  doesn't own as its drawer gets `position: absolute`. Open it after scrolling down and it renders
  above the viewport, invisible, while the dimmed overlay (which *is* fixed) still appears, so people
  report "the menu didn't open" and it works whenever they're at the top. **Add every new temporary
  drawer's class to the shared pinning rule in `app.css`.** `!important` is required, because
  MudBlazor's stylesheet loads after `app.css` with equal specificity.
- **Popovers.** MudBlazor computes popover coordinates relative to the viewport but renders them
  `absolute` inside the provider, which scrolls with the layout, so on a scrolled phone, dropdowns
  render off-screen above. The fix in `app.css` pins the provider to the viewport; leave it alone:

  ```css
  .mud-popover-provider { position: fixed; top: 0; left: 0; width: 100%; height: 0;
                          z-index: 1500; pointer-events: none; }
  .mud-popover-provider > * { pointer-events: auto; }
  ```

  The `z-index` keeps popovers above dialog overlays. Upstream: MudBlazor issue #11825.
- **`MudAppBar Fixed="true"`** uses `position: fixed` at the outer viewport width and pushes buttons
  off-screen on phones. Use `position: sticky`.
- **CSS in `<HeadContent>`** loads after the first render and flickers. Load critical CSS in
  `App.razor`'s `<head>`.

## Fitting and Checking Drawn Text

- **`scrollWidth` doesn't see text that runs into padding.** Text wider than its line slides into the
  right padding first, so an element with padding reports a fit while the words sit off center.
  Measure the words' own box as well (`nameboard.js`, `placeWinner`).
- **A tilted element's rectangle takes in its neighbors.** `getBoundingClientRect()` on rotated text is
  the upright box around it. A check that reads pixels there must tell the text's own from the rest
  (`LookChecks.MeasureText`).
- **The page can show new markup before the JS call that goes with it.** Blazor renders the winner's
  card, then calls `land()`. Code that measures the page on a timer sees the card in between.

**Canvas text needs a small set of font sizes.** A size worked out per item per frame (`31.4159px`) makes
the browser set up a new font for every `fillText`. The first host screen drew its names on a canvas this way, and 500 names
ran at 4 frames a second; rounding the size to the half pixel gave 60 and looked the same. The sign of it in a browser test
is a timeout on a page that looks fine: the page is too busy to answer.

## File Uploads

### Read the bytes the moment the file is picked

`IBrowserFile.OpenReadStream()` doesn't read the file when it's picked. It returns a stream that
pulls bytes over SignalR as the server reads, and the browser holds only a reference to the file,
which the phone can revoke first. The read then fails with
`InvalidOperationException: An error occurred while reading the remote stream: NotReadableError`.
It hits hardest on Android picking from cloud photo apps (the picker hands back a stub that expires
almost immediately), on iPhones picking an iCloud or HEIC photo, and on slow networks. Retrying fails
the same way. Re-encoding with `RequestImageFileAsync` isn't a fix: the canvas reads the same
revocable handle.

**The fix:** a native `<input type="file">` whose `change` handler (in JS) reads every picked file
into memory at once, optionally downscaling images, then calls a `[JSInvokable]` method on the
component with the files' metadata; the server pulls the bytes from the browser's memory and frees
them. Once the bytes are in the page, the OS has nothing to revoke.

- Any new flow that reads a picked file on the server goes through that helper. A direct
  `file.OpenReadStream().CopyToAsync()` works on a desktop and fails on phones.
- Downscale images when the server doesn't need the original; pass a raw mode when it must see the
  file exactly as picked (a logo whose format and size are checked).
- Refuse oversize files before reading them, and name the size in the message.
- Tell the person what to do: "save the photo to your phone first, then pick it again" beats "Upload
  failed".
- In E2E, wait until the helper has attached (it marks the input) before setting a file; a file set
  earlier is dropped with no error.

### Open the picker from a `<label>`

Browsers open a file chooser only during the person's own gesture. A `MudButton OnClick` goes to the
server and back before JS can call `input.click()`, and by then the gesture is over. Android Chrome
allows a few seconds' grace, so it works there. iPhones refuse silently: the button ripples, no
chooser opens, and since nothing reaches the server there's nothing in the logs.

```razor
<input type="file" id="@_inputId" accept="image/*" class="d-none" disabled="@_busy" aria-hidden="true" />
<MudButton HtmlTag="label" for="@_inputId" Disabled="_busy">Add photo</MudButton>
```

Disable the input as well as the button while busy: a label ignores the button's `Disabled`, so a tap
during upload would reopen the picker. `MudFileUpload`'s `ActivatorContent` already does this right.

## Accessibility

- Every input has a `Label`. Every icon button has an `aria-label` (and `Title`).
- Every control is reachable by keyboard in a sensible order; check by tabbing through the page.
- Give anything a test drives a `data-testid`, without changing what people read.
- Check the accessibility tree through the Playwright MCP's snapshot.
