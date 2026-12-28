# Implementation Plan — Warp Speed (CAP-07)

> **Status: Done** (2026-12-27).
>
> - **Phase 1**: Done, verified in production (2026-12-27, `9599833`)
>
> **History:** Plan written 2026-12-27. Review round 1, same day: no critical findings, six major and four minor, all
> taken in: BR-16 kept apart from BR-06, a draw that starts mid-flight, flight times, names over moving stars, and how the tests see it.
>
> Read [CAP-07](../specs/07-cap-session-looks.md) first: the Warp speed row of the UI table, BR-16, AC-07-15 and DEC-24
> to DEC-26. How a look is put together is in [adding-a-look.md](../dev/adding-a-look.md).

## The short version

Classic becomes Warp speed. Hundreds of real stars stream toward the viewer, and names fly by, taking turns so each can
be read. **Show Winner** jumps to light speed: the stars stretch into streaks until the winner lands, then drop back to a
calm drift as the winner's name flies up in gold.

Classic was the one look with its own code for names, the draw and the winner. Warp speed uses the name board the
other fifteen looks use, so its names, turns and winner follow the same tested rules, and the old code goes away. What's
new is the moving stars behind the board and the flight in and out.

Nothing is stored and there is nothing to set up. A deploy ends any live session (CAP-03-BR-10), so it ships when no
event is running.

### Phases

| Phase | What it covers | Ships alone | Users see a change | Status |
|---|---|---|---|---|
| 1 | Warp speed in place of Classic (CAP-07-BR-16) | Yes | Yes | Done |

### Waiting on

| Item | From | Blocks |
|---|---|---|
| None | | |

## Before any code

None.

## Architecture calls

A1 to A10 in [session-looks-implementation.md](session-looks-implementation.md), B1 to B6 in
[more-looks-implementation.md](more-looks-implementation.md) and C1 to C3 in
[four-seasons-implementation.md](four-seasons-implementation.md) stand, except where they give Classic its own code.

- **D1 One name display** (PR-ARCH-07). `starfield.js`, the canvas and overlay branches of `HostScreen.razor`, and every
  other `SessionLook.Classic` branch go. `nameboard.js` names no look, so what Warp speed needs from it are two general
  settings of a look's shape, D2 and D3, and flight times in place of its two fixed ones (D4).
- **D2 `backdrop`: a look may draw a moving background.** A shape's `backdrop(canvas)` returns an object the board calls:
  `resize(width, height, center)`, `draw(ms)`, `still()`, `reveal(msLeft)`, `land()` and `stop()`. The board owns the canvas, behind the names, and
  runs the only loop, which it stops from its own `destroy`, so a circuit resume leaves one. With reduced motion the backdrop draws one still frame.
  It stops drawing while the page is hidden or the board can't be seen (the enlarged QR view).
- **D3 `flyBy`: names keep moving when they all fit** (CAP-07-BR-16). When nobody is waiting, no winner shows, motion is
  allowed and turns aren't paused (`setPause`: a reveal, a hidden page, the enlarged QR view), the name in its place longest flies out
  and at the same moment comes in again to the same place, so it is never away longer than its flight in. One goes every 2.5 seconds, or
  sooner when that is what it takes for everyone to go around within CAP-07-CFG-01. The place stays its own throughout, so `currentNames()`
  and the turns see no change, and `nextTurn` doesn't change. A press lets a flight already under way finish, and `step()` never lights a
  name still on its way in. A name removed mid-flight goes as any other does.
- **D4 The flight is only transforms and opacity, and short** (`docs/dev/ui-gotchas.md`). A name comes in small from the
  direction of the middle of the board and grows to its place, then drifts a little outward while it is read, never into its
  neighbor's place; it leaves by growing and fading past the edge. In takes 0.6 seconds, eased so the name is at full size by 0.4; out takes
  0.45, over the start of the next name's way in. `put` and `take` clean up after fixed times today (500 ms and `LEAVE_MS`, 260), so a shape may
  set its own. With 500 names a place changes about every 1.4 seconds, which leaves about a second at full, readable size. The drift never
  takes a name below BR-06's size.
- **D5 The jump is smooth** (CAP-05-BR-07, CAP-07-BR-10). Speed eases up from the press and back down at the landing, and
  no frame is a white flash: brightness changes ease too. A tab that opens during a reveal starts at the speed it should have by then.
