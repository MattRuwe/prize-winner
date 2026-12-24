# Implementation Plan — CAP-03 and CAP-04 Join Code

> **Status: Done** (2026-12-24).
>
> - **Phase 1**: Done 2026-12-24, verified in production (261ea82; the stakeholder confirmed the two-network wrong-code check)
>
> **History:** Plan written 2026-12-24. Round 1 (2026-12-24, overview v1.7.1): 0 critical, 1 major, 1 stakeholder, 5 minor, 0 dropped. Settled the enlarged layout for a session with no name, when old wrong-code counts are cleared, and what to do if the production address check fails. Round 2 (2026-12-24, overview v1.7.2): 0 critical, 0 major, 0 stakeholder, 7 minor, 0 dropped. Settled how the copy messages close and are announced, and the production check's exact steps.
>
> **Verdict:** Converged after round 2: no meaningful findings, every area covered.
>
> Read [CAP-04](../specs/04-cap-enter-raffle.md) CAP-04-UC-04, BR-14 to BR-17, CALC-02, AC-04-32 to
> AC-04-45 and DEC-17 to DEC-21 first, then [CAP-03](../specs/03-cap-host-raffle-session.md) BR-14 to
> BR-17, UC-06, AC-03-36 to AC-03-40 and DEC-22 to DEC-25.

## The short version

People can only get into a raffle by scanning the QR code or being sent the link. This adds a third
way: the host screen shows "Go to picka.name and enter **482 913**", and the home page gets a code
box at the top. Typing the code leads to the same place as scanning: the entry form, or the entered
view if that phone is already in.

