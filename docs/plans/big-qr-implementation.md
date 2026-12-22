# Implementation Plan — CAP-03 Enlarged QR View

> **Status: Done** (2026-12-22).
>
> - **Phase 1**: 625abc2, 2026-12-22, verified in production (revision 0000007; 25-phone load test with --draw passed)
>
> **History:** Plan written 2026-12-22. Round 1 (2026-12-22, overview v1.6.1): 0 critical, 3 major, 1 stakeholder (plus a stakeholder note), 7 minor, 0 dropped. Settled QR sizing (CAP-03-DEC-20, DEC-21), the fixture change for existing draw tests, and where the layout class lives. Round 2 (2026-12-22, overview v1.6.2): 0 critical, 2 major, 1 stakeholder (answered by the stakeholder's DEC-21 note), 5 minor, 0 dropped. Settled the enlarged rail's layout (a grid with a container-sized QR cell), keyed list rendering and a load-test probe on the list, and the QR floor.
>
> **Verdict:** Pending review.
>
> Read [CAP-03](../specs/03-cap-host-raffle-session.md) first: CAP-03-UC-05, BR-13, BR-14, AC-03-28 to
> AC-03-35, DEC-15 to DEC-21, and its amendments to CAP-04 (BR-11) and CAP-05 (BR-07).

## The short version

Hosts zoom the browser so people can scan the QR code from across the room, then zoom back out to
draw. This makes that a feature. A new session opens in an **enlarged QR view**: the paper column
widens and holds a QR code at least twice its standard width with the join link under it, and the
sky beside it shows the entrant count and the names as a list, newest at the top, so each person
sees their name arrive. **Shrink QR code** returns to today's screen (QR panel over the starfield,
Show Winner); **Enlarge QR code** goes back for late arrivals.

The view belongs to the session, not the tab: it is one more field on the session, published in the
snapshot every host tab already receives, so every tab follows a switch within the existing 2-second
path (CAP-03-BR-09). The draw engine refuses a draw while the view is enlarged, so the rule holds even
if a stale tab still shows the button.

One phase. It changes what a host sees right after creating a session, so existing E2E draw tests and
the load test shrink the view before drawing.

### Phases

| Phase | What it covers | Ships alone | Users see a change | Status |
|---|---|---|---|---|
| 1 | Session view state, Enlarge/Shrink, the enlarged layout with the name list, draw refused while enlarged (CAP-03-UC-05, BR-13, BR-14) | Yes | Yes | Done, verified in production |

### Waiting on

| Item | From | Blocks |
|---|---|---|
| Nothing | — | — |

## Before any code

None.

## Architecture calls

- **A1 The view is session state, in the snapshot** (PR-ARCH-01, CAP-03-DEC-17). `RaffleSession`
  gains `QrEnlarged` (true at creation), `RaffleSessionSnapshot` gains `QrEnlarged`. Every host tab
  renders from the snapshot it already gets, so open, refresh and reconnect show the current view
  (AC-03-32) with no new channel. The switch bumps `Version` like any other change, so the
  `SnapshotSequencer` drops stale ones.
- **A2 One service method, host-only, idempotent** (PR-SEC-01, CAP-03-BR-03). `RaffleSessionService.SetQrEnlarged(sessionId,
  credential, enlarged)` in `RaffleSessionService.cs`, under `_store.Gate` like `End`
  (`RaffleSessionService.cs:167`): unknown or ended session → `SessionNotFound`; not the host →
  `NotTheHost`; `enlarged` while `DrawState == Revealing` → `RevealInProgress` (UC-05 5.alt.1);
  already in that view → success with no version bump. No activity event (CAP-03-DEC-19).
- **A3 The engine refuses a draw while enlarged** (PR-ARCH-04 defense in depth, CAP-03-BR-14).
  `CanDraw` (`RaffleSession.cs:117`) also requires `!QrEnlarged`, and `Draw`
  (`RaffleSessionService.Draw.cs:44`) refuses with a new `DrawOutcome.QrEnlarged`
  (`SessionResults.cs:173`) before picking anything. The lockout timer is untouched.
- **A4 The name list is newest first and clipped by layout** (CAP-03-BR-14, AC-03-30). The snapshot's
  entrants are in join order (`Entrant.Sequence`, `RaffleSession.cs:175`); the view renders them
  reversed. The list flows into columns inside a box of fixed height with `overflow: hidden`, so the
  oldest are cut off at the end and nothing scrolls. Names are Razor text (CAP-04-BR-12, PR-SEC-08).
  At 500 names the DOM is 500 short elements, rendered only while enlarged.
