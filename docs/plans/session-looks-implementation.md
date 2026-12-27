# Implementation Plan — CAP-07 Session Looks

> **Status: Done** (2026-12-26).
>
> - **Phase 1**: Done 2026-12-26, verified in production (6d82d66)
> - **Phase 2**: Done 2026-12-26, verified in production (9b4377f)
>
> **History:** Plan written 2026-12-26.
> Round 1 (2026-12-26, overview v1.9.1): 0 critical, 4 major, 1 stakeholder, 7 minor, 0 dropped. Settled what
> names do during a reveal and around a winner, when confetti falls, and Classic's colors.
>
> Phase 1 pre-build review (2026-12-26): 0 critical, 0 major, 0 stakeholder, 6 minor, 0 dropped. Settled where
> Classic's colors live and which ones move.
>
> Phase 2 pre-build review (2026-12-26): 0 critical, 3 major, 1 stakeholder, 9 minor, 0 dropped. Settled the
> board's geometry, confetti after a dropped connection, and colors per look. The stakeholder question (names
> around the Prize balls winner) was already answered by CAP-07-DEC-11; A5 now makes room for them.
>
> **Verdict:** Recommended stopping after round 1: each finding has a fix inside one phase, and each phase
> gets its own review before it is built.
>
> Read [CAP-07](../specs/07-cap-session-looks.md) first, then its amendments: CAP-03-UC-01 steps 2 and 3,
> CAP-03-IF-01, CAP-03-AE-01; CAP-04-BR-11; CAP-05-BR-07; CAP-06-BR-11. The mockups the stakeholder chose
> from: https://claude.ai/artifact/3SF9jULJXxrJqJxjgFbnKW (private to the stakeholder).

## The short version

The create form gets a row of four looks: **Name stickers**, **Game show**, **Prize balls** and
**Classic**. The host picks one, and the host screen and everyone's phone use it until the session ends.
Classic is exactly what the site looks like today. The home page becomes Name stickers.

Who can enter, who can win and how long a draw takes don't change. The session remembers one more
thing, its look, and every page reads it. The three fun looks share one new piece of browser code that
shows the names, takes turns when there are too many, plays the reveal and drops the confetti. Classic
keeps its own code, untouched.

Nothing is stored and there is nothing to set up. Shipping restarts the site and ends any live session
(CAP-03-BR-10), so both phases ship when no event is running.

### Phases

| Phase | What it covers | Ships alone | Users see a change | Status |
|---|---|---|---|---|
| 1 | The session's look, and every page able to follow it, with every session still Classic (CAP-07-BR-03, BR-04) | Yes | No | Done 2026-12-26, verified in production (6d82d66) |
| 2 | The three fun looks, the picker, the draw in each look, confetti, and the new home page (CAP-07-UC-01) | Yes | Yes | Done 2026-12-26, verified in production (9b4377f) |

The picker must offer all four looks (CAP-07-BR-01), so the looks go out together.

### Waiting on

| Item | From | Blocks |
|---|---|---|
| None | | |

## Before any code

None.

## Architecture calls