The code is a second name for a session that already has an address. The home page asks the session
engine which session has the code, then goes to the join link that exists today, so everything after
that point (the entry form, one entry per phone, the host's own screen) is unchanged.

Six digits can be searched by a script, so the engine counts wrong codes per internet connection: 30
in a minute, then a one-minute wait. Right codes never count, so a room sharing one Wi-Fi can all
join at once.

On the host screen the code takes the place of the long link, and **Copy link** keeps the link
available for a chat or an email.

### Phases

| Phase | What it covers | Ships alone | Users see a change | Status |
|---|---|---|---|---|
| 1 | Join code on every session, shown on both host views with Copy link; code box on the home page; wrong-code limit (CAP-04-UC-04, CAP-03-UC-06, CAP-03-BR-15 to BR-17) | Yes | Yes | Done 2026-12-24, verified in production (261ea82) |

One phase: a code on the screen with nowhere to type it, or a box with no codes, is no use to anyone.

### Waiting on

| Item | From | Blocks |
|---|---|---|
| Nothing | — | — |

## Before any code

None. `picka.name` already redirects to `www.picka.name` over HTTP and HTTPS (checked with curl, 2026-12-24),
so the short address on the host screen works today.

**The live bug this phase also fixes (decided, stakeholder, 2026-12-24):** today a session with no name gets a
standard-size QR code in the enlarged view (`app.css:302`, `HostScreen.razor:47`; CAP-03-BR-14, AC-03-28). The fix ships
with the join code, in A11, not as a release of its own.

**Standing permission (stakeholder, 2026-12-24):** "Go ahead and commit/land/ship whenever you want to." Taken as
covering this plan's work only; it ends when the work has shipped (PR-AI-02).

## Architecture calls

- **A1 The code lives on the session and in the store's index** (PR-ARCH-01, CAP-03-BR-15).
  `RaffleSession` gains `required string JoinCode { get; init; }`, so it can't change (AC-03-38).
  `RaffleSessionStore` gains `_sessionIdByJoinCode`, filled in `Add`, emptied in `Remove` and `Clear`, so
  a code stops working in the same locked step that ends its session (AC-04-36).
  `RaffleSessionSnapshot` carries `JoinCode` to the host tabs.
- **A2 Codes come from the cryptographic generator** (PR-SEC-12, CAP-03-BR-15). A static `JoinCodes`
  in Core has `NewCode()` (`RandomNumberGenerator.GetInt32(1_000_000)` as six digits), `Prepare(typed)`
  (CAP-04-CALC-02: drops `char.IsWhiteSpace` and dash-punctuation characters; null when not valid) and `Display(code)` ("482 913"). `NewUniqueCodeLocked` redraws
  while a live session has the code, like `NewUniqueIdLocked`, which leaves every unused code equally
  likely. So a redraw loop can never hold the store's lock for long, creating with 500,000 or more
  codes in use throws (PR-ARCH-05: not an expected state; memory runs out long before). The service
  takes codes through an internal `Func<string>` that defaults to `JoinCodes.NewCode`, so a test can
  force a collision without touching `IDrawRandom`, which is for draws only.
- **A3 One service call decides everything** (PR-ARCH-02, PR-ARCH-04, PR-ARCH-05).
  `RaffleSessionService.JoinByCode(string? typed, string connectionKey)` returns a `JoinByCodeResult` with
  `Found` and the session id, `Invalid` (WARN-07), `NotFound` (WARN-08) or `Waiting` (WARN-09). Order: prepare; under
  the lock, check the wait; look up; count a wrong code. It reads and counts in one locked step, so a
  burst of parallel guesses can't slip past 30. No activity event (CAP-04-DEC-21).
- **A4 Wrong codes are counted in the store, under the same lock** (CAP-04-BR-16). `WrongCodeCounter` is
  a small class the store owns: per connection key, the times of its recent wrong codes (at most
  CAP-04-CFG-03 of them) and when its wait ends. Times are `TimeProvider.GetTimestamp` values
  (PR-DATA-07). A wrong code exactly one window old no longer counts. The 30th starts the wait and is
  itself answered with WARN-08; when the wait ends the entry is dropped, so the count starts from
  zero. The existing 15-second expiry sweep (`SessionExpiryService.cs`, `ExpireAbsentSessions`,
  `RaffleSessionService.cs:367`) also drops every out-of-date entry, so an address is gone within 15
  seconds of when it stops mattering, even if nobody types another code (PR-SEC-12). `Clear` empties it, so
  `/api/test/reset-sessions` does too (PR-TEST-14).
- **A5 Whose connection it is** (PR-SEC-11, PR-SEC-09). A scoped `ClientConnection` in the UI project takes
  `HttpContext.Connection.RemoteIpAddress` from the page request and carries it into the circuit the way
  `HostBrowser` carries its credential (`[PersistentState]`, `RegisterPersistentService`, protected by Data
  Protection), so a browser can't edit it. In production the address is the one the ingress saw:
  `ASPNETCORE_FORWARDEDHEADERS_ENABLED` (`infra/main.bicep:169`) reads one hop of `X-Forwarded-For`, the
  entry the ingress added, so a made-up header changes nothing. The key comes from a pure
  `ConnectionKey.For(IPAddress?)` in Core: IPv4 as is, IPv4-mapped IPv6 as its IPv4, other IPv6 cut to its first 64
  bits (one home or phone holds a whole /64, so a script could otherwise change address for every
  guess), and one shared key, `unknown`, when there is no address. `ClientConnection` carries that
  finished key as text, never the raw address, so a request with no address still has a key. The key is
  never logged. Only a circuit that was never given a key reloads the page, as a missing host credential does.
- **A6 The code box submits like the entry form** (PR-ARCH-07, PR-UI-03, CAP-04-BR-17). A new
  `JoinCodeForm.razor` on the home page uses the `joinsubmit` event, `data-join-form` and `data-join-name`
  (`PickAName.UI.lib.module.js:9-28`), so what the browser has in the field is what gets sent, even
  after a dropped connection. `data-offline-inline` keeps the reconnect dialog closed
  (`ReconnectModal.razor.js:23`) and the existing `offline-note` shows CAP-04-WARN-06 beside **Join**. The
  CSS that dims the button while offline (`app.css:587`) covers this one too. The handler is one
  synchronous call, so a double press can't run twice at once. Editing the field clears the refusal, and
  each submit gives the refusal element a new `@key`, so the same words twice are shown and announced twice.
- **A7 No typing before the page is ready** (PR-UI-04). The home page is prerendered, and Blazor
  replaces the prerendered field when the circuit starts, which would lose anything typed. The field
  and **Join** are disabled until `RendererInfo.IsInteractive`.
- **A8 Then the join link does the rest** (PR-ARCH-07, CAP-04-BR-15). On `Found` the page goes to
  `/join/{id}` inside the app, as creating a session does (`CreateSession.razor:119`). `Join.razor` already
  sorts host, entered phone and new phone, and shows CAP-03-WARN-04 if the session ended in between.
  The code never appears in an address.
- **A9 Copy link runs in the browser** (CAP-03-BR-17). Safari allows a clipboard write only inside the
  press itself, so a round trip to the server is too late. A click listener in
  `PickAName.UI.lib.module.js` on `[data-copy-link]` writes the attribute's value with
  `navigator.clipboard.writeText`, then sets `data-copy-state` on the control's wrapper to `copied` (cleared
  after 4 seconds) or `failed`, which stays until the host presses its Close button or Escape. A missing
  clipboard counts as failed. "Link copied." goes into a `role="status"` element that is always in the page
  and empty until then, so a screen reader announces it, as the winner overlay does
  (`HostScreen.razor:24-28`); the listener writes that text and CSS shows the failed message. WARN-07's link is a read-only text field, already
  selected. Both messages sit over the layout, opening upward from the instructions and held inside the
  rail, so the enlarged view never grows and its clipped overflow (`app.css:268-273`) can't cut them off. Blazor doesn't
  render `data-copy-state`, so a name arriving doesn't clear it.