- **A5 One component, two layouts, switched from the body** (PR-UI-01, PR-UI-03). The host screen
  div (`data-testid="host-screen"`, inside the rail at `HostScreen.razor:28`) gets `host-enlarged`
  or `host-standard`. The sky (line 17) and the overlay (line 25) come before the rail, so a class on
  the rail can't reach them; the layout switches with `body:has(.host-enlarged)`, the pattern
  `app.css:266` already uses, which sets `--pan-rail` and hides `.sky` and the overlay. The canvas
  stays in the markup (its loop keeps receiving names, CAP-03 plan A7) and only hides. The overlay
  element stays in the page and is hidden with CSS, so its live region still announces the next winner
  (CAP-05 pre-build review m6); the draw controls and CAP-05-WARN-01 aren't rendered while enlarged and
  come back from the snapshot on shrinking (AC-03-33).
  **The enlarged rail (CAP-03-BR-14, DEC-20, DEC-21)** is a full-height grid, `grid-template-rows:
  auto auto 1fr auto`, with no page scroll: (1) the session name on one line
  (`white-space: nowrap; text-overflow: ellipsis`, the full name in `title`), (2) a smaller "Scan QR code
  to join." heading, (3) the QR cell, `container-type: size`, holding the image at `width: 100cqmin`
  with `min-width: min(300px, 100%)` so it is never smaller than the standard code, and the join link
  under it, (4) one row with the count, **Shrink QR code** and **End session**. Spacing is tighter than
  the standard view's. At 1440×900 with a one-line name the QR cell is about 640px high and the rail
  about 50vw wide, so the code is past 600px (twice 300px). The rail's width is `clamp(360px, 52vw,
  100vw - 220px)`, so the sky keeps at least a narrow column; when even that doesn't fit (below 760px)
  the list goes under the rail and shows the names that fit, possibly none. `image-rendering: pixelated` on `.qr-image` keeps the 10-pixel modules sharp when scaled
  (`JoinLinkQrCode.cs:13`).
  **The list** renders entrants with `@key="entrant.EntrantId"`, so a join inserts one element instead
  of rewriting 500 (round 2, M2). It is its own element after the rail, `entrant-list`, positioned over the sky with
  `left: var(--pan-rail)`, not inside the `aria-hidden` sky, so screen readers reach it. White
  text, the newest name full brightness, the rest the quiet color (gold stays the drawing color).
  Below 760px the QR code fills the width and the list follows under it, clipped to the screen.
- **A6 Buttons** (CAP-03-DEC-19, PR-UI-03). **Shrink QR code** (`data-testid="shrink-qr"`) in the
  enlarged view's controls next to **End session**; **Enlarge QR code** (`data-testid="enlarge-qr"`)
  under the QR panel in the standard view, disabled while `Draw.State` is Revealing. A press while the
  connection is down never reaches the server, and the reconnect modal shows CAP-03-WARN-05
  (AC-03-34), as Show Winner does today (`HostScreen.razor` ShowWinner summary). With no host
  credential the buttons reload the page, as Show Winner and End session do (`HostScreen.razor:300`,
  `:365`); a refusal (NotTheHost, RevealInProgress from a stale tab, SessionNotFound) is logged at
  Information with no message, and the tab follows the next snapshot.
- **A7 The load test watches the list** (round 2, M2). The arrival probe
  (`tools/load/PickAName.LoadTest/Program.cs:251-260`) reads `window.starfield.currentNames()`, the
  hidden canvas. While enlarged it reads the `entrant-list` DOM instead, so the timing covers what the
  room sees. The 500-phone run with `--draw` against www.picka.name is part of this phase's production
  check.

## Phases

### Phase 1 — Enlarged QR view

Before building this phase, run a single clean-context review of this phase alone against the
code as it stands then (Phase 7 reviewer prompt).

Needs: nothing.

- [x] `RaffleSession.QrEnlarged` (default true) and `RaffleSessionSnapshot.QrEnlarged`; `ToSnapshot` copies it (`src/PickAName.Core/Sessions/RaffleSession.cs:130`, `:239`) — CAP-03-BR-13, A1
- [x] `CanDraw` requires `!QrEnlarged` (`RaffleSession.cs:117`); `Draw` refuses with `DrawOutcome.QrEnlarged` (`RaffleSessionService.Draw.cs:44`, `SessionResults.cs:173`) — CAP-03-BR-14, A3
- [x] `SetQrEnlarged` with `QrViewResult`/`QrViewOutcome` in `SessionResults.cs` — CAP-03-UC-05, A2
- [x] `HostScreen.razor`: view class on the `host-screen` div (line 39), Shrink/Enlarge buttons, the name list, draw controls and overlay only in the standard view (lines 21–70) — CAP-03-BR-14, A5, A6
- [x] `wwwroot/app.css`: the enlarged rail grid and QR cell (A5), `image-rendering: pixelated` on `.qr-image` (`app.css:160`), `.entrant-list` columns clipped, phone layout; the white app-bar rule (`app.css:266`) gets `:not(:has(.host-enlarged))` — AC-03-28, AC-03-30, PR-UI-01
- [x] Spec traceability: CAP-03 status back to Implemented, overview row, once shipped
- [x] Existing unit and web-host draw tests (round 1, M1): `SessionFixture` (`tests/PickAName.Tests/TestHelpers/SessionFixture.cs:63`) gets `Shrink(sessionId)`; `DrawServiceTests`, `DrawConcurrencyTests`, `EntrantPresenceTests`, `LockoutTests`, `RevealTests`, `SessionActivityTests`, `WinnerRemovalTests` call it after creating, and `Web/DrawTestEndpointsTests.cs:44`, `Web/SessionTestEndpointsTests.cs:227` shrink before drawing. Shrinking is never the fixture's default, so a BR-13 regression still shows
- [x] `/api/test/sessions/{id}` (`TestEndpoints.cs:43`) returns `qrEnlarged`, for AC-03-34's server check; `Web/SessionTestEndpointsTests.cs:72-80` expects it
- [x] Other existing tests: `RaffleSessionConcurrencyTests.cs:150-152` builds a snapshot positionally (add the argument); `SessionTestEndpointsTests.cs:230` also draws and shrinks first; `ShowWinnerButtonTests` gets a `DrawOutcome.QrEnlarged` row and the `ShowWinnerButtonState` doc comment names it
- [x] `HostScreenPage.EntrantList` is a page-level locator (the list is outside the rail)
- [x] Test data reset: nothing new (the field lives on the session, which `/api/test/reset-sessions` discards, `TestEndpoints.cs:21`)
- [x] E2E page object `HostScreenPage`: `ShrinkQr`, `EnlargeQr`, `EntrantList` locators and `ShrinkQrAsync()`; draw tests (`DrawWinnersTests.cs`) and every test that presses Show Winner shrink first
- [x] Load test `tools/load/PickAName.LoadTest/Program.cs`: the arrival probe reads the list while enlarged (A7, lines 251–260); press **Shrink QR code** before drawing (line 275)

**Unit tests** (expected values from the spec or hand arithmetic, never from running the code):
- [x] `QrViewTests.AC_03_28_ANewSessionStartsEnlargedAndCannotDraw` — AC-03-28, BR-13, BR-14
- [x] `QrViewTests.AC_03_31_ShrinkPublishesOneNewSnapshotToEveryHostTab` — AC-03-31
- [x] `QrViewTests.AC_03_31_ShrinkThenEnlargeRoundTrips` — AC-03-31
- [x] `QrViewTests.AC_03_32_ANewSubscriberGetsTheCurrentView` — AC-03-32
- [x] `QrViewTests.AC_03_33_EnlargeIsRefusedDuringAReveal` — AC-03-33, UC-05 5.alt.1
- [x] `QrViewTests.AC_03_33_TheShownWinnerSurvivesEnlargeAndShrink` — AC-03-33
- [x] `QrViewTests.OnlyTheHostCanSwitch` and `AnEndedSessionRefusesASwitch` — BR-03
- [x] `QrViewTests.ASwitchToTheCurrentViewChangesNothing` — A2
- [x] `QrViewTests.AC_03_35_ASwitchSendsNothingToEntrants` — AC-03-35
- [x] `DrawServiceTests.DrawIsRefusedWhileEnlarged` — BR-14, A3
- [x] `QrViewTests.ASwitchEmitsNoActivityEvent` — DEC-19

**Integration tests:**
- [x] None: nothing is stored and nothing needs Docker (in-process web host tests run with the unit tests).

**End-to-end tests** (`QrViewTests` in `tests/PickAName.E2ETests/Tests/`):
- [x] `AC_03_28_ANewSessionOpensEnlarged` — AC-03-28 (at 1440×900, QR width at least twice the standard view's, measured in the same tab after shrinking)
- [x] `AC_03_29_NamesListNewestFirstWithinTwoSeconds` — AC-03-29 (removal through the keep-off session and the test clock, as AC-04-20 does)
- [x] `AC_03_30_EverythingFitsWithFiveHundredNames` — AC-03-30 at 1366×768, 1024×768 and 375×667, with a 60-character name (entrants seeded through the test endpoint): no page scroll, Shrink and End in view
- [x] `EnterRaffleTests.AC_04_29` also checks the enlarged view's list shows the name literally — AC-04-29
- [x] `AC_03_31_EveryHostTabFollowsShrinkAndEnlarge` — AC-03-31
- [x] `AC_03_32_RefreshKeepsTheView` — AC-03-32
- [x] `AC_03_33_EnlargeWaitsForTheRevealAndTheOverlayReturns` — AC-03-33
- [x] `AC_03_34_ShrinkWithTheConnectionDownShowsWarn05` — AC-03-34 (and `TestApi` shows the session still enlarged)
- [x] `AC_03_35_ThePhoneDoesNotChange` — AC-03-35
- [x] `HostSessionTests.HomeCreateFormAndHostScreenFitEveryWidth` covers both views

**Users see:** a new session opens with a big QR code and a growing list of names; Shrink QR code
brings back today's screen. **Verify in production:** `verify-revision`; the load test with 500
phones and `--draw` against https://www.picka.name (A7); create a session, enter from a phone, see the
name in the list, shrink, draw, enlarge, end.

## Risks

| Risk | Mitigation |
|---|---|
| A host misses the Shrink button and thinks the draw is gone | The button sits beside End session in the paper column in the same style as other controls; the stakeholder rehearsal checks it |
| A projector at an odd resolution clips the QR code | The QR code is sized from width and height (A5); AC_03_30 runs at three sizes and the HostScreen width test covers 360 to 1920 |

## Spec corrections

### Planning (2026-12-22, overview v1.6.0)

- None beyond the interview's changes.

### Round 2 (2026-12-22, overview v1.6.2)

- CAP-03-BR-14 rewritten: session name on one line, QR never smaller than the standard one, list may drop to none on small screens (follows the stakeholder's DEC-21 note); its broken sentence fixed.
- CAP-05-BR-06 refuses a draw while enlarged, traced to AC-03-28; CAP-03 Amendments row says so.
- AC-03-28 checks the refused draw; AC-03-30 checks the one-line name and the QR floor; UC-05 3.exc.1 covers both buttons; RaffleSession example shows qrEnlarged.
- Plan: A5 gives the enlarged rail's grid and QR sizing; keyed list rendering and A7 (load test probe, 500-phone production run); refusal and missing-credential handling; the existing tests that break; the app-bar color rule.

### Round 1 (2026-12-22, overview v1.6.1)

- CAP-03-DEC-20 (stakeholder): the QR code is as large as fits with everything on one screen; twice the standard size required only at 1280×900 and up. BR-14, AC-03-28 and AC-03-30 reworded.
- CAP-03-DEC-21 (stakeholder): the name list shrinks before the QR code does.
- CAP-05-BR-05 and CAP-05-UC-01's precondition name the standard view; CAP-04-BR-12 and AC-04-29 include the list.
- CAP-03 Amendments section moved before Key Decisions (template order); the split Key Decisions table joined; UI row's sort and pagination name the list; CAP-04 and CAP-05 overview rows marked amended.
- Plan: existing draw tests shrink through the fixture (M1); the layout class switches from `body:has()` and the list lives outside the aria-hidden sky (M3); the overlay is hidden, not removed; QR image pixelated; test endpoint returns qrEnlarged.

## Code map

| Area | Files |
|---|---|
| Session state | `src/PickAName.Core/Sessions/RaffleSession.cs:117`, `:130`, `:239` |
| Switch and draw refusal | `src/PickAName.Core/Sessions/RaffleSessionService.cs:167` (End, the pattern), `RaffleSessionService.Draw.cs:44`, `SessionResults.cs:173` |
| Host screen | `src/PickAName.UI/Components/Sessions/HostScreen.razor:17`, `:28`, `:45`, `:55` |
| Styles | `src/PickAName.UI/wwwroot/app.css:160` |
| Tests | `tests/PickAName.E2ETests/PageObjects/HostScreenPage.cs:25`, `:62`; `tests/PickAName.E2ETests/Tests/DrawWinnersTests.cs` |
| Load test | `tools/load/PickAName.LoadTest/Program.cs:275` |

## External references

- None.