- **A1 The look is a field of the session, decided in Core** (PR-ARCH-01, PR-ARCH-02, PR-ARCH-04). A new enum `SessionLook { NameStickers, GameShow, PrizeBalls, Classic }` in `src/PickAName.Core/Sessions/SessionLook.cs`, with NameStickers first so the default value is the default look. `RaffleSession` gets `Look` with no setter, like `KeepDisconnectedEntrants` (`RaffleSession.cs`), which is what makes CAP-07-BR-04 hold. `Create` (`RaffleSessionService.cs:70`) takes the look, and a value outside the enum becomes NameStickers (CAP-07-UC-01 4.exc.1). `RaffleSessionSnapshot` (`RaffleSession.cs:286`) carries it.
- **A2 Pages follow the look through one attribute and CSS variables** (PR-ARCH-07, PR-UI-02). A page puts `data-look="game-show"` on its root element, and `body:has([data-look=…])` sets the variables `app.css` already uses (`--pan-*`) and MudBlazor's `--mud-palette-*` on the body, so components, dialogs and the top bar follow with no second theme object. This is the same pattern as `body:has(.host-enlarged)` today. `starfield.js:44` reads its two colors from the root element, above the body, so that one line changes to read them from `document.body`; otherwise Classic would draw its names in another look's colors. From Phase 2 on every page has the attribute: Name stickers on the home, Error and Not found pages and for an unknown session (CAP-07-BR-03), while Classic's values stay on `:root`. Only a page's root element may carry `data-look`; the picker's options use another attribute, or every look would match at once. Each look has its own error color, focus color and ink for text on `--pan-win`, chosen to pass contrast on its own backgrounds. Three limits keep looks from breaking each other: Classic's values stay on `:root` in Phase 1, so pages with no `data-look` (Error, Not found) don't change; no look sets `--pan-rail`, which `body:has(.host-enlarged)` owns; and a color worked out from another is written out in each look, because one derived on `:root` won't follow the body. One helper, `LookNames`, maps the enum to the attribute, the label and the picture.
- **A3 The join page asks for the look before it asks who is looking** (PR-ARCH-04). `Join.razor` reads it with a new `RaffleSessionService.LookOf(sessionId)`, also while prerendering, so "Connecting…" is already in the right look. The look tells a visitor nothing private.
- **A4 The fun looks share one browser module, and Classic keeps `starfield.js`, but for the line in A2** (PR-ARCH-07). `wwwroot/js/nameboard.js` offers the same calls as the starfield: init, updateNames, startReveal, land, stopReveal, clearWinner, destroy, and the read-only test hooks. `Join.razor` passes the look to `HostScreen.razor`, which needs it before its first snapshot. The host screen renders the canvas or the board, and one field holds the module's name for the calls at `HostScreen.razor:221`, `:344-353`, `:497` and `:560`; `StarfieldCalls` and the replay after a reconnect (`HostScreen.razor:290`) are reused unchanged. Names are page elements filled with `textContent` (PR-SEC-08), not canvas, so each look is CSS over the same markup.
- **A5 Taking turns happens in the browser** (PR-OPS-12, CAP-07-BR-06, BR-07). The board has as many places as fit at the readable size, worked out from the part of it that can be seen: not behind the paper column on a narrow screen (`app.css:701`), nor behind the winner (CAP-07-BR-12). `init` is given CAP-07-CFG-01 from the server. When there are more names than places, a pure function `nextTurn(names, places, shownAt)` replaces the names shown longest ago, a few at a time, at a pace that brings everyone around within CAP-07-CFG-01. New names jump the queue. The function is separate from the drawing code so the pace can be tested alone. Nothing extra goes over the connection.
  - *Places.* Places in a look are all one size, big enough for a 30-character name wrapped at the readable size. On 1280×720 (an 845×720 board) each look has at least 20 places with no winner and at least 12 around one, so 500 names in 60 seconds show for at least 1.4 seconds each.
  - *Winner.* Its display is at most 52% of the visible board's width and 42% of its height, in the middle; the name shrinks and wraps to fit. In Prize balls the glass dome spans the visible board, wider than in the mockup, so the winner ball and the name balls share it.
  - *Measuring.* The board measures again when it, the overlay or **Manage people** changes size, opens or closes (the panel counts as covering), when the QR code shrinks, and when fonts finish loading.
  - *Limits.* A place never changes more than once in 700 ms, whatever the setting (CAP-07-BR-10). With no places, nothing shows and `nextTurn` returns no change.
  - *Test hooks.* `currentNames()` is the names on the board; `allNames()` is everyone.
- **A6 The board never knows the winner early** (PR-ARCH-04, CAP-07-BR-08). The server already leaves the winner's name out until the landing (`RaffleSession.cs`, `DrawViewLocked`). The reveal highlights only names already on the board, chosen at random, no more often than every 400 ms, the starfield's own spacing. The landing shows the overlay, whether or not the name was on the board.
- **A7 The winner overlay keeps its live region and its test id** (PR-UI-12). `HostScreen.razor:28` stays one `role="status"` element that is always in the page. In Classic its text is "🏆 <name> 🏆", unchanged. In the other looks it holds the look's own words and the name. Long names shrink and wrap so they show in full (CAP-07-BR-08).
- **A8 Confetti falls once per landing** (CAP-07-BR-09, BR-10). On the host, `HostScreen.razor` remembers the draw number of the last reveal this tab started. A landing for that draw plays confetti once; any other landing (a tab opened, refreshed or reconnected later) doesn't. `OnConnectionUp` forgets the number before it replays, since the replay lands the same draw again; a reveal still playing sets it again. On the phone, `wwwroot/js/confetti.js` keeps a mark in `localStorage` by session and entry, so a refresh or a new tab doesn't repeat it, and someone removed who enters again and wins gets it. The mark uses the entrant id `EntrantView.razor` already holds (`_entrantId`). Browser calls made while the connection is down are lost, so `EntrantView` asks again on `Circuit.ConnectionUp` while the win shows; the mark, also kept in memory for when storage is blocked, makes repeats harmless. The pieces fall for about 4 seconds and are then gone. In the enlarged view they are hidden with `visibility`, because `display: none` would replay them on shrink. The pieces sit behind the name with `pointer-events: none`, and none are made when the device asks for reduced motion.
- **A9 Existing tests keep running against Classic** (PR-TEST-05). `CreateSessionPage` in the E2E project picks Classic unless a test names a look, so the draw and starfield tests still check the behavior they were written for. New tests cover the other three.
- **A10 One setting** (CAP-07-CFG-01). `RaffleSessionOptions` gets `NamesFullTurnSeconds` (default 60, 20–300), checked at startup like the others.