- **A10 One component for the join instructions** (PR-ARCH-07, CAP-03-BR-16). `JoinInstructions.razor`
  holds "Go to picka.name and enter", the code, **Copy link** and its two messages, and replaces the
  link in both views (`HostScreen.razor:54`, `:83`). The address is `App:BaseUrl` without its scheme and a leading
  "www.", from a small pure helper in Core; locally that is `localhost:<port>`.
- **A11 Room for the code in the enlarged view** (CAP-03-BR-14, BR-16, DEC-20). The rail's grid
  (`app.css:298-303`) becomes name, heading, QR cell, instructions, footer, each
  with its own fixed `grid-row`. The name is optional (CAP-03-BR-01), and with rows filled in order an
  unnamed session's QR cell lands in an `auto` row and collapses (review round 1, M1). The instructions move out of
  the QR cell, so the cell holds only the image, sized to the smaller of its width and height, and a
  line that wraps can't push the image off screen. By hand at 1280×900: 852px of rail less 36px of
  padding, 30 for the name, 24 for the heading, 50 for the instructions, 66 for the footer with the
  empty-state line, and 32 of gaps leaves about 614px, and the rail's width allows 609px, against the 600px BR-14
  requires. It is tight, and tighter on wide screens 900px high, where the name's text is
  bigger: review round 1 measured 609px at 1280×900 and 605px at 1920×900, with a line height of 1.05 on
  the code, so that line height is part of the design. The E2E test runs at both sizes, before anyone
  joins, when the empty-state line takes its room. The code is `clamp(1.75rem, 3.7vw, 3.25rem)`
  in the display font and the entrant number in this view drops from 2.75rem to 2rem, which makes the
  code the largest text. On a phone the image's width becomes the smaller of the rail and the height left,
  never under the standard view's.

## Phases

### Phase 1 — Join with a code

Before building this phase, run a single clean-context review of this phase alone against the
code as it stands then (Phase 7 reviewer prompt). Done: review round 2 (2026-12-24) read this phase against
`be140a2`, and only docs have changed since.

Needs: nothing.

