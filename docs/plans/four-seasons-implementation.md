# Implementation Plan — A Look for Every Season (CAP-07)

> **Status: Done** (2026-12-27).
>
> - **Phase 1**: Done, verified in production (2026-12-27)
>
> **History:** Plan written 2026-12-27. Review round 1, same day: no critical or major findings; five small
> documentation fixes.
>
> Read [CAP-07](../specs/07-cap-session-looks.md) first: BR-01, BR-14, AC-07-30, AC-07-31 and DEC-20 to DEC-23. How a
> look is put together is in [adding-a-look.md](../dev/adding-a-look.md).

## The short version

Three new looks, Spring, Fall and Winter, join Summer, so the site is in the look of the season every day of
the year. During Halloween and Winter holidays the holiday's look goes first, and the season's can still be
picked.

The calendar already works this way: a look carries its dates, and the ones in season come first in the order
of the list. So the calendar's change is three dates and where the new looks stand in the list. Most of the work is
drawing the three looks.

Nothing is stored and there is nothing to set up. A deploy ends any live session (CAP-03-BR-10), so it ships
when no event is running.

### Phases

| Phase | What it covers | Ships alone | Users see a change | Status |
|---|---|---|---|---|
| 1 | Spring, Fall and Winter, and one season on every day (CAP-07-BR-01, BR-14) | Yes | Yes | Done |

### Waiting on

| Item | From | Blocks |
|---|---|---|
| None | | |

## Before any code

None.

## Architecture calls

A1 to A10 in [session-looks-implementation.md](session-looks-implementation.md) and B1 to B6 in
[more-looks-implementation.md](more-looks-implementation.md) stand.

- **C1 The order of the list decides who goes first** (PR-ARCH-07, CAP-07-BR-14). `LookCalendar.OnOfferOn`
  already puts every look in season ahead of the others, in `SessionLook` order. The holiday looks stand before
  the season looks, so nothing else has to know which is which. A test walks every day of two years, one of them
  a leap year, and fails on a gap, an overlap or a holiday that isn't first (PR-TEST-12).
- **C2 Winter's last day is written February 29** (CAP-07-BR-14). `Season` compares month and day, so in an
  ordinary year that takes in February 28 and nothing after it.
- **C3 Tests start on a spring day** (PR-TEST-11, PR-TEST-14). March 15 stays the pinned day. Its default look is Spring now,
  and no holiday is near it.

## Phases

### Phase 1 — Spring, Fall and Winter

- [x] `SessionLook.cs`: Spring, Fall and Winter with their dates, after the holiday looks (CAP-07-BR-14, C1, C2)
- [x] Spring: flowers in a garden, lit in turn; the winner on one big bloom; petals for confetti (UI table, DEC-23)
- [x] Fall: leaves in an orchard, lit in turn; the winner on a harvest sign; falling leaves. Nothing from Halloween (DEC-23)
- [x] Winter: snowballs and a snowman, lit in turn; the winner on a snow-topped sign; snow. No holiday decorations (DEC-23)
- [x] Each look's label, picture, fonts, styles, board shape, phone and still scene (CAP-07-BR-02, BR-03; adding-a-look.md)
- [x] The look lists in `Looks.cs` (E2E), `LookRegistryTests`, `JoinPageLookTests` and the load test
- [x] Reset coverage: nothing new; the pinned day is already cleared by `/api/test/reset-sessions`
- [x] Spec, overview and this plan brought up to date

**Unit tests:** `LookSeasonTests` (AC-07-25, AC-07-26, AC-07-30), `SessionLookTests` (AC-07-09, AC-07-28),
`JoinPageLookTests` (AC-07-01, AC-07-06, AC-07-24), `LookStylesGuardTests`.

**E2E tests:** every test that runs for each look (AC-07-03, AC-07-10 to AC-07-21) takes the three from the list;
`SessionLooksSeasonTests` adds AC-07-31 and now expects Winter in AC-07-29; `SessionLooksTests` expects Spring on
March 15 (AC-07-01, AC-07-06, AC-07-22).

**Verify in production:** today's create form offers Winter holidays and then Winter; a Winter session runs from
create to a win on a phone. Spring and Fall aren't on offer until their seasons, so they are checked locally only.

## Code map

| File | Change |
|---|---|
| `src/PickAName.Core/Sessions/SessionLook.cs` | Three values with dates |
| `src/PickAName.UI/Components/Looks/{Spring,Fall,Winter}Look.razor` | New |
| `src/PickAName.UI/wwwroot/{css/looks,js/looks,looks}/{spring,fall,winter}.*` | New |

## Risks

- **Winter looks like Winter holidays, or Fall like Halloween.** All four can be on offer two at a time, so their
  pictures and colors are compared side by side before shipping.