## Phases

### Phase 1 — The session's look

Before building this phase, run a single clean-context review of this phase alone against the
code as it stands then (Phase 7 reviewer prompt).

Needs: nothing.

- [x] `SessionLook.cs`; `RaffleSession.Look`; `RaffleSessionSnapshot.Look` (`RaffleSession.cs:286`, `:159`); `Create` takes the look as its last, optional parameter and falls back to NameStickers (`RaffleSessionService.cs:70`) — CAP-07-BR-01, BR-04
- [x] `RaffleSessionService.LookOf(sessionId)`, null for an unknown or ended session — CAP-07-BR-03
- [x] `_activity.Created` records the look as text, as `endReason` is — CAP-03-AE-01, CAP-07-DEC-09
- [x] `CreateSession.razor:114` passes Classic, so nothing visible changes in this phase
- [x] `LookNames` in the UI project; `data-look` on the root of `Join.razor`, `Home.razor` and `CreateSession.razor`, all Classic for now, a null look included. `Join.razor` reads it before the prerender guard (`:50`), once per session id, and keeps it when the session ends — A2, A3, CAP-07-BR-13
- [x] `starfield.js:44` reads its colors from `document.body` — A2
- [x] `app.css`: hard-coded colors that a look changes move into variables on `:root`, with today's values: the whites at `:244`, `:273`, `:282`, `:285`, `:675`, `:924`, `:944` and the navy tints at `:629`, `:666`, `:932` (the backdrop keeps today's color as its `var()` fallback). Solid buttons and notices get their own variable apart from `--pan-ink`, and the focus outline its own apart from `--pan-win`. The QR code's white (`:193`) and the environment banner (`:60`) stay as they are — A2, CAP-07-BR-11
- [x] Test data reset: nothing new; the look goes with its session

**Unit tests** (expected values from the spec or hand arithmetic, never from running the code):
- [x] `SessionLookTests.AC_07_09_UnknownOrMissingLookBecomesNameStickers` — AC-07-09
- [x] `SessionLookTests.AC_07_03_SessionKeepsThePickedLook`, for each look — AC-07-03
- [x] `SessionLookTests.AC_07_10_LookChangesNoEligibilityOrRevealLength`, for each look — AC-07-10
- [x] `SessionLookTests.LookOf_UnknownOrEndedSession_IsNull` — AC-07-06
- [x] The existing test of CAP-03-AE-01 also checks the look — AC-03-24
- [x] `JoinPageLookTests` (in-process web host): the prerendered join page carries the session's `data-look` — AC-07-05
- [x] `LookNamesTests`: every look has its own attribute value and label

**Integration tests:**
- [x] None: nothing is stored and nothing needs Docker (in-process web host tests run with the unit tests).

**End-to-end tests:**
- [x] None new: nothing a user can see changes. The existing suite runs in full, because `app.css` changes under every page.

**By eye:** before and after screenshots of every page and dialog match, Error and Not found included.

**Users see:** nothing. **Verify in production:** the home page and a test session look as before, and the session-created event carries the look.

### Phase 2 — The looks

Before building this phase, run a single clean-context review of this phase alone against the
code as it stands then (Phase 7 reviewer prompt).

Needs: Phase 1.