- [x] `src/PickAName.Core/Sessions/JoinCodes.cs`: `NewCode`, `Prepare`, `Display` — CAP-03-BR-15, BR-16, CAP-04-CALC-02, A2
- [x] `src/PickAName.Core/Sessions/ConnectionKey.cs` — CAP-04-BR-16, A5
- [x] `src/PickAName.Core/Sessions/WrongCodeCounter.cs`, owned by the store — CAP-04-BR-16, A4
- [x] `RaffleSessionStore.cs`: the join-code index in `Add` (`:38`), `Remove` (`:67`) and `Clear` (`:124`), and a lookup by code — CAP-03-BR-15, A1
- [x] `RaffleSession.cs`: `JoinCode` beside `JoinLink` (`:32`), in `ToSnapshot` (`:138`) and the snapshot record (`:248`) — A1
- [x] `RaffleSessionService.cs`: `NewUniqueCodeLocked` beside `NewUniqueIdLocked` (`:526`), used in `Create` (`:91`) — CAP-03-UC-01 step 5, A2
- [x] `RaffleSessionService.JoinCode.cs` (partial): `JoinByCode` — CAP-04-UC-04 step 3, BR-14 to BR-16, A3
- [x] `SessionResults.cs`: `JoinByCodeResult` and its outcomes; CAP-04-WARN-07 to WARN-09 in `EntryMessages` (`:17`), WARN-09 with the configured time through `RemovalDelayText` — CAP-04-UC-04 3.exc.1 to 3.exc.3
- [x] `RaffleSessionOptions.cs` (`:45`) and `appsettings.json` (`:16`): `MaxWrongCodes` 30 (5 to 1,000) and `WrongCodeWindowSeconds` 60 (10 to 3,600) — CAP-04-CFG-03, CFG-04
- [x] `AppOptions.cs`: the address people type, from `BaseUrl` — CAP-03-BR-16, A10
- [x] `src/PickAName.UI/Security/ClientConnection.cs`, registered in `Program.cs` (`:33`, `:40`) — A5
- [x] `Components/Sessions/JoinCodeForm.razor`: number pad (`inputmode="numeric"`), a real label, no length limit so a pasted "482 913" fits, refusals under the field with `role="alert"`, WARN-06 beside **Join** — CAP-04-UC-04, A6, A7, PR-UI-12
- [x] `Home.razor`: the form under the opening line (`:17`) and above **Let's Get Started** (`:32`); below CAP-03-WARN-03 for a hosting browser (`:22`); CAP-03-WARN-04 stays directly above **Let's Get Started** — CAP-04-DEC-20
- [x] `Home.razor:38-42`: the "how it works" lines mention the code (static words, PR-PROD-13)
- [x] `Components/Sessions/JoinInstructions.razor`, used in both views of `HostScreen.razor` (`:54`, `:83`) in place of the link; the empty-state line (`:60`, `:93`) becomes "No one has joined yet. Scan the QR code or type the code to enter." — CAP-03-BR-16, A10
- [x] `PickAName.UI.lib.module.js`: the copy listener; its comments and `JoinSubmitEventArgs`' say the event now serves both forms — CAP-03-BR-17, A6, A9
- [x] `wwwroot/app.css`: instructions, copy messages, the enlarged grid and phone sizing (`:298-345`, `:450-476`), the home form, the offline rule (`:587`); the unused `.join-link` rules go (`:170-178`) — CAP-03-BR-14, A11, PR-UI-01
- [x] `infra/main.bicep:52`: the `webAllowedIpRanges` comment says that putting Cloudflare in front would make the wrong-code limit see Cloudflare's addresses, so the forwarded-header setup must change with it — A5
- [x] Docs: `docs/dev/e2e-tests.md` (the reset also clears wrong-code counts) and `infra/SETUP.md:57` (the wrong-code limit depends on `ASPNETCORE_FORWARDEDHEADERS_ENABLED` too)
- [x] Test data reset: `/api/test/reset-sessions` (`TestEndpoints.cs:21`) reaches `Clear`, which now also empties the code index and the wrong-code counts
- [x] Existing tests: `RaffleSessionConcurrencyTests`' `Snapshot` helper passes a code; `HostScreenPage.JoinLinkTextAsync` (`:63`) reads the link from `data-copy-link`, and `HostSessionTests` and `QrViewTests` check the code where they checked the visible link; `QrViewTests.NoOneYet` has the new line
- [x] `SessionFixture` takes the two new options and a code source; `HomePage` and `HostScreenPage` page objects get the form, the code, **Copy link** and its messages
- [x] Spec status: CAP-03 and CAP-04 back to Implemented, overview rows, once shipped