- **D6 The base styles stay in `app.css`** as the defaults every look overrides. `:not([data-look="classic"])` in
  `looks.css` becomes a second `[data-look]`, which weighs the same, so no look's styles change order.
- **D7 Names stay readable over the stars** (CAP-07-BR-10, NF-ACC-02). Each name has a soft dark patch of its own behind it, dark enough that the
  brightest star or streak under it still leaves the contrast NF-ACC-02 asks for. The backdrop follows a change of the reduced-motion setting at once,
  so the contrast check can ask for reduced motion while it takes its two pictures and measure over still stars, with no switch for tests only.
- **D8 What tests can read** (PR-TEST). `flights()` gives the last flights in, each with its name, when it started and when it was in place;
  `backdropFrames()` counts the moving frames drawn. Both read and never change, like the other hooks.

## Phases

### Phase 1 — Warp speed

- [x] `SessionLook.cs`: `Classic` becomes `WarpSpeed`, last in the order as before (CAP-07-BR-01)
- [x] `WarpSpeedLook.razor`, `css/looks/warp-speed.css`, `js/looks/warp-speed.js`, `looks/warp-speed.svg` (adding-a-look.md): label, lettering, winner's words, phone badge, still scene, confetti as stars
- [x] The moving stars: depth, a few colors, streaks in a reveal, a calm drift after (D2, D5)
- [x] Names fly in and out, and keep flying by when they all fit (CAP-07-BR-16; D3, D4)
- [x] The winner flies up in gold with one ring of light (UI table)
- [x] Reduced motion: stars, names and winner stay still (CAP-07-BR-10, BR-16)
- [x] Remove `starfield.js`, `ClassicLook.razor`, the old picture and every Classic branch (D1): `HostScreen.razor`, `EntrantView.razor`, `LookParts.cs`, `App.razor`, `app.css`, `looks.css` (D6)
- [x] The look lists and page objects in the E2E project, `LookRegistryTests`, `LookStylesGuardTests`, `JoinPageLookTests` and the load test
- [x] `docs/dev/adding-a-look.md`, `ui-gotchas.md` and `tools/load/README.md` no longer mention Classic or `starfield.js` as live code
- [x] Reset coverage: nothing new; no state is added
- [x] Spec, overview and this plan brought up to date

**Unit tests:** `LookRegistryTests`, `LookStylesGuardTests`, `JoinPageLookTests`; the rest of the suite with the renamed value.

**E2E tests:** Warp speed joins the list every look test runs over (AC-07-03, AC-07-10 to AC-07-14, AC-07-16 to AC-07-21, AC-07-23).
`SessionLooksEffectsTests` replaces the trophy test with AC-07-15, from `flights()` and `backdropFrames()` (D8); at one flight every 2.5 seconds, three
names go around in under 10. The host, entry, draw, QR and manage tests that ran in Classic run in Warp speed, with two changes: the 500-name
test in `HostSessionTests` waits on `allNames()` and measures the frame rate over the stars (CAP-03-CFG-02), and AC-05-21 expects Dee by CAP-07-BR-07, within 2 seconds
of the landing when every place is taken. The contrast check asks for reduced motion while it measures (D7), and Classic's exception to it goes.

**Verify in production:** the create form offers Warp speed and not Classic; a Warp speed session runs from create to a
win on a phone, with no errors in the browser.

## Code map

| File | Change |
|---|---|
| `src/PickAName.Core/Sessions/SessionLook.cs` | `WarpSpeed` in place of `Classic` |
| `src/PickAName.UI/Components/Looks/WarpSpeedLook.razor`, `wwwroot/{css/looks,js/looks,looks}/warp-speed.*` | New |
| `src/PickAName.UI/wwwroot/js/nameboard.js` | `backdrop` and `flyBy` |
| `src/PickAName.UI/wwwroot/js/starfield.js`, `Components/Looks/ClassicLook.razor`, `wwwroot/looks/classic.svg` | Removed |
| `src/PickAName.UI/Components/Sessions/HostScreen.razor` | One display for every look |

## Risks

- **Motion on a big screen can make people queasy.** The cruise is slow, the jump lasts only as long as the reveal, and
  reduced motion stops all of it.
- **A weak laptop on a projector.** Stars are drawn in one pass with a set number of them; the frame rate is measured with 500
  names, during a reveal too.
- **It looks like Space launch.** Space launch is planets on a still sky with a rocket; Warp speed has no planets, and its
  pictures sit side by side in the check before shipping.