- [x] `LookPicker.razor`: a labeled radio group of four, each with its name and picture, on the create form; the create page's `data-look` follows the pick, and the pick survives a refused create — CAP-07-UC-01, BR-01, BR-02
- [x] `CreateSession.razor` passes the picked look; the home, Error and Not found pages become Name stickers; `StillSky.razor` has a version for each look, since the create page follows the pick, and keeps "Your name" as the highlighted one (PR-UI-14) — CAP-07-BR-03
- [x] `wwwroot/css/looks.css`: the variables, lettering, shapes and backgrounds of the three fun looks, for the home and create pages, both host views, the **Manage people** panel, dialogs and the phone's form, entered, won and blocked screens — CAP-07-BR-03, BR-10
- [x] Each look also sets MudBlazor's `-rgb`, `-darken`, `-lighten` and `-hover` variables for the colors it changes; without them hovered buttons and info alerts stay navy
- [x] `App.razor:24`: the looks' fonts, each with a fallback
- [x] `wwwroot/js/nameboard.js` with the same calls and test hooks as the starfield; `HostScreen.razor` picks the module by look — A4, A6
- [x] The board and confetti hide in the enlarged QR view, as the canvas does (`app.css:399`) — CAP-03-BR-14, CAP-07-BR-09
- [x] Names around the winner — CAP-07-BR-12
- [x] Taking turns, and `NamesFullTurnSeconds` in `RaffleSessionOptions.cs` and `appsettings.json` — A5, A10, CAP-07-BR-06, BR-07
- [x] The winner overlay for each look — A7, CAP-07-BR-08
- [x] `wwwroot/js/confetti.js`, called from `HostScreen.razor` and `EntrantView.razor` — A8, CAP-07-BR-09
- [x] Reduced motion in every fun look: no confetti, turns swap without moving, and the reveal lights names by color only — CAP-07-BR-10
- [x] The QR code keeps its white margin in every look — CAP-07-BR-11
- [x] `CreateSessionPage` picks Classic unless told otherwise; `HostScreenPage` checks the canvas or the board and calls the module of the session's look — A9
- [x] `tools/load/PickAName.LoadTest/Program.cs:225` gets a look option and uses that look's module and winner display (`:231`, `:260`, `:290-299`); the fun-look run shrinks the QR code first so the board is showing; `tools/load/README.md` updated; run once in Classic and once in a fun look, with 500 entrants
- [x] PR-UI-14's "Applied here" and any comment that says the site has one theme (`PickANameTheme.cs`, `App.razor`) are brought up to date
- [x] `og-image.png` redrawn to match the new home page (static picture, PR-PROD-13)
- [x] Test data reset: nothing new

**Unit tests:**
- [x] `RaffleSessionOptionsTests`: `NamesFullTurnSeconds` is 60 by default, and 19 and 301 are refused — CAP-07-CFG-01
- [x] `JoinPageLookTests.APageWithNoSessionIsClassicForNow` becomes `AC_07_06_APageWithNoSessionIsNameStickers`, still exactly one `data-look` a page — AC-07-06
- [x] A guard test: every `SessionLook` value has a label, an attribute and a block in the look styles (PR-TEST-12, PR-TEST-13) — CAP-07-BR-01

**Integration tests:**
- [x] None, as in Phase 1.