**Unit tests** (expected values from the spec or hand arithmetic, never from running the code):
- [x] `JoinCodesTests.AC_04_32_33_34_PreparingACode` — AC-04-32, AC-04-33, AC-04-34 (every CALC-02 example, a non-breaking space, an en dash, empty, null, a non-Latin digit)
- [x] `JoinCodesTests.AC_03_37_CodesShowAsTwoGroupsOfThree` — AC-03-37 ("004271" is "004 271")
- [x] `JoinCodesTests.AC_03_36_NewCodesAreSixDigits` — AC-03-36
- [x] `JoinByCodeTests.AC_03_36_ATakenCodeIsDrawnAgain` — AC-03-36 (scripted source gives the same code twice, then another)
- [x] `JoinByCodeTests.AC_04_32_ARightCodeFindsItsSession` — AC-04-32, with two live sessions
- [x] `JoinByCodeTests.AC_04_35_36_UnknownAndEndedCodesGetTheSameAnswer` — AC-04-35, AC-04-36, for a session ended, replaced and expired
- [x] `JoinByCodeTests.AC_04_34_AnInvalidCodeIsNotCounted` — AC-04-34 (100 invalid, then 29 wrong, then a right one works)
- [x] `JoinByCodeTests.AC_04_38_TheThirtiethWrongCodeStartsTheWait` — AC-04-38
- [x] `JoinByCodeTests.AC_04_39_TheWaitEndsAfterAMinuteAndTriesDontLengthenIt` — AC-04-39 (refused at 59 seconds, works at 60, then 29 more wrong codes are allowed)
- [x] `JoinByCodeTests.AC_04_40_OtherConnectionsAreNotAffected` — AC-04-40
- [x] `JoinByCodeTests.AC_04_41_FiveHundredRightCodesInAMinuteAllWork` — AC-04-41
- [x] `JoinByCodeTests.AC_04_42_WrongCodesSpreadOverTwoMinutesNeverWait` — AC-04-42
- [x] `JoinByCodeTests.ParallelGuessesCannotPassTheLimit` — BR-16, A3 (200 at once: exactly 30 get WARN-08)
- [x] `JoinByCodeTests.TheSweepDropsOldCountsWithNoFurtherCodes` — A4 (and keeps a connection that is still waiting)
- [x] `JoinByCodeTests.AC_04_45_NoCodeRecordsAnEvent` — AC-04-45
- [x] `JoinByCodeTests.TheWaitMessageNamesTheConfiguredTime` — CAP-04-CFG-04
- [x] `JoinByCodeTests.ResetClearsAWaitingConnection` — A4, PR-TEST-14
- [x] `SessionFixture.StoreCounts` (`SessionFixture.cs:161`) also reports the join-code index, and `RaffleSessionServiceTests`' AC_03_21 expects it empty — CAP-03-BR-15
- [x] `ConnectionKeyTests`: IPv4, mapped IPv4, two addresses in one /64, two in different ones, none — A5
- [x] `AppOptionsTests`: "https://www.picka.name" gives "picka.name"; a port is kept; "www" inside a name stays — CAP-03-BR-16
- [x] `RaffleSessionOptionsTests`: both ranges and defaults — CAP-04-CFG-03, CFG-04
- [x] `Web/ClientConnectionTests`: behind one proxy hop, the address added last in `X-Forwarded-For` is the one used and a made-up earlier entry is ignored — A5

**Integration tests:**
- [x] None: nothing is stored and nothing needs Docker (in-process web host tests run with the unit tests).

