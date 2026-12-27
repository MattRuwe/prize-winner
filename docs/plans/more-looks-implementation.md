# Implementation Plan — More Session Looks (CAP-07)

> **Status: Done** (2026-12-27). Both phases are live and verified in production.
>
> - **Phase 1**: Done, verified in production (2026-12-26)
> - **Phase 2**: Done, verified in production (2026-12-27)

## The short version

Nine more looks: Arcade, Space launch, Carnival, Movie night, Campfire and Corkboard all year, and
Halloween, Winter holidays and Summer in their seasons. The look in season is picked when the create
form opens, and the home page shows it.

Winter holidays goes first, because it is in season until January 6. It comes with the change that puts
each look in its own files, so the other eight can be built at the same time.

Nothing is stored and there is nothing to set up. A deploy ends any live session (CAP-03-BR-10), so both
phases ship when no event is running.

### Phases

| Phase | What it covers | Ships alone | Users see a change | Status |
|---|---|---|---|---|
| 1 | Each look in its own files, seasons, and Winter holidays (CAP-07-BR-14, BR-15) | Yes | Yes | Done |
| 2 | Arcade, Space launch, Carnival, Movie night, Campfire, Corkboard, Halloween and Summer | Yes | Yes | Done |

After Phase 1 the picker offers the four looks live today and Winter holidays, as CAP-07-BR-01 allows
until the rest are built.

## Architecture calls

These add to A1 to A10 in [session-looks-implementation.md](session-looks-implementation.md), which stand, except that
B2 and B3 replace the fixed Name stickers default in A1 and A2.

- **B1 A look is a set of files and one enum value** (PR-ARCH-07). Its own stylesheet, its own board
  shape for `nameboard.js`, one server file with its attribute, label, picture, season, winner words,
  phone badge and still scene, and its picture. Shared files hold only what every look uses. A guard test
  fails when a part is missing (PR-TEST-12).
- **B2 Seasons are decided in Core from `TimeProvider` and one time zone setting** (PR-ARCH-01, PR-ARCH-04,
  CAP-07-BR-14, CFG-02). A pure rule takes a calendar day and gives the look in season or none. The setting
  is checked at startup.
- **B3 A page settles its looks once** (CAP-07-BR-14, BR-15). The create form's list and current pick, and the
  default look on the home and join pages, are worked out once and kept with `[PersistentState]`, as
  `HostBrowser` does, so prerender, a reconnect and a resume agree. No page works out the default look while
  rendering. `Create` takes `SessionLook? look = null`: null or unknown becomes the default look, and any look
  that exists is accepted, in season or not.
- **B4 Tests pin the date** (PR-TEST-05). A test-only endpoint sets the day seasons go by, and the session
  reset clears it. The E2E base class, `SessionFixture` and `TestWebApp` pin March 15, so no test depends on
  today. The pin changes only the day seasons go by, never the clock session timers use.
- **B5 One pointer for four looks** (PR-ARCH-07). `nameboard.js` moves one element to the lit name during a
  reveal; a look that wants it draws it: Carnival's hook, Corkboard's magnifying glass, and the light in
  Movie night and Space launch. It moves only when the lit name changes, so it says nothing the highlight
  doesn't (CAP-07-BR-08). With reduced motion it doesn't show, and the highlight alone remains (BR-10).
- **B6 Every look gets every test** (PR-TEST-15). The looks' browser tests take their rows from one list, and
  the shard runner gives each row to any free stack.

## Phases

### Phase 1 — Each look in its own files, seasons, and Winter holidays

- [x] Per-look stylesheets, board shapes and server files; the existing four look as they did — B1
- [x] The season rule, its setting and `TimeProvider` — CAP-07-BR-14, CFG-02, B2
- [x] Picker list and picked look, home, Error, Not found and unknown session pages — CAP-07-BR-01, BR-03, B3
- [x] Winter holidays: scene, ornaments, reveal, winner, phone, still scene, picker picture — CAP-07-BR-06 to BR-12, DEC-19
- [x] Test data reset: the pinned date clears with the sessions — B4
- [x] `docs/dev/adding-a-look.md`

**Unit tests:**
- [x] The season rule for each season's date range, new year and leap day; offered in the picker for Winter holidays — AC-07-25
- [x] The minute before and after a season starts, in standard and daylight time — AC-07-26
- [x] An unknown look and no look, in and out of season — AC-07-09
- [x] A form's look after its season — AC-07-28
- [x] Home, unknown session, error and not-found pages in and out of season (web host) — AC-07-06, AC-07-24
- [x] Every look has all its parts (guard) — B1

**End-to-end tests:**
- [x] The look tests of the session-looks plan, for every look — AC-07-03 to AC-07-23
- [x] In season: first, picked, on the home page — AC-07-24
- [x] Out of season: the four live looks and no seasonal one — AC-07-01
- [x] A session outlives its season — AC-07-27
- [x] An open form and an open home page keep their look past the season and through a reconnect — AC-07-28, AC-07-29

**Users see:** Winter holidays on the home page and picked on the create form. **Verify in production:** the
home page and a session in Winter holidays, with a phone and a winner.

### Phase 2 — The other eight looks

Three builders work at once, each in its own worktree, after Phase 1 lands.

- [x] The pointer — B5
- [x] Space launch's countdown runs on the time left in the reveal, so it is right for any CAP-05-CFG-01 and in a tab opened mid-reveal — CAP-05-BR-07
- [x] Arcade, Corkboard, Halloween
- [x] Movie night, Campfire, Summer
- [x] Carnival, Space launch
- [x] All thirteen in the shared test list; the ten year-round looks in order — AC-07-01
- [x] Halloween and Summer offered on their dates — AC-07-25
- [x] Take the interim sentence out of CAP-07-BR-01

**Unit tests:** the guard and season tests cover the new looks by their enum values.

**End-to-end tests:** the shared list covers the new looks.

**Verify in production:** a session in each new year-round look, with a phone and a winner. Halloween and
Summer aren't offered until their seasons.

## Risks

| Risk | Mitigation |
|---|---|
| Moving styles into files changes an existing look | Screenshots before and after, compared |
| Eleven options push **Create Session** off the screen | Three columns of smaller cards; checked at 1366×768 and 375 wide |
| More styles slow the first page | Each look's lettering loads only when used; total stylesheet size checked |
| A look fails contrast or cuts off names | Every look runs every test |

## Spec corrections

### Planning (2026-12-26, overview v1.10.0)

- None.

### Review round 1 (2026-12-26): 0 critical, 3 major, 5 minor, all applied

- BR-14, AC-07-28, AC-07-29: a page keeps the look it opened with until refreshed.
- BR-01: the form offers the looks that are built until all of them are.
- AC-07-06, AC-07-24: every page with no session is covered. AC-07-26: daylight time too. CFG-02: a real time zone name.
- The countdown in Space launch follows the time left.