**End-to-end tests** (the `SessionLooks*Tests` classes, on phone and desktop sizes; "each look" runs once per look):
- [x] `AC_07_01_PickerOffersFourWithNameStickersPicked` — AC-07-01
- [x] `AC_07_02_PickingALookRestylesTheFormAndKeepsWhatWasTyped` — AC-07-02
- [x] `AC_07_03_HostScreenShowsTheLookInBothViews`, each look — AC-07-03, AC-07-07
- [x] `AC_07_04_RefreshAndSecondTabKeepTheLook` — AC-07-04
- [x] `AC_07_05_PhoneFollowsTheLookByLinkAndByCode` — AC-07-05
- [x] `AC_07_06_HomeAndUnknownSessionAreNameStickers` — AC-07-06
- [x] `AC_07_08_RefusedCreateKeepsThePickedLook` — AC-07-08
- [x] `AC_07_11_FiveHundredNamesAllComeAroundReadably`, each fun look, reading `nextTurn` over a full turn and the measured size of every name shown — AC-07-11
- [x] `AC_07_12_NewNameShowsAndRemovedNameGoes` — AC-07-12
- [x] `AC_07_13_BoardHoldsStillInARevealAndTheWinnerShowsInFull`, with a 30-character name — AC-07-13
- [x] `AC_07_14_ConfettiFallsOnceOnHostAndPhone` — AC-07-14
- [x] `AC_07_15_ClassicHasTrophiesAndNoConfetti` — AC-07-15
- [x] `AC_07_16_RemovalOrNextDrawClearsWinnerAndConfetti` — AC-07-16
- [x] `AC_07_17_ReducedMotionStaysStill` — AC-07-17
- [x] `AC_07_18_ContrastKeyboardAndNoFastFlashing`, each look, at 375 and 1280 pixels, with **Manage people** open on a winner and an error showing — AC-07-18
- [x] `AC_07_19_QrCodeIsDarkOnWhiteWithAMargin`, each look, both views — AC-07-19
- [x] `AC_07_10_ControlsAreTheSameInEveryLook` — AC-07-10
- [x] `AC_07_20_BoardWaitsForTheLandingToAddANewName` — AC-07-20
- [x] `AC_07_21_NamesKeepTakingTurnsAroundTheWinner`, each fun look — AC-07-21
- [x] `AC_07_22_EndedSessionKeepsItsLookUntilRefresh` — AC-07-22
- [x] `AC_07_23_NoConfettiForAMissedLandingOnTheHostAndOnceOnThePhone` — AC-07-23
- [x] `QrViewTests`' fit cases (AC-03-30) also run in Game show, the widest lettering
- [x] The existing suite in Classic, once, in full: the shared styles change under every page

**By eye:** screenshots of every page in every look at 375, 1366 and 1920 pixels wide, with 0, 12 and 500 names, shown to the stakeholder before asking to commit; one QR code per look scanned with a real phone (AC-07-19).

**Users see:** the new home page, the picker, and four looks. **Verify in production:** create a session in each look, join from a phone, draw a winner, and check that the session-created events carry the four looks.

## Risks

| Risk | Mitigation |
|---|---|
| Restyling breaks the QR view's exact fit on small screens (CAP-03-BR-14) | Looks change colors, lettering and corners there, not the layout grid; the `QrViewTests` cases also run in one fun look |
| Wide lettering (the game show font) pushes buttons or the join code out of place at 375 pixels | The bold display fonts are used only for names, headings and the winner; screenshots at 375 pixels for every look |
| Hundreds of moving elements slow an old laptop on a projector | Only the names that fit are in the page, and animation uses transform and opacity only; checked at 500 names |
| A fun look's text fails contrast | The contrast test runs over every look (AC-07-18) |
| On a small screen a big winner leaves no room for names | CAP-07-BR-12 lets turns pause there |
| Fonts blocked at a venue | Every font has a fallback, and sizes are measured in the page, so names still fit |

## Spec corrections

### Planning (2026-12-26, overview v1.9.0)

- None.

### Review round 1 (2026-12-26, overview v1.9.1)

- CAP-07-BR-12, DEC-11 and AC-07-21 added: names keep taking turns around the winner (stakeholder).
- CAP-07-BR-07 and AC-07-13 reworded, AC-07-20 and DEC-12 added: the board holds still in a reveal. AC-05-21 points to it.
- CAP-07-BR-09 reworded, AC-07-23 added: which landings get confetti.
- CAP-07-BR-13 and AC-07-22 added: a page keeps its look when its session ends.
- AC-03-33, AC-04-03, AC-04-18, AC-05-08 and CAP-03's Host screen row allow for looks other than Classic.

## Code map

| Area | Files |
|---|---|
| Session and create | `src/PickAName.Core/Sessions/RaffleSession.cs:286`, `RaffleSessionService.cs:70`, `RaffleSessionOptions.cs` |
| Create form | `src/PickAName.UI/Components/Pages/CreateSession.razor:114` |
| Host screen and draw | `src/PickAName.UI/Components/Sessions/HostScreen.razor:20`, `:176`, `:221`, `:290`, `StarfieldCalls.cs`, `wwwroot/js/starfield.js` |
| Phone | `src/PickAName.UI/Components/Pages/Join.razor`, `Components/Sessions/EntrantView.razor` |
| Home and theme | `Components/Pages/Home.razor`, `Components/Layout/StillSky.razor`, `Components/Layout/PickANameTheme.cs`, `wwwroot/app.css`, `Components/App.razor:24` |
| E2E helpers | `tests/PickAName.E2ETests/PageObjects/CreateSessionPage.cs`, `HostScreenPage.cs` |

## External references

- None.