**End-to-end tests** (`JoinCodeTests` in `tests/PickAName.E2ETests/Tests/`, unless named):
- [x] `AC_04_32_TypingTheCodeLeadsToTheEntryForm` — AC-04-32, through to the name on the host's list; the address is the join link and never holds the code
- [x] `AC_04_34_35_RefusalsShowUnderTheFieldAndKeepWhatWasTyped` — AC-04-34, AC-04-35
- [x] `AC_04_37_EachBrowserGetsWhatItsJoinLinkWouldShow` — AC-04-37 (entered phone, host, another session's host)
- [x] `AC_04_38_40_TooManyWrongCodesWaitButTheLinkStillWorks` — AC-04-38, AC-04-40 (30 wrong codes typed, then the right one refused, then the link opens the form)
- [x] `AC_04_43_JoinWithTheConnectionDownShowsWarn06` — AC-04-43
- [x] `AC_04_44_TheCodeBoxComesFirst` — AC-04-44 at 375×667, and under WARN-03 for a hosting browser
- [x] `AC_03_37_38_BothViewsAndEveryTabShowTheCode` — AC-03-37, AC-03-38
- [x] `AC_03_39_CopyLinkCopiesTheJoinLink` and `AC_03_40_ARefusedCopyShowsTheLinkUntilClosed` — AC-03-39, AC-03-40 (fully in view at 1440×900 and 375×667)
- [x] `QrViewTests.AC_03_28` measured before anyone joins, at 1280×900, 1440×900 and 1920×900, each with a named and an unnamed session; and `AC_03_30` with the instructions and **Copy link** in view — AC-03-28, AC-03-30, A11
- [x] `HostSessionTests.HomeCreateFormAndHostScreenFitEveryWidth` covers the new controls — NF-ACC-01

**Users see:** a code box at the top of the home page, and on the host screen a 6-digit code and
**Copy link** in place of the long link. Shipping ends any live session, as every deploy does
(CAP-03-DEC-09), so check that none is live first. **Verify in production:** `verify-revision`; create a
session, type its code on a phone, enter, and see the name on the host screen. Then type one wrong code
and press **Join** 30 times within a minute (the field keeps its value) until CAP-04-WARN-09 shows, and
right away, inside the one-minute wait, join with the right code from a phone on mobile data.
That last check matters most: if the app saw the ingress's address instead of each visitor's, one
person's wrong codes would make everyone wait. If it fails, set `RaffleSessions__MaxWrongCodes` to 1000
on the container app (its highest value) and write the change back to `infra/main.bicep` (PR-OPS-11) while
the address is fixed; that starts a new revision, which ends live sessions, so check that none is live. If codes don't work at all, roll back with `infra/RUNBOOK-ROLLBACK.md`.

## Risks

| Risk | Mitigation |
|---|---|
| The app sees one shared address for every visitor, so one guesser blocks everyone | A5 reads the hop the ingress adds; the two-network production check above; the QR code and link never depend on it |
| Someone guessing on the venue's Wi-Fi makes others there wait | Accepted (CAP-04-DEC-19); the message points to the QR code |
| A script uses many networks to find live codes | Accepted: it can only add names, and only up to 500 a session. Revisit if it happens (CAP-04-DEC-18) |
| The code pushes the QR code under twice its standard size at 1280×900 | A11's sizes, checked by E2E at exactly that size |

## Spec corrections

### Planning (2026-12-24, overview v1.7.0)

- CAP-04 UI table, joining row: the field and **Join** can't be used until the page is ready (A7).

### Round 1 (2026-12-24, overview v1.7.1)

- CAP-04 WrongCodeCount.connection: an IPv6 connection is the network part of its address (A5).
- CAP-04-DEC-18's alternatives and decision separated; CAP-03 and CAP-04 link this plan.
- Plan: fixed grid rows (M1), the sweep clears old counts (A4), the key is carried as text (A5), layout sizes and tests (A11), the fallback if the two-network check fails.

### Round 2 (2026-12-24, overview v1.7.2)

- CAP-04-CALC-02 names non-breaking spaces and dashes; CAP-04 UI table: a refusal clears on edit and shows again on a repeat.
- CAP-03-UC-06 2.exc.1 and AC-03-40: CAP-03-WARN-07 stays until closed, fully on screen.
- Plan: copy messages (A9), repeated refusals (A6), leak and reset tests, the production check's steps, two docs added to the checklist.

## Code map

| Area | Files |
|---|---|
| Session engine | `src/PickAName.Core/Sessions/RaffleSessionStore.cs:38`, `RaffleSession.cs:32`, `RaffleSessionService.cs:54`, `:526` |
| Messages and options | `src/PickAName.Core/Sessions/SessionResults.cs:17`, `RaffleSessionOptions.cs:9`, `src/PickAName.UI/appsettings.json:9` |
| Home page | `src/PickAName.UI/Components/Pages/Home.razor:17` |
| Host screen | `src/PickAName.UI/Components/Sessions/HostScreen.razor:52`, `:80` |
| The pattern for the form | `src/PickAName.UI/Components/Sessions/EntrantView.razor:44`, `JoinSubmitEventArgs.cs`, `wwwroot/PickAName.UI.lib.module.js:9` |
| The pattern for carrying a value into the circuit | `src/PickAName.UI/Security/HostBrowser.cs`, `Program.cs:33` |
| Styles | `src/PickAName.UI/wwwroot/app.css:152`, `:259`, `:450` |
| Tests | `tests/PickAName.Tests/TestHelpers/SessionFixture.cs`, `tests/PickAName.E2ETests/PageObjects/HomePage.cs`, `HostScreenPage.cs:16` |

## External references

- None.
