# Implementation Plan — CAP-04 Enter a Raffle and CAP-05 Draw Winners

> **Status: Done** (2026-12-22): all four phases built and verified (341 unit, 77 E2E). Live on www.picka.name since 2026-12-22. Two boxes of the cutover readiness checklist are left: the full phone rehearsal, planned for a live event in 2027, and the deploy-during-a-live-session check.
>
> - **Phase 1**, the entry engine: Done (2026-12-22; 223 unit pass, CAP-03 E2E 29 pass)
> - **Phase 2**, the entrant's phone: Done (2026-12-22; 302 unit, 52 E2E pass; load test 500 phones locally, p95 360 ms)
> - **Phase 3**, the draw engine: Done (2026-12-22; 284 unit, CAP-03 E2E 29 pass)
> - **Phase 4**, drawing on the host screen and the winner's phone: Done (2026-12-22; 341 unit, 77 E2E pass)
>
> **History:** Plan written 2026-12-21.
>
> - Round 1, 2026-12-22: 0 critical, 4 major, 1 stakeholder, 11 minor, 0 dropped; overview 1.5.2.
> - Round 2, 2026-12-22: 0 critical, 1 major, 1 stakeholder, 10 minor, 0 dropped; overview 1.5.3.
>
> **Verdict:** The review loop stopped after round 2: its findings were local to the plan and the
> specs, with no new product question beyond S1 (CAP-05-DEC-16, a default the stakeholder
> confirmed 2026-12-24).
>
> Read [CAP-04](../specs/04-cap-enter-raffle.md) and [CAP-05](../specs/05-cap-draw-winners.md) first,
> then CAP-05's amendment to [CAP-03](../specs/03-cap-host-raffle-session.md) (the Host screen row of
> the UI table, CAP-03-IF-03), and the CAP-03 plan
> ([host-raffle-session-implementation.md](host-raffle-session-implementation.md)), which this plan
> builds on. "CAP-03 A7" below means architecture call A7 of that plan; A1, A2... alone are this
> plan's.

## The short version

Entering and drawing are added to the session engine the CAP-03 plan builds. There is still no
database: entrants and wins live inside the session in the web app's memory, under the store's one
lock (CAP-03 A1), and disappear with the session. Every change bumps the session's version and
pushes a snapshot (CAP-03 A7), so host tabs keep working exactly as CAP-03 designed them.

**Entering.** A phone scanning the QR code opens `/join/{id}`, which CAP-03 already routes: the host
browser gets the host screen, everyone else the entrant experience (CAP-03 A6). This plan replaces
CAP-03's placeholder with the entry form and the entered view. A phone is recognized by the same
random HttpOnly cookie that CAP-03 issues to every browser (CAP-03 A4); the session keeps only a
per-session hash of it, so a refresh, a screen lock or a second tab brings the phone back to its one
entry. Names are prepared and compared as CAP-04-CALC-01 says (spaces collapsed, letter case and
accent encodings ignored) and are unique per session; that check, the 500-entrant limit and the
one-entry-per-phone rule run in one locked step, so two phones racing for "Sam" make one entry. A
phone's connection is tracked from its Blazor circuit, as CAP-03 A8 tracks host tabs. In a session
that doesn't keep disconnected entrants, a one-shot timer on `TimeProvider` removes the entrant
exactly 2 minutes after its last tab dropped.

**Drawing.** **Show Winner** asks the server for a draw. The server picks the winner at the press,
uniformly from the eligible entrants, using `RandomNumberGenerator` behind a small interface the tests
replace. It records the win, puts the session into Revealing and starts a 3-second landing timer.
Every host tab gets a snapshot saying "a reveal ends at T" and animates the starfield until it lands;
a tab opened mid-reveal gets the same T and plays only the remainder. The winner's name never leaves
the server until the landing, so neither the projector nor a curious host can see it early. At the
landing the overlay appears in every host tab and the winner's phone shows "You are the winner!" for
the rest of the session.

**Ordering.** Production is not live: www.picka.name is still the old site, and the CAP-03 plan's
Cutover moves it only after CAP-04 and CAP-05 ship. So each phase here ships to the Azure address
(CAP-03 Cutover step 1) without touching the public site. Phases 1 and 3 are engine work with no
screen (dark by absence, PR-DEL-12); Phases 2 and 4 put them on screens. The Cutover section ends
with the readiness checklist that gates CAP-03's Cutover step 3.

### Phases

| Phase | What it covers | Ships alone | Users see a change | Status |
|---|---|---|---|---|
| 1 | Entry engine in Core: name rules (CALC-01), unique names, one entry per device, the entrant limit, entrant presence and the 2-minute removal timer, entrant-scoped updates, EntrantJoined (CAP-04-UC-01 to UC-03, no screen) | Yes, dark | No | Done (2026-12-22) |
| 2 | The entrant's phone: entry form, entered view, return after refresh or lock, removal notice, connection messages, host count and starfield updates; load-test tool (CAP-04-UC-01 to UC-03) | Yes | Yes, on the Azure address | Done (2026-12-22) |
| 3 | Draw engine in Core: eligibility and rounds, the fair pick, the reveal and its landing timer, wins on the entrant's view, removal of winners, WinnerDrawn (CAP-05-UC-01 to UC-03, no screen) | Yes, dark | No | Done (2026-12-22) |
| 4 | Drawing on screen: **Show Winner**, the reveal in the starfield, the overlay, the pool-reset notice, "You are the winner!" on the phone (CAP-05-UC-01 to UC-03) | Yes | Yes, on the Azure address | Done (2026-12-22) |

### Waiting on

| Item | From | Blocks |
|---|---|---|
| None: the stakeholder answered the Join Session question on 2026-12-22 (A19, CAP-04-DEC-16) | — | Nothing |
| None: the stakeholder confirmed the 2-second post-landing lockout on 2026-12-24 (CAP-05-DEC-16, CAP-05-CFG-02; pre-build review Phase 4, S1) | — | Nothing |

## Before any code

1. **CAP-03 Phase 3 is built and landed.** CAP-03 Phases 1 and 2 are on `main` (`55430d9`, `8eeedb0`),
   so the engine types are cited by `file:line`. Phase 3's types don't exist on `main` yet and are cited
   by the CAP-03 plan's call IDs and its Phase 3 pre-build review: `Join.razor`, `HostScreen.razor`,
   `EntrantPlaceholder.razor`, `HostBrowser` (filled during prerender from `HttpContext.Items`),
   `HostBrowserMiddleware`, `HostPresenceCircuitHandler`, the scoped `CircuitIdentity` (filled in
   `OnCircuitOpenedAsync`), `UpdateCoalescer`, `ReconnectModal` with .NET 10's paused and resume-failed
   states, `starfield.js` (`init` idempotent, destroying first; `isRunning()` and `loopCount()` hooks),
   the Development-only `GET /api/test/sessions/{id}`, the second-browser-context helper on
   `PlaywrightTestBase`, and the page objects `HostScreenPage` and `JoinPage`. Each phase's pre-build
   review replaces those citations with `file:line`. — Phase 1 needs nothing more (CAP-03 Phase 2 is
   on `main`); Phases 2 and 4 need CAP-03 Phase 3.
2. **Join Session abuse protection** (done 2026-12-22, decided): none for now; the NF-SEC-11
   exception now covers Join Session (A19, CAP-04-DEC-16). — blocks nothing.
3. **The Azure environment exists** (CAP-03 Cutover step 1: `tools/azure-bootstrap.sh`, `PRODUCTION_URL`
   set to the Azure address). Until then "verify in production" below means the local stack. — blocks
   the load test and the cutover readiness checklist, nothing else.
4. **Two real phones** for the rehearsal (an iPhone with Safari, an Android phone with Chrome): screen
   locks and Wi-Fi drops behave differently on each and can't be simulated faithfully. — blocks
   cutover readiness.
5. **A machine for the load test** (A18): the operator's machine with about 32 GB of memory, or, if it
   can't reach 500 phones, a GitHub-hosted larger runner, which the repository owner enables (billed
   per minute). — blocks the load-test box of the cutover readiness checklist.
6. **The stakeholder confirms the post-landing lockout** (done 2026-12-24, confirmed at 2 seconds; CAP-05-DEC-16, recorded as a default pending
   confirmation): **Show Winner** stays disabled for 2 seconds after each landing. — blocks nothing until
   CAP-03 Cutover step 3 (pre-build review Phase 4, S1); a different answer changes CAP-05-CFG-02's
   default or removes it.

## Architecture calls

- **A1 Extend CAP-03's engine; don't fork it** (PR-ARCH-01, PR-ARCH-02, PR-ARCH-07; CAP-03-IF-01,
  IF-03; CAP-03 A1, A7, A16). Entry and draw operations go on `RaffleSessionService`
  (`src/PickAName.Core/Sessions/RaffleSessionService.cs:18`, Core, singleton), in partial-class files
  `RaffleSessionService.Entry.cs` and `RaffleSessionService.Draw.cs`, with the rules themselves in small
  pure classes (`EntrantName`, `DrawPool`) so they unit-test without a session. Every operation runs its
  check and its change under the store's one lock (`RaffleSessionStore.Gate`, CAP-03 A1), bumps
  `Version`, captures snapshots, and raises callbacks and activity events after releasing it (CAP-03
  A7). CAP-03 Phase 2 already shaped the session for this work
  (`src/PickAName.Core/Sessions/RaffleSession.cs` at `93e9611`: `Entrant` at `:96`, `Win` at `:141`, `PoolRound`
  at `:71`, ended-only `SessionSubscriber` at `:144`, `EntrantSnapshot` at `:166`, `WinnerReveal` at `:172`);
  Phases 1 and 3 open with a "Reconcile with CAP-03 Phase 2" checklist that adjusts those shapes to this
  plan, and each phase's pre-build review re-checks that list against the code as it stands then.
  CAP-03 A16's stand-ins are replaced: `TryAddEntrant` (`RaffleSessionService.cs:367`) becomes
  `TryEnter` (A4) and `SetEntrantConnected` (`:404`) becomes circuit presence (A5). Components call the
  service, never the store (CAP-03 A20).
- **A2 A phone is recognized by CAP-03's browser cookie; its entries are keyed per session**
  (PR-SEC-09, PR-SEC-10, PR-SEC-06, PR-SEC-12; CAP-04-BR-03, BR-09, DEC-04, DEC-11; data entity
  Entrant.deviceEntryKey). CAP-03 A4's middleware already gives every browser, phones included, a
  256-bit random credential in an HttpOnly, `SameSite=Lax` cookie on its first page response, and
  CAP-03 A5's `HostBrowser` carries it into the circuit, first visit included. That credential is the
  device identity. The session stores `DeviceEntryKey = SHA-256("{sessionId}:{credential}")`
  (`DeviceEntryKey.For`, Core), never the credential. This replaces CAP-03 Phase 2's
  `Entrant.DeviceCredentialHash` (a plain SHA-256 of the cookie, the same value in every session), so
  keys can't be matched across sessions and nothing in memory could be replayed by a browser.
  Alternatives considered:
  - *`localStorage`, per session*: readable by any script on the page (an XSS would carry entries
    off), unknown until the circuit is interactive (the entered view would first render as a form),
    and it would have to travel over the circuit as a parameter. Rejected.
  - *A second cookie, per browser*: the same properties as reusing CAP-03's, plus a second
    `Set-Cookie` and a second identity that could disagree with the host's. Rejected.
  - *A cookie per session (`Path=/join/{id}`)*: cookies are set only on HTTP responses (PR-SEC-09),
    so it would need a round trip at entry time, and one cookie per session joined. Rejected.

  Consequences, all already in the spec: one browser is one device in every tab (AC-04-13 for free); a
  private window or cleared cookies is a new device (CAP-04-DEC-11); the host browser's own session is
  recognized by comparing `HostCredential.Hash(credential)` with the session's `HostCredentialHash`
  (CAP-03 A4), while a browser hosting another session is an ordinary entrant (CAP-04-DEC-12). The
  credential is never logged, put in a URL, or written into the page (CAP-03 A4).
- **A3 Names follow CAP-04-CALC-01 in one pure class** (PR-ARCH-04, PR-TEST-04, PR-SEC-08;
  CAP-04-BR-01, BR-02, BR-12, DEC-09). `EntrantName.Prepare(string? raw)` (Core) never throws: it walks the
  text by `Rune` (`string.EnumerateRunes`), so a lone surrogate, which a browser can send but
  `Normalize` would reject with an exception, arrives as U+FFFD and is dropped; line breaks and tabs
  become spaces, other control characters (`UnicodeCategory.Control`) are dropped, every
  `char.IsWhiteSpace` character counts as a space, the ends are trimmed and inner runs become one
  space. The result is empty when no visible character remains; visible means not white space, not
  `UnicodeCategory.Format` (zero-width space, joiners, byte-order mark) and not one of the blank
  fillers U+115F, U+1160, U+3164, U+FFA0, U+2800. Length is `StringInfo.LengthInTextElements` (as
  CAP-03 A15 counts session names), so an emoji sequence or an accented letter counts as one. The kept
  name is the prepared text, as typed. `EntrantName.Key(prepared)` builds the comparison form:
  `Normalize(FormC)`; drop every `UnicodeCategory.Format` character, so "Sam" with a zero-width space
  inside matches "Sam"; a full case fold, done per `Rune` (not per `char`, so letters outside the
  Basic Multilingual Plane, such as Deseret, fold too): `Rune.ToUpperInvariant` then
  `Rune.ToLowerInvariant` (both Greek sigmas meet at σ, ẞ becomes ß) followed by the status-F mappings of Unicode's
  `CaseFolding.txt` (ß → ss, ŉ → ʼn, the Latin ligatures and the rest, about a hundred entries, kept as
  a generated table `CaseFoldFull.cs` with the Unicode version in its header); then `Normalize(FormC)`
  again. So "STRASSE", "Straße" and "STRAẞE" are one name, letter case is ignored in every alphabet,
  and "Jose" and "José" stay different names, as CALC-01 step 6 says. Normalization and casing need ICU:
  the runtime image (`mcr.microsoft.com/dotnet/aspnet:10.0`, `src/PickAName.UI/Dockerfile:33`) carries
  it, and no project sets `InvariantGlobalization` (checked 2026-12-22 on `main` at `8eeedb0`); a guard test
  keeps it that way (Phase 1). The service decides; the input has no `maxlength`, because browsers
  count UTF-16 units and would cut a 30-emoji name short (the 32 KB circuit message limit bounds what
  can be sent). Names reach the page only as Razor text and canvas `fillText` (CAP-03 A13), so
  `HtmlEscapingGuardTests` (`tests/PickAName.Tests/Architecture/HtmlEscapingGuardTests.cs:21`) stays
  exemption-free.
- **A4 One locked step decides an entry** (CAP-04-BR-01 to BR-04, BR-09, BR-10; CAP-03-BR-11;
  CAP-03 A1). `TryEnter(sessionId, browserCredential, rawName, circuitId, onChanged, onEnded)` prepares
  the name outside
  the lock (pure), then under the lock checks, in this order: the session is live (else `Ended`,
  CAP-03-WARN-04); the browser isn't this session's host (else `HostCannotEnter`); the device already
  holds an entry (return it with `Created = false`, and attach and subscribe this tab, A5: double
  taps and second tabs, UC-01 5.alt.1); the name is empty (WARN-01) or too long (WARN-02); the name key
  belongs to a current entrant (WARN-03); the session is at CAP-03-CFG-02 (WARN-04); otherwise it
  creates the entrant, Connected, with this circuit attached and subscribed. The session holds a dictionary of
  entrants by name key and one by device key, updated in the same step as the entrant list, so a
  removal frees the name and the device together. Returning to an entry is checked before the limit,
  so a full session never refuses its own entrants (BR-04, AC-04-17). The result is an `EntryResult`
  record with an `Outcome` and the spec's message, never an exception (PR-ARCH-05). `EntrantId` keeps
  CAP-03 Phase 2's format (a GUID, never shown); a per-session `Sequence` gives join order.
- **A5 Entrant presence comes from the phone's circuits; attaching and subscribing are one call**
  (CAP-04 Entrant state transitions, BR-05, BR-06; CAP-03 A8). Components get their circuit id from
  CAP-03 Phase 3's scoped `CircuitIdentity` (filled in `OnCircuitOpenedAsync` with `Circuit.Id`). A tab
  attaches to an entry only once interactive, never during prerender, and always in the same locked
  step that subscribes it, so no update can fall between the two:
  - the entered view, after `OpenEntry` said `Entered`, calls `AttachEntry(sessionId,
    browserCredential, circuitId, onChanged, onEnded)` in `OnAfterRenderAsync(firstRender: true)`. It
    returns `Entered(EntryState, subscription)`, `Removed(previousName)` (the entry went in between:
    show the form with WARN-05) or `Ended`;
  - the entry form passes the same callbacks to `TryEnter` (A4), which on `Entered`, created or not,
    attaches the tab's circuit and subscribes it in its own locked step; the component drops its
    ended-only subscription and shows the entered view.

  A scoped `EntrantPresenceCircuitHandler` (UI, beside CAP-03 A8's `HostPresenceCircuitHandler`, same
  pattern) reports `OnConnectionDownAsync`, `OnConnectionUpAsync` and `OnCircuitClosedAsync` for a
  circuit attached to an entry; the view's `Dispose` detaches and unsubscribes. .NET 10 circuit pause
  (the browser pauses a hidden tab's circuit, CAP-03 Phase 3) ends in `OnCircuitClosedAsync` for the old
  circuit, so the entrant counts as disconnected; on resume the view starts in a new circuit and calls
  `AttachEntry` again, and a failed resume reloads the page (CAP-03 A11), which returns to the entry
  through the cookie. Under the lock each entrant keeps its attached circuits and whether each is
  connected: it is Connected while any of them is, and becomes Disconnected
  (`DisconnectedSince = TimeProvider.GetTimestamp()`, the field CAP-03 Phase 2 already has at
  `RaffleSession.cs:93`) when the last one drops or detaches. Blazor keeps at most 100 disconnected
  circuits, for 3 minutes, by default (External references); when hundreds of phones lock at once the
  oldest are evicted, and an unlocked phone's reconnect is rejected and reloads (CAP-03 A11). No circuit
  option changes.
- **A6 Removal is a one-shot timer per disconnected entrant, guarded by a generation number**
  (PR-DATA-07, PR-INT-06, PR-ARCH-06; CAP-04-BR-06, UC-03, AC-04-19, AC-04-20). When an entrant becomes
  Disconnected in a session with `KeepDisconnectedEntrants` off, the service bumps the entrant's
  disconnect generation and creates `TimeProvider.CreateTimer(callback, (sessionId, entrantId,
  generation), removalDelay, Timeout.InfiniteTimeSpan)`, keeping it on the entrant; a reconnect
  disposes it and bumps the generation again. The callback takes the lock and removes the entrant only
  if it still exists, is still Disconnected and the generation matches; then it raises events after
  the lock. It does not also require `GetElapsedTime(DisconnectedSince) >= removalDelay`: a real timer
  can fire a few milliseconds before the timestamp says the delay is up (the timer and
  `Stopwatch` tick differently), and a check that skips the removal would then leave the entrant in
  for good, with no timer left to try again. The generation already makes every stale timer harmless:
  a timer from an earlier disconnect, or one that fired as the phone came back, finds a newer
  generation or a Connected entrant and does nothing. A few milliseconds early is inside the spec's
  2-second allowance. CAP-03 A9's 15-second sweep is not reused: AC-04-20 wants every host tab updated
  within 2 seconds of the 2 minutes, and a sweep would be up to 15 seconds late. `TimeProvider` timers
  measure elapsed time, so clock changes don't move them, and `FakeTimeProvider.Advance` fires them in
  tests. Ending a session disposes every timer it holds in the same locked step (CAP-03-BR-06). A
  callback catches and logs its own failures; nothing is thrown onto the timer thread. At most one
  timer per disconnected entrant, so 500 per session at worst.
- **A7 Phones subscribe to their own entry; host tabs keep the whole session** (PR-OPS-12; CAP-03 A7,
  CAP-03-BR-09, CAP-04-BR-11). CAP-03's `Subscribe` (`RaffleSessionService.cs:442`) hands each subscriber
  the whole snapshot on every change; 500 phones doing that while 500 people join would be 250,000
  renders. So phones never use it. The session keeps, besides CAP-03's `Subscribers` (host tabs, full
  `RaffleSessionSnapshot`, and ended-only subscribers with a null `OnChanged`), a per-entrant subscriber
  list, filled only by `AttachEntry` and `TryEnter` (A5). Its callback gets an `EntryState` (version,
  session name, entrant name, `HasWon`, `Removed`) and is called only when that entrant changes (a win
  lands, or it is removed) or the session ends. The phone's snapshot is named `EntryState` because
  CAP-03 Phase 2's `EntrantSnapshot` (`RaffleSession.cs:122`) is already the host snapshot's row. Open
  entry forms reuse CAP-03 Phase 2's `SubscribeEnded` (`RaffleSessionService.cs:452`) unchanged. After a
  removal the entered view disposes its entrant subscription, takes `SubscribeEnded` and shows the form
  with WARN-05, as a form does. Ending the session calls every list once. Versions are the session's
  (CAP-03 A7); each view orders callbacks with `SnapshotSequencer`
  (`src/PickAName.Core/Sessions/SnapshotSequencer.cs:9`), which gains an `Accept(long version)`
  overload so an `EntryState` can use it. Host starfield updates stay coalesced by CAP-03's
  `UpdateCoalescer` (250 ms), well inside 2 seconds.
- **A8 A removed device is remembered until the session ends** (CAP-04-BR-07, DEC-08, AE-01's
  `reentry`). Removing an entrant records `RemovedEntries[deviceEntryKey] = previousName` on the
  session. `OpenEntry` for that device returns `Form` with `RemovedPreviousName` set (CAP-04-WARN-05 and
  the name filled in); a successful `TryEnter` from it makes a new entrant (new id, no wins), records
  AE-01 with `reentry = true` and forgets the record. The map goes with the session (CAP-03-BR-06).
- **A9 The server decides the draw at the press, from an injected source** (PR-ARCH-04, PR-ARCH-11,
  PR-TEST-01; CAP-05-BR-01 to BR-04, BR-06, BR-08, CALC-01, DEC-10). `IDrawRandom` (Core,
  `int NextIndex(int count)`) has one production implementation, `CryptoDrawRandom`, which calls
  `RandomNumberGenerator.GetInt32(count)`: a cryptographically strong source that discards and retries
  to avoid modulo bias (External references), so neither the host nor an entrant can predict or steer
  it. It is a singleton in `AddCoreServices`; tests construct the service with a `ScriptedDrawRandom`.
  `DrawPool.Choose(entrants, wins, poolRound, random)` is pure: entrants in join order (`Sequence`, so
  a scripted index means the same person every run); eligible = no win in the current pool round; if
  none is eligible, the pool round goes up by one and everyone is eligible; the winner is
  `eligible[random.NextIndex(eligible.Count)]`. It returns the winner, the pool round,
  `startedNewRound` and `eligibleCount` (for AE-01). The round is CAP-03 Phase 2's `PoolRound` on the
  session and on each `Win`: one name everywhere (the spec's currentRound and roundNumber; AE-01's
  `roundNumber` property keeps the spec's name). `Draw(sessionId, browserCredential)` runs under the
  lock: the credential's hash must be the host's (BR-01), there must be entrants and the draw state
  must be Ready (BR-06); otherwise it returns a refusal and changes nothing, so simultaneous presses in
  two tabs make one win (AC-05-10). A guard test fails if `System.Random` appears under
  `src/PickAName.Core/Sessions/` (PR-TEST-13).
- **A10 The reveal is session state with a landing timer; the winner stays on the server until it
  lands** (CAP-05-BR-07, BR-09, BR-10, DEC-09, DEC-12; PR-DATA-07). A successful `Draw` records the Win
  (`WinId`, entrant, `PoolRound`, draw number, `DrawnAt` as a `TimeProvider.GetTimestamp()` value,
  `Landed = false`), clears the shown win, sets the draw state to Revealing and
  `RevealEndsAt = DrawnAt + revealDuration` (in timestamp ticks), and creates a one-shot landing timer
  for that draw number. CAP-03 Phase 2's `Win(EntrantId, WonAt, PoolRound)`
  (`src/PickAName.Core/Sessions/RaffleSession.cs:141` at `93e9611`) loses `WonAt`, a wall-clock `DateTimeOffset` that
  nothing may time a reveal by, and its `WinnerReveal(EntrantId, Name, StartedAt)` (`:172`) on
  `RaffleSessionSnapshot.Reveal` (`:158`) is deleted: it would put the winner's name in every host snapshot
  at the press. In its place the host snapshot carries a `DrawView`: `DrawState`, `DrawNumber`,
  `RevealEndsAt` (timestamp), `ShownWinnerName` (set only once landed), `CanDraw` (CAP-05-BR-06: entrants, Ready,
  and the post-landing lockout over) and `EveryoneHasWon` (CAP-05-CALC-02 while Ready, for CAP-05-WARN-01). The host screen component runs on
  the server, so it computes the remainder as `TimeProvider.GetElapsedTime(now, RevealEndsAt)` on the
  same clock and tells the starfield to cycle that long; a tab opened mid-reveal does the same and
  lands with the others (AC-05-12). The landing timer takes the lock and, if the session is live,
  still Revealing for that draw number and the Win still exists, marks it landed, sets the shown win
  and Ready, sets `LockedUntil = landing + lockout` (CAP-05-CFG-02, default 2 seconds; CAP-05-BR-13)
  and, when the lockout is above zero, arms a one-shot unlock timer for that draw number that bumps the
  version so every tab re-enables **Show Winner**; `Draw` during the lockout returns `Locked` and
  changes nothing. Then it raises the host snapshot (the overlay everywhere) and the winner's `EntryState`
  (`HasWon = true`). Until then the winner's name is in no snapshot, JS call or page, so nobody can
  read it early from the screen or the network (BR-07). Ending the session disposes both timers (BR-10:
  the end wins). The lockout (CAP-05-DEC-16, confirmed by the stakeholder 2026-12-24) keeps a
  landed winner on screen for at least 2 seconds before anyone can start the next reveal.
- **A11 The starfield gains a reveal; the overlay is Razor text** (CAP-05-BR-07, BR-13, DEC-03, DEC-13,
  DEC-16; NF-ACC-02; PR-SEC-08, PR-UI-08; CAP-03 A13). `starfield.js` (CAP-03 A13's port, whose `init`
  is idempotent and destroys first, with `isRunning()` and `loopCount()` hooks from CAP-03 Phase 3)
  gains the calls below. `destroy` (and so a repeated `init`) also cancels any reveal timers and clears
  the highlight log.
  - One spacing rule over every highlight change: the starfield never changes the highlight within
    400 ms of the previous change; a change asked for sooner is applied at the 400 ms mark. So no area
    changes more than 2.5 times a second, under the limit of three, whatever the server sends, and a
    landing is at most 400 ms late, inside the 2-second rule.
  - `startReveal(durationMs)`: clears any highlight and highlights a randomly chosen star at times
    counted back from the end (end − 400 ms, end − 800 ms and so on, none earlier than 400 ms after the
    clear), so the last step is at least 400 ms before the landing; a mid-reveal tab, given its shorter
    remainder, keeps the same spacing. When the duration runs out without a `land` call, it stops
    cycling and highlights nothing; it waits for the server.
  - `land(winnerName)`: stops cycling and highlights the winner in the old gold style.
  - `stopReveal()`: stops cycling and clears the highlight, for a reveal the server stopped (A13).
  - `clearWinner()`, and read-only test hooks `currentWinner()`, `isRevealing()` and
    `highlightChanges()` (timestamps of the last 50 highlight changes, the clear and the landing
    included).

  Between draws the post-landing lockout (CAP-05-CFG-02, 2 seconds by default; A10) keeps a landed
  winner highlighted for at least that long before the next reveal's clear; with the lockout set to 0
  the spacing rule still holds. `updateNames` keeps working during a reveal (AC-05-21). The overlay is a
  Razor element, `🏆 @name 🏆`, styled by the old site's `.starfield-winner-overlay` rule and its
  1.5-second `winner-pulse` (`archive/original-site:PrizeWinner/wwwroot/app.css`; `position: fixed`, so
  already pinned to the viewport), with `role="status"` so a screen reader announces the winner.

  The host screen calls the starfield only on a change from the last state it rendered, never per
  snapshot: it keeps the last rendered (`DrawState`, `DrawNumber`, `ShownWinnerName`) and compares the
  newer snapshot with it. A new `DrawNumber` in Revealing → `startReveal(remaining)`; Revealing → Ready
  with a `ShownWinnerName` for that draw → `land`; Revealing → Ready for the same `DrawNumber` with no
  name → `stopReveal` (the winner was removed mid-reveal); a shown name → none while Ready →
  `clearWinner`; anything else, such as a newer version from a join with the same draw state, → no
  call. A tab's first render maps from "nothing rendered": Revealing → `startReveal(remaining)`, Ready
  with a name → `land`. The mapping is a small pure class (`StarfieldCalls`, UI) so it is unit-tested.
- **A12 The winner's phone learns at the landing** (CAP-05-BR-09, IF-01, UC-02). `EntryState.HasWon`
  means "this entrant has a landed Win in this session". The landing pushes it to that entrant's
  subscribers only (A7); a phone that was disconnected reads it from `OpenEntry` when it returns
  (AC-05-07); nothing is pushed at the press. Earlier wins stay through later draws and rounds.
- **A13 Removing an entrant removes their wins** (CAP-05-BR-11, UC-03, CALC-02; CAP-04-UC-03). The
  removal in A6 deletes the entrant's wins in the same locked step. If one is the shown win, it is
  cleared (overlay and highlight go, AC-05-17); if one is the Revealing draw, the draw state returns
  to Ready and the landing timer is disposed (the host tabs call `stopReveal`, AC-05-18); if the
  removed entrant is an earlier winner, the overlay stays (UC-03 2.alt.1, AC-05-28). `EveryoneHasWon` is
  recomputed from the remaining entrants (AC-05-20). Nothing is redrawn.
- **A14 Activity events** (CAP-03 A14; PR-OPS-06, PR-OPS-07, PR-SEC-12, PR-TEST-16; CAP-04-AE-01,
  CAP-05-AE-01, CAP-04-DEC-13, CAP-05-DEC-14). CAP-03 Phase 2's `SessionActivity`
  (`src/PickAName.Core/Sessions/SessionActivity.cs:10`) records through `IActivityRecorder`
  (`src/PickAName.Core/Telemetry/ActivityRecorder.cs:28`), whose real
  implementation handles the master switch, the trace id and swallowed failures, and whose fake
  (`tests/PickAName.Tests/TestHelpers/FakeActivityRecorder.cs`) the tests use. It gains
  `EntrantJoined` (Create: sessionId, entrantCount, reentry) and `WinnerDrawn` (Create: sessionId,
  roundNumber, drawNumber, eligibleCount, entrantCount, startedNewRound), recorded after the lock is
  released, on success only. No entrant name, session name, credential or device key in any value.
  Returns to an entry, refusals, removals and landings record nothing. CAP-03's AE-02 and AE-03
  `winCount` counts landed wins only: a reveal cut off by the end never landed (CAP-05-BR-10), and a
  removed entrant's wins are gone (CAP-05-BR-11); CAP-03 Phase 2 counts `Wins.Count`
  (`src/PickAName.Core/Sessions/RaffleSessionService.cs:502` in `EndLocked` for the events,
  `src/PickAName.Core/Sessions/RaffleSession.cs:88` for the snapshot, at `93e9611`), which Phase 3 changes to the
  landed count; `EntryState.HasWon` comes from `HasWonLocked` (`RaffleSessionService.Entry.cs:543`), which
  Phase 3 changes to landed wins only.
- **A15 Configuration** (CAP-04-CFG-01, CFG-02, CAP-05-CFG-01; CAP-03 A15). `RaffleSessionOptions`
  (section `RaffleSessions`) gains `EntrantRemovalDelaySeconds` 120 [30, 1800], `MaxEntrantNameLength`
  30 [10, 60] and `RevealDurationSeconds` 3 [1, 10], validated at startup like CAP-03's. WARN-02 shows
  the configured length. WARN-05 shows the delay through `RemovalDelayText.Format`: a whole number of
  minutes as "N minutes" ("1 minute" for one), anything else as "N seconds".
- **A16 Connection loss on the phone, and the name travels with the submit** (CAP-04-BR-13, UC-01
  4.exc.6, UC-02 1.exc.1; AC-04-27, AC-04-28; CAP-03 A11). CAP-04-WARN-06 has the same text as
  CAP-03-WARN-05. On the entered view it shows over the page through CAP-03 A11's `ReconnectModal`,
  with **Reload** once reconnecting fails. On the entry form the spec puts it beside **Join Session**
  and keeps the typed name. While the circuit is down no click reaches the server, so this happens in
  the browser: CAP-03 A11's `ReconnectModal.razor.js` also sets `document.body.dataset.connection` to
  `down` while disconnected, retrying or paused, to `failed` on failed or resume-failed (CAP-03 Phase 3's
  .NET 10 states), and to `up` otherwise; the entry form has a `data-testid="offline-note"` element with
  the WARN-06 text beside the button and a `data-offline-inline` marker on its root; CSS shows the note
  and disables the button under `body[data-connection=down]`; and the modal's JS skips its own dialog
  for the down states while a `[data-offline-inline]` element is on the page (it still shows the failed
  states with **Reload**).

  A name typed or changed while the circuit is down sends no `change` event the server ever sees, so a
  bound value would be stale after the reconnect. So the form doesn't rely on binding: it registers a
  custom event type, `joinsubmit` (`registerCustomEventType` over the browser's `submit`, in a JavaScript
  initializer, `wwwroot/PickAName.UI.lib.module.js`, `afterWebStarted(blazor)`, so it is registered
  before any interactive component renders), whose event arguments read the input's current value in the browser at the
  moment of the submit (`JoinSubmitEventArgs { Name }`). The handler passes that value to `TryEnter`. The
  input stays in the DOM untouched, so the typed text is kept, and whatever is in the field when the
  entrant presses **Join Session** after the reconnect is what is entered.
- **A17 Test endpoints** (PR-TEST-11, PR-TEST-14; `src/PickAName.UI/Endpoints/TestEndpoints.cs`). All are
  Development only and check again in each handler. `POST /api/test/sessions/{id}/entrants`
  (`TestEndpoints.cs:42`) keeps its one-name body (`AddEntrantRequest(string? Name)`, `:84`), which
  CAP-03 Phase 3's tests use, and also takes `{ names: [...] }` or `{ count: n }`; it calls `TryEnter`
  once per name with a fresh random credential and a synthetic presence that never disconnects, so
  seeded entrants are Connected and never removed. It answers 409 for a full session as today, and 422
  with the outcome for a name refusal (every name is tried; the body lists `entered` and `refused`,
  and `entrantId` is the first entered, as the one-name body always answered). `POST /api/test/sessions/{id}/remove-disconnected` removes, now,
  every Disconnected entrant of a session that doesn't keep them, as if CAP-04-CFG-01 had passed (the
  same code path as A6's callback). CAP-03 Phase 3's `GET /api/test/sessions/{id}` gains entrant
  connected flags, wins (entrant name, pool round, draw number, landed), `PoolRound`, the draw state,
  the lockout and the revealing winner's name; it lets E2E wait for a phone to show as disconnected,
  assert "no win recorded" and steer A13's tests without a random-number seam. CAP-03's
  `reset-sessions` (`:21`) clears everything; it ends nothing and raises no events, so it disposes the
  timers itself.
  **Pre-build review Phase 1 (M1):** CAP-03 Phase 3 owns `GET /api/test/sessions/{id}`. Phase 1 adds a
  separate Development-only `GET /api/test/sessions/{id}/entrants` answering
  `[{ "entrantId": "…", "name": "Sam", "connected": true, "hasWon": false }]` in join order (404 for an
  unknown or ended session); Phase 2's E2E waits for a phone to show as disconnected read it. Phase 3
  adds wins, `PoolRound`, the draw state, the lockout and the revealing winner's name to whichever
  endpoint its pre-build review picks. **Pre-build review Phase 3 (m5):** a new `GET /api/test/sessions/{id}/draw`
  (`DrawTestEndpoints.cs`); its shape is in Phase 3's checklist. Ids, not names: names come from the
  entrants endpoint.
- **A18 Load-test a full session before cutover** (PR-OPS-12, PR-BIZ-04; CAP-03-CFG-02; the CAP-03
  plan's Risks row "500 entrant circuits on 0.5 vCPU / 1 GiB"). `tools/load/PickAName.LoadTest/` is a
  small console on Microsoft.Playwright that runs everything in one process on one machine, so every
  time it measures is on one clock: it opens the target's home page as the host, creates a session
  (keep-on) and keeps that host page open; then it opens N phones and enters N names (`load-1` …
  `load-500`), recording when each Join was pressed and, through an exposed binding on the host page,
  when each name first appeared in `starfield.currentNames()`. Phones are kept light: browser contexts
  spread over a few Chromium processes started with `--renderer-process-limit`, images and fonts
  blocked, each page doing nothing after its entry but holding its circuit. The tool reports the 50th,
  95th and maximum entry-to-host times, circuit errors, and its own machine's memory, and stops adding
  phones before that machine runs short (reporting how many it reached). It runs on the operator's
  machine (about 32 GB of memory for 500 light pages; measure on the first run). If that machine can't
  reach 500, the fallback is one GitHub-hosted larger runner (a 16-core, 64 GB Linux runner, billed per
  minute: a few dollars a run), which the repository owner has to enable first; the workflow
  `.github/workflows/load-test.yml` (`workflow_dispatch` only, never on push) exists for that case. Server
  side, the operator reads the container app's CPU and memory in the Azure portal (the app's Metrics
  page, or Application Insights' performance counters) for the run's time window, by hand; no CLI
  login is part of the tool. Pass: entries on the host within 2 seconds at the 95th percentile, no
  circuit errors, memory under 75% of 1 GiB and CPU under 80%. Phase 4 adds a `--draw` option: after the
  entries, press **Show Winner** and time the landing with 500 names. If it fails, the fix is a size
  change in `infra/modules/web-app.bicep:36-37`, with its cost put to the stakeholder first (PR-BIZ-04).
- **A19 Principles check** (README; PR-AI-25, PR-SEC-11). No principle forbids what CAP-04 or CAP-05
  require. NF-SEC-11 and PR-SEC-11 require a human check and a per-source rate limit on every public
  submission. **(decided 2026-12-22)** **Join Session** gets neither for now: the stakeholder extended
  the NF-SEC-11 exception (CAP-03-DEC-10, Create Session) to Join Session, recorded as CAP-04-DEC-16
  and in `docs/specs/cross-cutting-concerns.md`. The session's own bounds hold instead: 500 entrants,
  one entry per browser, unique names, and sessions that end; a per-address limit would block the
  normal case, a venue's attendees sharing one public address on its Wi-Fi. Everything else stands as
  CAP-03 A20 left it: PR-DATA-07 (timers on `TimeProvider`), PR-ARCH-01 to 07, 09 and 11, PR-SEC-05,
  06, 08, 10 and 12, and every UI, OPS, DEL, BIZ and TEST rule.

## Phases

### Phase 1 — The entry engine

Before building, run one clean-context review of this phase against the code as it stands then.
That review re-checks the reconcile list below against CAP-03 Phase 2 as it was finally built.

Needs: CAP-03 Phase 2 (the store, the service, snapshots, `Subscribe` and `SubscribeEnded`,
`SnapshotSequencer`, `RaffleSessionOptions`, `SessionActivity` and `IActivityRecorder`, the test
endpoints).

**Reconcile with CAP-03 Phase 2** (on `main` since `8eeedb0`):
- [x] The phone's snapshot is `EntryState` (A7); `EntrantSnapshot(EntrantId, Name, IsConnected)`
      (`src/PickAName.Core/Sessions/RaffleSession.cs:122`) stays the host snapshot's row, unchanged.
- [x] `Entrant.DeviceCredentialHash` (`RaffleSession.cs:88`, a plain SHA-256 of the cookie) becomes
      `DeviceEntryKey`, the per-session key (A2).
- [x] `Entrant` (`RaffleSession.cs:81`) keeps `EntrantId` (GUID), `Name`, `IsConnected` and
      `DisconnectedSince`, and gains `Sequence`, `NameKey`, `DeviceEntryKey`, the attached circuits, the
      removal timer and its generation, `JoinedAt` (data entity Entrant).
- [x] Open entry forms use the existing `SubscribeEnded` (`RaffleSessionService.cs:452`, the ended-only
      `SessionSubscriber` with a null `OnChanged`); no second ended-only mechanism.
- [x] `SnapshotSequencer` (`src/PickAName.Core/Sessions/SnapshotSequencer.cs:16` has
      `Accept(RaffleSessionSnapshot)`) gains `Accept(long version)` for `EntryState` (A7), with a test.
- [x] `SessionActivity` keeps recording through `IActivityRecorder`; tests use
      `FakeActivityRecorder` (`tests/PickAName.Tests/TestHelpers/FakeActivityRecorder.cs`) (A14).
- [x] `TryAddEntrant` (`RaffleSessionService.cs:367`) and `SetEntrantConnected` (`:404`) go, with
      `AddEntrantOutcome` and `AddEntrantResult` (`src/PickAName.Core/Sessions/SessionResults.cs:62`,
      `:70`), once nothing uses them. Their callers move to `TryEnter` (or presence), through a new
      seeding helper `SessionFixture.Enter(sessionId, name, credential = null)` (fresh credential when
      none is given, `tests/PickAName.Tests/TestHelpers/SessionFixture.cs`):
      - `tests/PickAName.Tests/Sessions/RaffleSessionServiceTests.cs`: `:306` (`AC_03_25_…`), `:457-458`
        and `:470-471` (`AC_03_21_…`: the late entrant becomes `TryEnter` → `Ended`), `:486` and `:489-491`
        (`CAP_03_BR_11_The501stEntrantIsRefused`: 501 distinct credentials, the 501st → `Full`),
        `:509` and `:512` (`TheEntrantLimitFollowsConfiguration`), `:529`, `:538` and `:548-549`
        (`AChangeSendsEverySubscriberAHigherVersion`, the IF-03 connect and disconnect check: its
        equivalent attaches a circuit and calls `EntrantCircuitDown` / `EntrantCircuitUp`, and the
        unknown-entrant case becomes an unknown circuit that changes nothing), `:573-575`
        (`AddingAnEntrantToAnEndedOrUnknownSessionIsRefused` → `Ended`), `:589`, `:608`, `:627`.
      - `tests/PickAName.Tests/Sessions/SessionActivityTests.cs:22-23` and `:33`.
      - `tests/PickAName.Tests/Sessions/RaffleSessionExpiryTests.cs:48`.
      - `src/PickAName.UI/Endpoints/TestEndpoints.cs:58-63` (A17).
- [ ] `RaffleSessionServiceTests.cs:44` (`AC_03_01_…`) asserts `Assert.IsNull(created.Reveal)`; it moves to
      Phase 3's `DrawView` (Ready, no shown winner) when `Reveal` is deleted there.

**Work:**
- [x] `src/PickAName.Core/Sessions/EntrantName.cs` (A3): `Prepare`, returning the kept text and its
      length in text elements; `IsEmpty`; `Key` (CAP-04-CALC-01, BR-01, BR-02), with the generated
      full case-fold table `Sessions/CaseFoldFull.cs`.
- [x] `Sessions/DeviceEntryKey.cs` (A2): `For(sessionId, credential)`, SHA-256 of
      `"{sessionId}:{credential}"`, base64url. Never logged.
- [x] `RaffleSession` gains the by-name-key and by-device-key dictionaries, `RemovedEntries` (A8), the
      entrant sequence and the per-entrant subscriber lists (A7). The host snapshot keeps CAP-03's
      entrant rows and count.
- [x] `Sessions/EntryState.cs` (A7): version, session name, entrant name, `HasWon` (false until
      Phase 3).
- [x] `Sessions/RaffleSessionService.Entry.cs` (A1, A4, A5, A6, A8):
      - `OpenEntry(sessionId, browserCredential)` → `Ended`, `Host`, `Entered(EntryState)` or
        `Form(sessionName, removedPreviousName)` (CAP-04-UC-01 1.alt.1 to 1.alt.3 and 1.exc.1, UC-02).
        Read-only: it attaches nothing.
      - `TryEnter(sessionId, browserCredential, rawName, circuitId, onChanged, onEnded)` (A4), with
        outcomes `Entered` (with `Created`, the `EntryState` and the subscription), `Empty` (WARN-01),
        `TooLong` (WARN-02 with the configured number), `NameTaken` (WARN-03), `Full` (WARN-04), `Ended`
        and `HostCannotEnter`; it attaches and subscribes the tab on `Entered`, created or not; AE-01 on
        `Created` only.
      - `AttachEntry(sessionId, browserCredential, circuitId, onChanged, onEnded)` (A5) →
        `Entered(EntryState, subscription)`, `Removed(previousName)` or `Ended`, attaching and
        subscribing in one locked step.
      - `EntrantDetached`, `EntrantCircuitDown`,
        `EntrantCircuitUp` and `EntrantCircuitClosed` (A5): a reconnect stops the removal timer and
        bumps the generation (CAP-04-UC-02 step 2, UC-03 1.alt.2); the last drop starts it in a
        keep-off session (A6).
      - The removal callback and `RemoveDisconnectedNow(sessionId)` (A6, A17) share one private
        `Remove` that frees the name and the place, records `RemovedEntries`, disposes the timer and
        notifies the host and that entrant's subscribers (CAP-04-UC-03, BR-11). Phase 3 adds the wins.
      - Ending a session, by every CAP-03 path (host end, replace, expiry), disposes its removal timers
        and calls the per-entrant subscribers as it calls CAP-03's.
- [x] `Sessions/RaffleSessionOptions.cs` (CAP-03 Phase 2): `EntrantRemovalDelaySeconds` and
      `MaxEntrantNameLength` (A15), defaults in `src/PickAName.UI/appsettings.json`;
      `Sessions/RemovalDelayText.cs` (A15).
- [x] `Sessions/SessionActivity.cs` (CAP-03 Phase 2): `EntrantJoined` (A14).
- [x] `src/PickAName.UI/Endpoints/TestEndpoints.cs` (A17): the entrants endpoint through `TryEnter`
      (one name, names or a count), `remove-disconnected`, and `GET /api/test/sessions/{id}/entrants`
      (pre-build review M1: CAP-03 Phase 3 owns `GET /api/test/sessions/{id}`; Phase 1 doesn't add it);
      `reset-sessions` disposes timers. The CAP-04 endpoints live in
      `src/PickAName.UI/Endpoints/EntryTestEndpoints.cs`, mapped from one line in `TestEndpoints.cs`.
- [x] Test data reset: no tables; `reset-sessions` covers entrants and timers.
- [x] Nothing in UI calls the new operations yet, apart from the test endpoints (ships dark,
      PR-DEL-12).

**Unit tests** (`tests/PickAName.Tests/Sessions/`, `FakeTimeProvider` from
Microsoft.Extensions.TimeProvider.Testing 10.3.0, already pinned at `Directory.Packages.props:36`;
expected values from the spec or hand arithmetic, never from running the code):
- [x] `EntrantNameTests.AC_04_04_SpacesAreTrimmedAndRunsCollapsed` ("  Sam   Lee " → "Sam Lee", length 7) — AC-04-04, CALC-01.
- [x] `EntrantNameTests.AC_04_05_EmptySpacesAndInvisibleNamesAreEmpty` (null, "", "   ", a tab and a
      line break, U+200B alone, U+200B + space + U+2060, U+3164, U+2800) — AC-04-05.
- [x] `EntrantNameTests.AC_04_06_LengthIsCountedInUserPerceivedCharacters` (30 "é" each written as e +
      U+0301: 30; "👩‍👩‍👧 Mia": 5; "👍🏽": 1) — AC-04-06, CALC-01 step 4.
- [x] `EntrantNameTests.CALC_01_LineBreaksTabsAndControlsAreHandled` ("Sam", tab, "Lee" and "Sam",
      CR LF, "Lee" → "Sam Lee"; "Sa", U+0007, "m" → "Sam") — CALC-01 step 1.
- [x] `EntrantNameTests.AC_04_07_CaseIsIgnored` (Sam, sam, SAM; "ΟΔΥΣΣΕΥΣ" and "οδυσσευς"; "STRASSE",
      "Straße" and "STRAẞE"; "ﬁona" and "FIONA") — AC-04-07, DEC-02, CALC-01 step 6.
- [x] `EntrantNameTests.CALC_01_FormatCharactersAreIgnoredInTheKey` ("Sam" and "Sa" + U+200B + "m";
      "Sam" and "Sam" + U+2060) — CALC-01 step 6.
- [x] `EntrantNameTests.AC_04_08_AccentFormsMatch` ("José" with é as one character; "JOSÉ" with E +
      U+0301) — AC-04-08.
- [x] `EntrantNameTests.NearMissesDoNotMatch` ("Jose"/"José", "Sam Lee"/"SamLee", "Sam"/"Sam1") — PR-TEST-04.
- [x] `EntrantNameTests.AC_04_11_NoWordListIsApplied` — AC-04-11, DEC-03.
- [x] `GlobalizationGuardTests.NoProjectRunsInvariantGlobalization` and `TheGuardCatchesIt` (scans every
      `*.csproj`, `Directory.Build.props`, `Directory.Build.targets` and `src/PickAName.UI/Dockerfile` for
      `InvariantGlobalization` and `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT`; a scan floor and a planted
      violation, PR-TEST-12) — A3.
- [x] `EntryServiceTests.AC_04_03_AnEntryIsConnectedAndReachesHostSubscribers` (count 1, the name in
      the host snapshot, version raised, host callback called once) — AC-04-03, BR-11.
- [x] `EntryServiceTests.AC_04_05_06_RefusalsShowTheSpecTextAndMakeNothing` (exact WARN-01 and WARN-02
      text, the latter with 30; count 0; no host callback; no AE-01) — AC-04-05, AC-04-06, PR-TEST-03.
- [x] `EntryServiceTests.AC_04_07_09_ATakenNameIsRefused` (a connected "Sam"; a disconnected "Sam" in a
      keep-on session) — AC-04-07, AC-04-09, BR-02.
- [x] `EntryServiceTests.AC_04_10_TwoDevicesRacingForOneNameMakeOneEntry` (two threads, 1,000
      iterations: exactly one `Entered` and one `NameTaken` each time) — AC-04-10.
- [x] `EntryServiceTests.AC_04_12_ADeviceReturnsToItsEntry` (`OpenEntry` gives `Entered` with the same
      name; count unchanged) — AC-04-12, UC-02.
- [x] `EntryServiceTests.AC_04_13_ASecondSubmissionFromTheSameDeviceReturnsTheFirstEntry` (the same
      name, then a different one: one entrant, `Created = false`, one AE-01, and the second tab's
      circuit attached to the entry) — AC-04-13, BR-03, A5.
- [x] `EntryServiceTests.AC_04_14_AnotherDeviceCannotReachAnEntryByName` — AC-04-14.
- [x] `EntryServiceTests.AC_04_15_The500thEntryIsTheLast` (499 entrants: the next is entered; 500: the
      next is refused with WARN-04, count 500) — AC-04-15, BR-04, CAP-03-BR-11.
- [x] `EntryServiceTests.AC_04_16_RacingEntriesNeverPassTheLimit` (499 entrants, two threads) — AC-04-16.
- [x] `EntryServiceTests.AC_04_17_AFullSessionLetsItsEntrantsReturn` — AC-04-17.
- [x] `EntrantPresenceTests.AC_04_18_AKeepOnSessionNeverRemoves` (disconnected, `Advance(1 hour)`:
      still entered, in the count and the names; a reconnect gives `Entered`) — AC-04-18, BR-05.
- [x] `EntrantPresenceTests.AC_04_19_AReconnectAt1m59KeepsTheEntrantAndRestartsTheTimer` (down, 1:59,
      up, down, 1:59: still entered; one more second: removed) — AC-04-19, BR-06.
- [x] `EntrantPresenceTests.AC_04_20_TwoMinutesDisconnectedRemovesAndFreesTheName` (present at
      1:59.999; removed at 2:00, count down, name gone, host callback raised; another device's "Sam" is
      entered) — AC-04-20, BR-06, BR-11.
- [x] `EntrantPresenceTests.AC_04_21_ARemovedDeviceSeesItsNameAndReentersAsNew` (`OpenEntry` → `Form`
      with "Sam"; `TryEnter` → a new entrant id; AE-01 with reentry = true) — AC-04-21, BR-07.
- [x] `EntrantPresenceTests.AC_04_31_TheDelayFollowsConfiguration` (300 s: back at 4:00 still entered;
      WARN-05 says "5 minutes") — AC-04-31, CFG-01.
- [x] `EntrantPresenceTests.OneConnectedTabKeepsTheEntrantConnected` (two circuits, one down for 10
      minutes) and `LeavingTheEnteredViewCountsAsADisconnect` — A5.
- [x] `EntrantPresenceTests.AcrossTheFallBackHourTheDelayIsStillTwoMinutes` (America/Chicago,
      2026-11-01 at 01:59 local, PR-TEST-04) — BR-06.
- [x] `EntrantPresenceTests.TheRemovalTrustsTheGenerationNotTheClock` (the callback invoked directly
      at 1:59.990 with the current generation removes the entrant, as a timer firing a little early
      would; invoked with an earlier generation, or after a reconnect, it does nothing) — A6, BR-06.
- [x] `EntrantPresenceTests.EndingTheSessionDisposesRemovalTimers` (host end, then `Advance(5 minutes)`:
      no callback, no exception, nothing raised) — A6, CAP-03-BR-06.
- [x] `EntryConcurrencyTests.RemovalRacingReconnectIsConsistent` (at 2:00 the timer and
      `EntrantCircuitUp` race, many iterations: either entered and Connected with no removal raised, or
      removed with the reconnect ignored; never both) — A1, A6.
- [x] `EntryServiceTests.AC_04_23_TheHostBrowserCannotEnterItsOwnSession` (`OpenEntry` → `Host`;
      `TryEnter` → `HostCannotEnter`, count 0) — AC-04-23, BR-09.
- [x] `EntryServiceTests.AC_04_24_AHostOfAnotherSessionCanEnter` — AC-04-24, DEC-12.
- [x] `EntryServiceTests.AC_04_25_26_EndedOrUnknownSessionsTakeNoEntries` (never existed; ended by the
      host, replaced, expired; `TryEnter` after the end → `Ended`, nothing created) — AC-04-25, AC-04-26, BR-10.
- [x] `EntrySubscriptionTests.AnEntrantHearsOnlyItsOwnChangesAndTheEnd` (100 entrants subscribed;
      another joins: no entrant callback; one is removed: only its own; the session ends: each once) — A7.
- [x] `EntrySubscriptionTests.AnOpenFormHearsTheEnd` — A7, CAP-03-IF-02.
- [x] `EntrySubscriptionTests.AttachEntryAttachesAndSubscribesInOneStep` (`Entered` with the state and a
      live subscription; an entry removed just before → `Removed` with the name, nothing attached; an
      ended session → `Ended`; a removal right after the attach is heard by that subscriber) — A5, m1.
- [x] `SnapshotSequencerTests.AcceptByVersionDropsOlderAndEqualVersions` — A7.
- [x] `EntrantNameTests.LoneSurrogatesAreDroppedNeverThrown` ("Sam" + a lone high surrogate → "Sam"; a
      lone low surrogate alone → empty) and `CaseIsFoldedPerRune` (Deseret "𐐀" and "𐐨" share a key) — A3.
- [x] `SessionActivityTests.AC_04_30_EntrantJoinedIsRecordedOnceWithoutNames` (a fake recorder: exact
      properties; no name, credential or key in any value; refusals, a return and a removal record
      nothing) — AC-04-30, DEC-13.
- [x] `RaffleSessionOptionsTests`: 29, 30, 1800, 1801 seconds; 9, 10, 60, 61 characters — CFG-01, CFG-02.
- [x] `RemovalDelayTextTests` (30 → "30 seconds", 60 → "1 minute", 90 → "90 seconds", 120 →
      "2 minutes", 1800 → "30 minutes") — A15, WARN-05.
- [x] `DeviceEntryKeyTests.KeysDifferPerSessionAndNeverContainTheCredential` — A2.

**Pre-build review (2026-12-22):**
- [x] M1: `GET /api/test/sessions/{id}/entrants`, Development only, answers
      `[{ "entrantId", "name", "connected", "hasWon" }]` in join order, 404 for an unknown or ended
      session; Phase 2's E2E waits read it (`EntrantsTakeANameANameListOrACount`).
- [x] M2: entrant presence calls take `(sessionId, entrantId, circuitId)`; entrant circuits have their own
      index in the store, never the host circuit map, and `HostCircuitClosed` is a no-op for them
      (`EntrantPresenceTests.HostCircuitCallsIgnoreEntrantCircuits`); an ended, replaced, expired or
      reset session leaves no entrant circuits, removed entries or timers
      (`EntrantPresenceTests.AnEndedOrResetSessionLeavesNoEntrantStateBehind`, CAP-03-BR-06).
- [x] m1: `EntryState` carries `Removed`.
- [x] m2: `SessionFixture` takes `removalDelaySeconds` and `maxEntrantNameLength`, defaulting to
      `RaffleSessionOptions`' own defaults.
- [x] m3: `SessionTestEndpointsTests` covers the `{ names }` and `{ count }` bodies, 422, 409,
      `remove-disconnected`, `reset-sessions` disposing timers, the Development-only routes and
      `TryEnter` → `Ended` answering 404. Seeded entrants attach on a synthetic circuit
      `test-<32 hex digits>` (`EntryTestEndpoints.NewSeedCircuitId`), which never disconnects.
- [x] m4: `GlobalizationGuardTests` also rejects `-alpine` and plain `-chiseled` base image tags
      (`-chiseled-extra` is allowed).
- [x] m5: a repeat `TryEnter` or `AttachEntry` from the same circuit replaces that circuit's
      subscription on the entry (`EntrySubscriptionTests.ARepeatFromTheSameCircuitReplacesItsSubscription`).

**Integration tests:**
- [x] None: there is no SQL Server.

**End-to-end tests:**
- [x] None: no screen reaches the new operations yet (PR-TEST-09, the change has no surface).

**Users see:** nothing. **Verify:** on the local stack, `POST /api/test/sessions/{id}/entrants` with
`{ "names": ["Sam", "sam"] }` reports one entered and one refused, the one-name body
`{ "name": "Ana" }` still works, and `GET /api/test/sessions/{id}/entrants` lists the entrants.

### Phase 2 — The entrant's phone

Before building, run one clean-context review of this phase against the code as it stands then.

Needs: Phase 1; CAP-03 Phase 3 (`Join.razor`, `HostBrowser`, `CircuitIdentity`, `HostScreen.razor`,
`ReconnectModal`, `HostPresenceCircuitHandler`, `GET /api/test/sessions/{id}`, the second-browser-context
helper, the E2E page objects).

- [x] `src/PickAName.UI/Components/Sessions/EntrantView.razor` replaces CAP-03's
      `EntrantPlaceholder.razor` in `Join.razor`'s entrant branch (CAP-03 A6). Prerender shows
      "Connecting…" only (UI table); once interactive it calls `OpenEntry` with `HostBrowser`'s
      credential and shows one of:
      - the entry form: "Session: <name>" when named (AC-04-01, AC-04-02), "Join a session by entering
        your name:", a form with a `MudTextField` labelled **Your name** (PR-UI-12) and **Join Session**
        (UI table); the field has no `maxlength` (A3). *Built:* `TryEnter` is one synchronous locked
        step, so the handler can't run twice at once and there is no wait to show progress for; a second
        submit returns the entry already made (BR-03), so no disabled or progress state was added. The
        form submits through the `joinsubmit` custom event, whose arguments carry the field's current
        value read in the browser (A16), and the handler passes that value to `TryEnter`; the field's
        binding is for display only. WARN-01 to 03 under the field and WARN-04 beside the button, with
        the typed text kept (PR-UI-03, NF-ERR-03); WARN-05 above the form, with the old name filled in,
        after a removal (BR-07); the offline note (A16). It subscribes with `SubscribeEnded` and shows
        CAP-03-WARN-04 in place of the form when the session ends (4.exc.5, AC-04-26); a `TryEnter` that
        returns `Ended` does the same. It passes its circuit id from `CircuitIdentity` and its
        callbacks to `TryEnter`; on `Entered` (created or not) the tab is attached and subscribed in
        that one call (A5), so the component disposes its ended-only subscription and shows the entered
        view.
      - the entered view: "Session: <name>" when named, "You've been entered with the name:", the name
        as a heading, and no other control (BR-08, AC-04-22). In `OnAfterRenderAsync(firstRender: true)`
        it calls `AttachEntry` (A5); on `Removed` it shows the form with WARN-05. It orders callbacks
        with `SnapshotSequencer.Accept(long)`, shows CAP-03-WARN-04 on `Ended`, and when its entrant is
        removed it disposes the entrant subscription, takes `SubscribeEnded` and shows the form with
        WARN-05 and the old name (A7). It detaches and unsubscribes in `Dispose`; after a .NET 10
        circuit resume it attaches again (A5).
      - CAP-03-WARN-04 for an ended or unknown session (BR-10, AC-04-25).

      Each element a test drives has a `data-testid` (`entry-form`, `entrant-name-input`,
      `join-button`, `name-error`, `entry-error`, `removed-notice`, `entered-view`, `entered-name`,
      `offline-note`). Delete `EntrantPlaceholder.razor`.
- [x] `wwwroot/PickAName.UI.lib.module.js` (A16): `afterWebStarted(blazor)` registers `joinsubmit`;
      `Components/Sessions/JoinSubmitEventArgs.cs` and its `[EventHandler]` registration, on a class that
      must be named `EventHandlers` (docs/dev/ui-gotchas.md, Custom Events). The same file stops the
      browser's own submit of a `form[data-join-form]` in a capture listener: with the connection down,
      Blazor's `:preventDefault` doesn't act and the form was posted as a GET, reloading the page and
      losing the typed name (found by hand, 2026-12-22).
- [x] `src/PickAName.UI/Security/EntrantPresenceCircuitHandler.cs` and a scoped `EntrantPresence` holder
      (the attached session and entrant), registered beside CAP-03's handler in `Program.cs`; the
      circuit id comes from CAP-03 Phase 3's `CircuitIdentity` (A5).
- [x] `ReconnectModal.razor.js` (CAP-03 A11 and Phase 3's pause and resume states): sets
      `document.body.dataset.connection` to `down`, `failed` or `up`, and skips its dialog for the down
      states while a `[data-offline-inline]` element is on the page; `wwwroot/app.css` shows
      `.offline-note` and sets `pointer-events: none` on `[data-testid=join-button]` under
      `body[data-connection=down]` (A16). That stops taps only; Enter in the field still submits, which
      can't reach the server and is harmless (pre-build review Phase 2).
- [x] The host screen needs no change: CAP-03 Phase 3 already re-renders the count and the starfield
      from the host snapshot, and Phase 1 raises it for entries and removals (BR-11).
- [x] Every message is the spec's text (CAP-04-WARN-01 to 06, CAP-03-WARN-04), beside its control
      (PR-UI-03).
- [x] Load-test tool (A18): `tools/load/PickAName.LoadTest/` (a console on Microsoft.Playwright
      1.51.0, pinned at `Directory.Packages.props:66`) that creates its own session, holds the host page
      and N light phones in one process, and reports entry-to-host times and its own memory;
      `tools/load/README.md` (how to run it, the machine it needs, how to read the container's CPU and
      memory in the Azure portal for the run's window, and why it stays out of the solution and the CI
      filter); `.github/workflows/load-test.yml` (`workflow_dispatch` with `url` and `phones` inputs,
      one larger runner, for when the operator's machine can't reach 500).
- [x] Test data reset: no tables.

**Pre-build review Phase 2** (2026-12-22; Spec corrections):
- [x] M1: CAP-03's private `CircuitConnection` moved to `tests/PickAName.E2ETests/Fixtures/CircuitConnection.cs`
      with `RestoreAsync()`; `HostSessionTests` uses it; AC_04_27, AC_04_28 and the reconnect half of
      AC_04_21 restore while Blazor is still retrying.
- [x] M2: `TestApi.EntrantsAsync`, `EntrantNamesAsync` and `ExpectEntrantConnectedAsync` read
      `GET /api/test/sessions/{id}/entrants`; AC_04_20, AC_04_21 and AC_04_27 use them.
- [x] M3: `AC_04_12_AReconnectAndACircuitResumeKeepTheEntry`. Pause and resume first, then drop and
      restore: a circuit that has reconnected can't then be resumed in Blazor 10 (on the host screen
      too; docs/dev/e2e-tests.md).
- [x] M4: CAP-03's E2E tests and `JoinPage` point at `entry-form` and its `session-name`
      ("Session: <name>"); the `.entrant-placeholder` CSS rule is gone.
- [x] M5: the load tool uses one context per phone browser and clears its cookies once each phone's
      circuit has started; memory measured on the first run and written in `tools/load/README.md`,
      with the Playwright install step. It is built by hand, not by `verify` (README says why).
- [x] Minor: pure `EntrantViewState` and `JoinSubmitEventArgs.NameToEnter`; the form uses
      `@onjoinsubmit:preventDefault` and `createEventArgs` finds the `<input data-join-name>`; AC_04_03
      and AC_04_27 check the address is unchanged after a submit; CSS uses `pointer-events` only;
      `AttachEntryOutcome.NoEntry` shows the plain form; `NewPhoneAsync` sets 390 × 844; the stale
      `PlaywrightTestBase.cs:29` citation fixed.

**Unit tests:**
- [x] `EntrantViewStateTests` for the small pure mapping from `OpenEntry` and `TryEnter` results to what
      the view shows and where each message goes (under the field, beside the button, above the form,
      in place of the form) — AC-04-05, AC-04-06, AC-04-07, AC-04-15, AC-04-21, AC-04-26. The rules
      themselves are Phase 1's.
- [x] `JoinSubmitEventArgsTests`: the handler uses the event's `Name`, not the bound value, when they
      differ (the edit made while disconnected) — AC-04-27, A16.

**Integration tests:**
- [x] None: there is no SQL Server.

**End-to-end tests** (`tests/PickAName.E2ETests/Tests/EnterRaffleTests.cs`, page object
`PageObjects/EntryPage.cs`). The test's own context is the host browser. Each phone is a new browser
context from CAP-03 Phase 3's second-browser-context helper, `NewDeviceAsync()`
(`tests/PickAName.E2ETests/Fixtures/PlaywrightTestBase.cs:49`), given a 390 × 844 viewport by a thin
`NewPhoneAsync()` wrapper (`:62`, which calls `SetViewportSizeAsync(390, 844)`), and closed in
`CleanupAsync`. All written 2026-12-22; they run in the phase's final run. A second tab is a second page
in the same context. Seeded entrants come from the test endpoint (A17).
- [x] `AC_04_01_02_TheFormShowsTheSessionNameWhenThereIsOne` (named and unnamed sessions) — AC-04-01, AC-04-02.
- [x] `AC_04_03_AnEntryShowsOnThePhoneAndInEveryHostTabWithinTwoSeconds` (two host tabs; the count and
      `starfield.currentNames()` with a 2,000 ms `Expect` timeout, BR-11) — AC-04-03.
- [x] `AC_04_05_06_07_RefusalsShowBesideTheFieldAndKeepTheText` (empty; 31 characters; "sam" with
      "Sam" seeded; the host count unchanged) — AC-04-05, AC-04-06, AC-04-07, PR-UI-04.
- [x] `AC_04_15_AFullSessionShowsWarn04BesideTheButton` (500 seeded) — AC-04-15.
- [x] `AC_04_12_RefreshAndReopenReturnToTheEntry` (a reload, then the link in a new tab of the same
      context: the entered view, the same name, no form, the host count unchanged) — AC-04-12.
- [x] `AC_04_13_TwoTabsSubmittingMakeOneEntry` (both tabs at the form, both submit) — AC-04-13.
- [x] `AC_04_14_AnotherPhoneGetsTheForm` — AC-04-14.
- [x] `AC_04_17_AFullSessionStillShowsAnEntrantTheirEntry` (499 seeded; the phone enters, refreshes) — AC-04-17.
- [x] `AC_04_18_AClosedPhoneStaysInAKeepOnSession` (the phone's page closed: the host count and name
      stay; a new page in that context shows the entered view) — AC-04-18 (the hour is unit-tested).
- [x] `AC_04_20_ARemovedEntrantLeavesEveryHostTab` (a keep-off session; the phone's page closed; wait
      until `GET /api/test/sessions/{id}` shows that entrant disconnected; `remove-disconnected`; the count down and the name gone within 2,000 ms; a second phone enters the
      same name) — AC-04-20.
- [x] `AC_04_21_ARemovedPhoneIsToldWhyAndCanEnterAgain` (the phone's page closed and, once
      `GET /api/test/sessions/{id}` shows it disconnected, `remove-disconnected`; a new page shows
      WARN-05 naming 2 minutes, the field holding the old name; Join Session → the entered view; and an
      entered phone that is open when its entrant is removed switches to the same form) — AC-04-21, A7.
- [x] `AC_04_22_TheEnteredViewHasNoControls` (no button, link or input inside `entered-view`) — AC-04-22.
- [x] `AC_04_23_24_HostBrowsersAndJoinLinks` (the host browser sees its host screen at its own link;
      the same browser opens another session's link and enters it) — AC-04-23, AC-04-24.
- [x] `AC_04_25_26_EndedSessionsShowEnded` (an unknown link; a form open when the host ends: WARN-04
      replaces it; an entered phone when the host ends: WARN-04) — AC-04-25, AC-04-26, CAP-03-IF-02.
- [x] `AC_04_27_JoinWithTheConnectionDownShowsWarn06BesideTheButton` (`Fixtures/CircuitConnection.cs`,
      pre-build review Phase 2 M1; the note beside the button, the typed name kept, a
      count of 0 from `GET /api/test/sessions/{id}`; while still blocked the name is edited to "Sam Lee 2";
      then the routes are removed, the circuit reconnects, the note goes, and **Join Session** shows the
      entered view with "Sam Lee 2", the edited name, as the host's starfield does) — AC-04-27, BR-13, A16.
- [x] `AC_04_28_ADroppedEnteredViewShowsWarn06OverThePage` (the same blocking after entering) — AC-04-28.
- [x] `AC_04_29_MarkupInANameIsShownAsText` (`<b>Sam</b>`: the phone's heading and
      `starfield.currentNames()` hold the literal characters, and no `b` element exists) — AC-04-29, BR-12.
- [x] `EntryViewsFitEveryWidth` (375, 768, 1024, 1280 and 1920 px: the form and the entered view fully
      visible, no horizontal scroll) — PR-UI-01, NF-ACC-01.
- AC-04-04, 08 to 11, 16, 19, 30 and 31 are unit-tested only: name rules, races, timers and telemetry,
  with nothing more to see on screen. The real 2 minutes and the reconnect-failed **Reload** of
  AC-04-28 are checked by hand, as CAP-03 checks its Reload: Blazor gives up only after its full retry
  schedule.

**Users see:** on the Azure address, the whole entry flow from a phone. **Verify** (on the local stack
until the Azure environment exists): enter from two phones on the same Wi-Fi; lock one for a minute
and unlock it (entered view, count unchanged); in a keep-off session close one and watch it leave the
host screen 2 minutes later; the structured logs (`AppTraces | where Message startswith
'UserActivity'` in production) show one `EntrantJoined` per entry and no names.

### Phase 3 — The draw engine

Before building, run one clean-context review of this phase against the code as it stands then.
That review re-checks the reconcile list below against the code on `main`.

Needs: Phase 1.

**Reconcile with CAP-03 Phase 2** (the same file as Phase 1's list):
- [x] Delete `WinnerReveal(EntrantId, Name, StartedAt)` and `RaffleSessionSnapshot.Reveal`; the snapshot
      carries `DrawView` instead (A10). The winner's name must not reach a browser before the landing
      (CAP-05-BR-07), and reveal timing comes from `TimeProvider` timestamps, never a wall-clock
      `DateTimeOffset`.
- [x] `Win(EntrantId, WonAt, PoolRound)` keeps `EntrantId` and `PoolRound`, drops `WonAt`, and gains
      `WinId`, `DrawNumber`, `DrawnAt` (timestamp) and `Landed` (data entity Win).
- [x] `PoolRound` is the one name for the round, on the session and on each win (A9).
- [x] `RaffleSessionSnapshot.WinCount`, and the `winCount` of CAP-03's AE-02 and AE-03, count landed
      wins only (A14).
- [x] `RaffleSessionService`'s constructor takes `IDrawRandom` (A9); `tests/PickAName.Tests/TestHelpers/ScriptedDrawRandom.cs`
      (scripted indices, the counts it was asked for, refuses an unscripted pick) and `SessionFixture`'s new
      `random`, `revealSeconds` and `lockoutSeconds` parameters, defaulting to the options' (pre-build review m3).

**Work:**
- [x] `src/PickAName.Core/Sessions/IDrawRandom.cs` and `CryptoDrawRandom.cs` (A9), registered as a
      singleton in `AddCoreServices` (`src/PickAName.Core/CoreServiceCollectionExtensions.cs:13`).
- [x] `Sessions/DrawPool.cs` (A9; CAP-05-CALC-01, CALC-02): `Choose` and `EveryoneHasWon`.
- [x] `RaffleSession` gains `DrawCount`, `DrawState` (Ready), `RevealEndsAt`, `ShownWinId` and the
      landing timer (CAP-05's RaffleSession attributes; `PoolRound` is already there).
- [x] `Sessions/DrawView.cs` (A10) on `RaffleSessionSnapshot`: `DrawState`, `DrawNumber`,
      `RevealEndsAt`, `ShownWinnerName`, `CanDraw`, `EveryoneHasWon`.
- [x] `Sessions/RaffleSessionService.Draw.cs` (A9, A10): `Draw(sessionId, browserCredential)` with
      outcomes `Started(drawNumber)`, `NotHost`, `NoEntrants`, `RevealInProgress`, `Locked` and `Ended`; a
      null or empty credential is `NotHost`, checked before hashing (pre-build review m4); the
      landing callback; AE-01 `WinnerDrawn` on `Started` only (A14). Durations become timestamp ticks
      through `TimeProvider.TimestampFrequency` (m4).
- [x] `EntryState.HasWon` from landed wins; `OpenEntry` returns it (A12).
- [x] Phase 1's shared `RemoveLocked(session, IReadOnlyList<Entrant>)` (`RaffleSessionService.Entry.cs:465`)
      applies A13 per entrant: discards the entrant's wins, clears the shown win or stops the reveal,
      and disposes the landing timer when it stops it. Removing the shown winner during the
      post-landing lockout also cancels the lockout, so `CanDraw` is true at once (pre-build review m4).
- [x] Ending a session disposes the landing timer (CAP-05-BR-10); `ResetAll` disposes the landing and
      unlock timers too (pre-build review m2).
- [x] `RaffleSessionOptions.RevealDurationSeconds` and `PostLandingLockoutSeconds` (2, range 0–10;
      CAP-05-CFG-02) (A15).
- [x] The post-landing lockout (A10, CAP-05-BR-13): the unlock timer, `Draw` → `Locked`, `CanDraw` false
      until it passes; ending the session disposes the unlock timer. The unlock callback is
      authoritative (pre-build review M1): under the lock, if the draw number still matches, it clears
      the lockout state (`LockoutDrawNumber`) and bumps the version; `CanDraw` and `Draw` → `Locked` read
      only that state, never the clock. `LockedUntil` is kept for the test endpoint only. Same pattern as
      the landing timer.
- [x] A new Development-only `GET /api/test/sessions/{id}/draw` in `src/PickAName.UI/Endpoints/DrawTestEndpoints.cs`,
      mapped by one line from `TestEndpoints.cs` (A17; pre-build review m5). Shape, for Phase 4's E2E:
      `{ "drawNumber": 1, "state": "Ready" | "Revealing" | "Locked", "canDraw": false, "poolRound": 1,
      "landedWinnerEntrantId": "…" | null, "revealingEntrantId": "…" | null, "msSinceLanding": 500 | null,
      "lockoutRemainingMs": 1500 | null }`; `Locked` is Ready inside the lockout; `landedWinnerEntrantId` is
      the shown win's entrant; `revealingEntrantId` (added beyond m5's list, for AC_05_18's "draw until Sam
      is revealing") is the entrant of the reveal in progress; 404 for an unknown or ended session; no
      names. Entrant ids come from `GET /api/test/sessions/{id}/entrants`.
- [x] No component calls `Draw` yet (ships dark, PR-DEL-12).

**Unit tests** (`tests/PickAName.Tests/Sessions/`, `FakeTimeProvider`, and `ScriptedDrawRandom` unless
the test says otherwise):
- [x] `DrawPoolTests.CALC_01_TheWorkedExample` (Ana, Ben, Cy; scripted picks give Ben, then Cy, then
      Ana as the only eligible; Dee enters; Dee; round 2 with four eligible) — CALC-01.
- [x] `DrawPoolTests.CALC_02_TheWorkedExample` (Ana and Ben won: true; Ben removed: true; Cy enters:
      false; no entrants: false) — CALC-02.
- [x] `DrawPoolTests.EachIndexPicksADistinctEligibleEntrant` (indices 0 to n − 1 for n = 1, 3 and 500
      map to n different entrants) — BR-03.
- [x] `DrawFairnessTests.AC_05_03_EachOfThreeIsPickedAboutAThird` (`DrawPool.Choose` with the real `CryptoDrawRandom`
      (m6): 30,000 first draws of a round, each entrant between 9,500 and 10,500; Spec corrections) — AC-05-03, BR-03.
- [x] `CryptoDrawRandomTests.ValuesAreInRange` (n = 1 always gives 0; n = 7 over 10,000 calls gives only
      0 to 6) — A9.
- [x] `DrawRandomGuardTests.NothingInSessionsUsesSystemRandom` and `TheGuardCatchesIt` (a scan floor and
      a planted `new Random()` and `Random.Shared`, PR-TEST-12; `RandomNumberGenerator`, as in `SessionIds.cs`,
      is not flagged, pre-build review m6) — A9, BR-03.
- [x] `DrawServiceTests.AC_05_01_NoEntrantsMeansNoDraw` (`CanDraw` false; `Draw` → `NoEntrants`, no win,
      version unchanged, no AE; with one entrant `CanDraw` is true) — AC-05-01, BR-06.
- [x] `DrawServiceTests.AC_05_02_ADrawRecordsOneWinInRoundOne` (every Win field from hand: `PoolRound` 1,
      draw 1, `Landed` false; `DrawState` Revealing; the host snapshot holds no winner name) — AC-05-02, PR-TEST-02.
- [x] `DrawServiceTests.AC_05_04_TheLastEligibleEntrantWins` — AC-05-04, BR-02.
- [x] `DrawServiceTests.AC_05_05_27_EveryoneWonThenANewRound` (the notice is true after each landing;
      the next draw starts round 2 with `startedNewRound`; a single entrant drawn twice) — AC-05-05,
      AC-05-27, BR-04, BR-05.
- [x] `DrawServiceTests.AC_05_06_ANewEntrantClearsTheNoticeAndIsPickedNext` — AC-05-06.
- [x] `DrawServiceTests.AC_05_07_AKeptDisconnectedEntrantCanWinAndSeesItOnReturn` — AC-05-07, DEC-02.
- [x] `RevealTests.AC_05_08_TheRevealLandsAtThreeSeconds` (at 2.999 s: Revealing, no winner name in the
      snapshot; at 3.000 s: landed, `ShownWinnerName` set, Ready, host callback raised) — AC-05-08, BR-07.
- [x] `RevealTests.AC_05_09_ADrawDuringTheRevealChangesNothing` — AC-05-09, BR-06.
- [x] `DrawConcurrencyTests.AC_05_10_SimultaneousDrawsMakeOneWin` (two threads, 1,000 iterations: one
      `Started`, one `RevealInProgress`, one Win) — AC-05-10.
- [x] `RevealTests.AC_05_12_ALateSubscriberGetsTheSameEndTime` (subscribed at 1.2 s: `RevealEndsAt` is
      1.8 s away; after the landing a new subscriber gets `ShownWinnerName`) — AC-05-12, DEC-12.
- [x] `RevealTests.AC_05_13_ANewDrawClearsTheShownWinner` — AC-05-13.
- [x] `RevealTests.AC_05_14_OnlyTheWinnersViewChangesAndOnlyAtTheLanding` (entrant subscribers: none
      called at the press; the winner's at the landing with `HasWon`; the others never) — AC-05-14,
      BR-09, DEC-09.
- [x] `RevealTests.AC_05_15_AWinnerKeepsTheWinThroughLaterDrawsAndRounds` (and through `OpenEntry`, as
      after a refresh) — AC-05-15.
- [x] `RevealTests.AC_05_16_EndingMidRevealNeverLands` (a host end and an expiry at 1.5 s, then
      `Advance(5 s)`: no landing, no `HasWon`, nothing raised after `Ended`; AE-02 and AE-03 report
      `winCount` 0) — AC-05-16, BR-10, A14.
- [x] `WinnerRemovalTests.AC_05_17_RemovingTheShownWinnerClearsTheOverlay` (no new Win; `CanDraw` true
      with Ana left) — AC-05-17, BR-11.
- [x] `WinnerRemovalTests.AC_05_18_RemovingTheRevealingWinnerStopsTheReveal` (Ready, no Win for Sam;
      the timer at 3 s does nothing) — AC-05-18.
- [x] `WinnerRemovalTests.AC_05_28_RemovingAnEarlierWinnerLeavesTheOverlay` (Ana won draw 1,
      Ben's overlay shows from draw 2; Ana is removed: Ben's overlay stays, Ana's win is gone) —
      AC-05-28, CAP-05-UC-03 2.alt.1, BR-11.
- [x] `WinnerRemovalTests.AC_05_19_AReEnteredWinnerHasNoWinsAndIsEligible` — AC-05-19, CAP-04-BR-07.
- [x] `WinnerRemovalTests.AC_05_20_RemovingTheLastNonWinnerShowsTheNotice` — AC-05-20.
- [x] `RevealTests.AC_05_21_AnEntrantJoiningMidRevealDoesNotChangeTheWinner` — AC-05-21, BR-08.
- [x] `DrawServiceTests.AC_05_22_OnlyTheHostCanDraw` (another credential, and none: `NotHost`, no Win) —
      AC-05-22, BR-01.
- [x] `SessionActivityTests.AC_05_24_WinnerDrawnIsRecordedOnceWithoutNames` (exact properties for the
      worked example's draws 3 and 5; refused draws record nothing) — AC-05-24, DEC-14.
- [x] `RevealTests.AC_05_25_TheRevealFollowsConfiguration` (6 s) and `RaffleSessionOptionsTests` (0, 1,
      10, 11 seconds) — AC-05-25, CFG-01.
- [x] `LockoutTests.AC_05_29_ShowWinnerStaysDisabledForTwoSecondsAfterALanding` (landing at 3 s:
      `CanDraw` false and `Draw` → `Locked` with no Win at 4.999 s; at 5 s the unlock raises a new
      version with `CanDraw` true; CFG-02 = 0 unlocks at the landing; 10 s accepted, 11 s refused at
      startup) — AC-05-29, BR-13, CFG-02.
- [x] `DrawConcurrencyTests.LandingRacingRemovalIsConsistent` (at 3.000 s the landing and Sam's removal
      race: either landed and then cleared, or stopped; never a shown winner who isn't an entrant) —
      A10, A13.

- [x] `DrawServiceTests.ADrawOnAnEndedSessionIsRefused` (ended, unknown and malformed ids → `Ended`) —
      CAP-05-BR-10 (pre-build review m3).
- [x] `DrawServiceTests.AddCoreServicesResolvesTheCryptoDrawRandom` — A9 (m3).
- [x] `LockoutTests.AC_05_29_ALockoutOfZeroUnlocksAtTheLanding` — AC-05-29, CFG-02.
- [x] `LockoutTests.TheUnlockTimerDecidesEvenWhenItFiresEarly` (the callback called directly at 3.5 s
      unlocks; a stale or repeated ticket does nothing) — BR-13 (M1).
- [x] `LockoutTests.EndingDuringTheLockoutDisposesTheUnlockTimer` (nothing raised after the end) — BR-10 (m3).
- [x] `LockoutTests.RemovingTheShownWinnerDuringTheLockoutCancelsIt` — BR-11, BR-13 (m4).
- [x] `RevealTests.TheLandingTrustsTheDrawNumberNotTheClock` (an early landing lands; a stale ticket does nothing) — A10.
- [x] `DrawPoolTests`: `CALC_01_ASingleEntrantWinsEveryDraw`, `CALC_01_NoEntrantsMeansNoDraw`,
      `CALC_01_AnEarlierRoundsWinDoesNotCount`, `IndicesSkipEntrantsWhoWonThisRound` — CALC-01, BR-02.
- [x] `EntrantPresenceTests.AnEndedOrResetSessionLeavesNoEntrantStateBehind` and
      `SessionTestEndpointsTests.ResetDisposesRemovalTimers` extended to the landing and unlock timers (m2).
- [x] `DrawTestEndpointsTests` (the shape through Ready, Revealing, Locked and Ready on a fake clock; 404s;
      Development only) — A17 (m5).

**Integration tests:**
- [ ] None: there is no SQL Server.

**End-to-end tests:**
- [ ] None: no screen calls `Draw` yet (PR-TEST-09).

**Users see:** nothing. **Verify:** nothing beyond the unit run; the engine has no entry point.

### Phase 4 — Drawing on the host screen and the winner's phone

Before building, run one clean-context review of this phase against the code as it stands then.

Needs: Phases 2 and 3.

- [x] `Components/Sessions/HostScreen.razor` (CAP-03 Phase 3): **Show Winner** (`data-testid="show-winner"`)
      in the QR panel as on the old site, enabled only when `CanDraw` (BR-06, AC-05-01) and disabled
      from the click until the next snapshot; it calls `Draw` with `HostBrowser`'s credential, with no
      confirmation (DEC-11). A refused result (`RevealInProgress`, `NoEntrants`, `Ended`) re-enables it
      as `CanDraw` says, so a lost race never leaves the button dead. The overlay `🏆 @name 🏆` (`data-testid="winner-overlay"`,
      `role="status"`) while `ShownWinnerName` is set; CAP-05-WARN-01 (`data-testid="pool-reset-notice"`)
      near the button while `EveryoneHasWon`; `data-draw-state` on the root. **Show Winner** is
      disabled through the post-landing lockout too, since `CanDraw` covers it (BR-13). Starfield calls
      come from `StarfieldCalls`, comparing the newer snapshot with the last state rendered (A11): only a
      change of draw state, draw number or shown name calls the starfield; a join alone doesn't. These
      calls go out at once; only the name list is coalesced (CAP-03 A7).
- [x] `wwwroot/js/starfield.js` (A11): the 400 ms spacing rule, `startReveal` (steps counted back from
      the end; stops and shows nothing if no `land` comes), `land`, `stopReveal`, `clearWinner`, the test
      hooks, and `destroy` cancelling reveal timers (CAP-03 Phase 3's idempotent `init` calls it first).
- [x] `Components/Sessions/StarfieldCalls.cs` (A11): the pure last-rendered-to-next mapping the host
      screen uses.
- [x] Load-test tool (A18): a `--draw` option that presses **Show Winner** after the entries and times
      the landing.
- [x] `src/PickAName.UI/wwwroot/app.css` (18 lines today): `.starfield-winner-overlay` and
      `@keyframes winner-pulse` from the old site (A11), letting the name wrap at phone width instead
      of the old `white-space: nowrap` (PR-UI-01).
- [x] `Components/Sessions/EntrantView.razor` (Phase 2): "You are the winner!"
      (`data-testid="winner-message"`) under the name while `HasWon` (A12, BR-09).
- [x] Connection loss when **Show Winner** is pressed is CAP-03 A11's overlay with CAP-03-WARN-05
      (BR-12); nothing to add.
- [x] Test data reset: no tables.
- [x] **Pre-build review Phase 4** (Spec corrections below):
  - [x] M1: `HostScreen` moves its last-applied starfield state (`StarfieldDrawState`) only after the JS
        call succeeds; after `starfield.init` and when the connection comes back
        (`HostPresenceCircuitHandler.OnConnectionUpAsync` raises `CircuitIdentity.ConnectionUp`) it resets
        to nothing applied and replays the names and the draw from the current snapshot. E2E
        `AC_05_11_ATabThatLosesItsConnectionMidRevealLandsWhenItComesBack`.
  - [x] M2: `starfield.updateNames` takes names only; the highlight belongs to `startReveal`, `land`,
        `stopReveal` and `clearWinner` and goes by name, so a star added later for the landed name comes
        back highlighted. E2E `AC_05_21_AJoinDuringTheRevealKeepsTheWinnerAndTheHighlight`.
  - [x] M3: `StarfieldCalls.Between` is total over (applied, next), first match wins, every case in
        `StarfieldCallsTests`. One addition: nothing applied → Ready after a draw with no winner →
        `stopReveal` (a starfield in an unknown state after a reconnect may still cycle or highlight a
        winner removed meanwhile; a fresh one ignores it).
  - [x] S1: a cutover readiness box and a Waiting on row for the stakeholder's lockout answer.
  - [x] m1: `AC_05_12` and `AC_05_26` assert the new tab shows `data-draw-state=Revealing` and
        `isRevealing()` before the landing; no longer reveal was configured.
  - [x] m2: `ShowWinnerButtonState` (pure) maps CanDraw, a pending press and the draw's outcome
        (Locked included) to enabled; `ShowWinnerButtonTests`.
  - [x] m3: `EntrantViewState.HasWon` from `EntryState.HasWon`; `EntrantViewStateTests` cases; the
        entered view shows "You are the winner!" while it is set.
  - [x] m4: AC-05-28 is unit-only (`WinnerRemovalTests`, `StarfieldCallsTests`).
  - [x] m5: `TestApi.DrawStateAsync`, `ExpectDrawAsync`, `EntrantNameAsync` and `WinnerCountAsync` over
        `GET /api/test/sessions/{id}/draw` and `/entrants`; "one Win" is `drawNumber` 1 and one
        `hasWon`.
  - [x] m6: the overlay's live region (`role="status"`, `data-testid="winner-overlay"`) is in the page at
        all times; only its text changes.

**Unit tests:**
- [x] `RevealRemainingTests` for the host screen's small pure helper that turns `RevealEndsAt` and now
      into milliseconds (never negative; 0 after the end) — AC-05-12.
- [x] `StarfieldCallsTests` for the pure mapping from the last rendered state to the next (A11): new
      draw → startReveal; Revealing → Ready with a name → land; same draw, Ready, no name → stopReveal;
      a shown name cleared → clearWinner; a newer version with the same draw state (a join) → nothing;
      an older or equal version → nothing; first render mid-reveal → startReveal(remaining), first
      render after a landing → land — AC-05-08, AC-05-12, AC-05-13, AC-05-17, AC-05-18.
- [x] `ShowWinnerButtonTests`: a refused `Draw` result (`RevealInProgress`, `NoEntrants`, `Locked`,
      `Ended`) leaves the button as `CanDraw` says — BR-06, BR-13.

**Integration tests:**
- [x] None: there is no SQL Server.

**End-to-end tests** (`tests/PickAName.E2ETests/Tests/DrawWinnersTests.cs`; `HostScreenPage` gains
`ShowWinnerAsync`, `ExpectRevealingAsync`, `ExpectWinnerAsync(name)` and `ExpectNoWinnerAsync`; phones
as in Phase 2; the winner is read from the overlay or `GET /api/test/sessions/{id}/draw` (Phase 3's shape), never assumed; a test that draws
again waits for **Show Winner** to re-enable after the 2-second lockout):
- [x] `AC_05_01_ShowWinnerIsDisabledUntilSomeoneEnters` — AC-05-01.
- [x] `AC_05_08_TheRevealCyclesThenLands` (while `data-draw-state` is Revealing: no overlay,
      `starfield.currentWinner()` null, `isRevealing()` true; then the overlay "🏆 <name> 🏆" and the
      highlighted name) — AC-05-08.
- [x] `AC_05_09_ShowWinnerIsDisabledDuringTheReveal` — AC-05-09.
- [x] `AC_05_10_TwoTabsPressingTogetherMakeOneDraw` (both clicks in one `Task.WhenAll`; the session endpoint shows one
      Win; both tabs land on the same name) — AC-05-10.
- [x] `AC_05_11_TheOtherTabRevealsWithinTwoSecondsAndLandsTheSame` — AC-05-11.
- [x] `AC_05_12_ATabOpenedMidRevealLandsWithTheOthers` (a tab opened while Revealing lands on the same
      winner; a refresh after the landing shows the overlay) — AC-05-12.
- [x] `AC_05_13_ANewDrawReplacesTheOverlay` — AC-05-13.
- [x] `AC_05_14_OnlyTheWinnersPhoneShowsTheWinAndOnlyAfterTheLanding` (two phones; while Revealing
      neither shows `winner-message`; after the overlay, the winner's phone within 2,000 ms, the other
      never) — AC-05-14.
- [x] `AC_05_15_AWinnerKeepsTheMessageThroughLaterDrawsAndARefresh` — AC-05-15.
- [x] `AC_05_05_06_27_ThePoolResetNoticeShowsAndClears` (one entrant: the notice after the landing; a
      second phone enters: it clears; a draw: the new entrant wins; the notice returns) — AC-05-05,
      AC-05-06, AC-05-27.
- [x] `AC_05_07_AKeptDisconnectedWinnerSeesTheWinOnReturn` (the only entrant's page closed; a draw; a
      new page in that context shows the message) — AC-05-07.
- [x] `AC_05_16_ExpiryDuringTheRevealNeverLands` (CAP-03's `expire` endpoint while Revealing: host tabs
      go home; the phone shows CAP-03-WARN-04 and never the win) — AC-05-16.
- [x] `AC_05_17_RemovingTheShownWinnerClearsTheOverlay` (a keep-off session, Ana's phone open, Sam's
      closed, and the session endpoint showing Sam disconnected; draw until it says Sam is shown, at most two draws by the round rule;
      `remove-disconnected`; overlay and highlight gone within 2,000 ms; **Show Winner** enabled) —
      AC-05-17.
- [x] `AC_05_18_RemovingTheRevealingWinnerStopsTheReveal` (the same set-up; draw until the session endpoint says Sam
      is revealing; `remove-disconnected` during the reveal; within 2,000 ms `starfield.isRevealing()` is false,
      no overlay shows and **Show Winner** is enabled; it never lands) — AC-05-18.
- [x] `AC_05_23_ShowWinnerWithTheConnectionDownShowsWarn05` (CAP-03's blocking; the session endpoint shows no Win) — AC-05-23.
- [x] `AC_05_26_TheRevealNeverChangesFasterThanThreeTimesASecond` (after a reveal that lands, and in a
      tab opened mid-reveal, `starfield.highlightChanges()`, the clear and the landing included, has no
      two changes within 334 ms) — AC-05-26, NF-ACC-02.
- [x] `AC_05_29_ShowWinnerWaitsTwoSecondsAfterALanding` (when the overlay appears **Show Winner** is
      disabled in both host tabs, and it re-enables; the session endpoint shows the lockout ending 2 s
      after the landing; the exact timing is unit-tested) — AC-05-29, BR-13.
- [x] `AC_04_29_MarkupInAWinnersNameIsShownAsText` (the overlay shows `<b>Sam</b>` literally) — AC-04-29.
- [x] `DrawControlsFitEveryWidth` (375 to 1920 px: **Show Winner**, the notice and the overlay visible,
      no horizontal scroll) — PR-UI-01, NF-ACC-01.
- [x] `AC_05_11_ATabThatLosesItsConnectionMidRevealLandsWhenItComesBack` (`CircuitConnection.DropAsync`
      during the reveal, restored after the landing: `starfield.currentWinner()` is the winner) — AC-05-11,
      M1.
- [x] `AC_05_21_AJoinDuringTheRevealKeepsTheWinnerAndTheHighlight` (Dee joins the starfield during the
      reveal, which lands on the entrant the draw endpoint named at the press; a join after the landing
      leaves `currentWinner()`) — AC-05-21, M2.
- E2E tests are written and build; the final run is the main agent's.
- AC-05-02, 03, 04, 19, 20, 22, 24, 25 and 28 are unit-tested only: the pick, the pool and telemetry
  rules, a draw request no screen can send, and an earlier winner's removal (`WinnerRemovalTests` and
  `StarfieldCallsTests`, m4). AC-05-21 is unit-tested too.

**Users see:** on the Azure address, the whole product: enter, draw with the 3-second reveal, the
overlay, the winner's phone. **Verify:** the cutover readiness checklist below.

## Cutover and rollout

The CAP-03 plan's Cutover and rollout section owns the steps (Azure bootstrap, DNS, certificates,
`webPublicUrl`, the old site's retirement, rollback). This plan adds only the gate in front of its
step 3, done by hand at the Azure address after Phase 4 ships, and repeats none of those steps.

**Cutover readiness checklist** (this plan's final step; every box before CAP-03 Cutover step 3):
- [x] CAP-03 Phases 1–3 and this plan's Phases 1–4 are shipped, and `/health/version` at the Azure
      address reports the latest commit (CAP-03 Cutover steps 1–2, PR-DEL-06).
- [x] (2026-12-22: 500 of 500 entries, p95 280 ms, no failures) The load test (A18, with `--draw`) passes at the Azure address, run from one machine (Before any
      code, step 5): 500 phones, entries on the host within 2 seconds at the 95th percentile, no circuit
      errors, and a draw lands with 500 names in the starfield; the container's CPU under 80% and memory
      under 75% of 1 GiB for the run's window, read by hand in the Azure portal.
- [ ] (The stakeholder ran a practice raffle with family on 2026-12-24: 7 entries, 44 draws, no errors. The
      full list below waits for a live event in 2027; that raffle kept disconnected people, so the
      3-minute removal hasn't been tried on a real phone.) A rehearsal on the two real phones (Before any code, step 4) on venue-like Wi-Fi: scan the QR
      code and enter; lock a phone for a minute and unlock it (the entered view); lock one for 3
      minutes in a keep-off session (removed, then WARN-05 on unlock); draw three times with a
      projector tab and a laptop tab open; see the winner's phone.
- [ ] CAP-03 Cutover step 2's deploy-during-a-live-session check, now with entrants and a shown
      winner: every page lands on CAP-03-WARN-04.
- [x] (2026-12-24) Application Insights shows `EntrantJoined` and `WinnerDrawn` with the spec's properties and no
      names (`AppTraces | where Message startswith 'UserActivity'`).
- [x] The stakeholder confirms or changes the post-landing lockout (CAP-05-DEC-16, CFG-02) before CAP-03
      Cutover step 3 (pre-build review Phase 4, S1).
- [x] Then CAP-03 Cutover steps 3–5 (DNS moved and the old site deleted 2026-12-22, b9a5d7c).

## Risks

| Risk | Mitigation |
|---|---|
| The operator's machine can't hold 500 phone pages, so the load test can't reach the gate | The tool stops before the machine runs short and reports how far it got; the fallback is one GitHub-hosted larger runner, enabled by the repository owner, at a few dollars a run (A18, Before any code step 5) |
| 500 phone circuits overload the 0.5 vCPU / 1 GiB replica | The load test before cutover (A18); a size change in `infra/modules/web-app.bicep:36-37` if it fails, with its cost |
| Many phones lock at once and Blazor evicts disconnected circuits past its default of 100 | Harmless by design: the reconnect is rejected, the page reloads (CAP-03 A11) and the cookie returns the phone to its entry (A5); the rehearsal covers it |
| Venue Wi-Fi drops phones for over 2 minutes in a keep-off session, removing people who are still in the room | The spec's choice (CAP-04-DEC-05), and keep-on is the default; WARN-05 lets them enter again |
| A browser that blocks cookies gets a new credential on each page load, so a refresh shows the form again and a second entry under another name is possible | Accepted known limit (CAP-04-DEC-11); the room sees every name |
| Scripted entries fill a session (no human check or rate limit on Join Session) | Accepted for now (decided 2026-12-22, CAP-04-DEC-16, A19): bounded at 500 per session, one per browser, unique names; watch `EntrantJoined` counts after cutover and revisit if abused |
| `RemovedEntries` grows with churn in a long keep-off session | Bounded by the session's life (it ends 30 minutes after its host leaves); one short string per removal |
| The fairness test fails by chance on a fair source | 30,000 draws with bounds of ±500 are 6.1 standard deviations wide, about one false failure in 350 million runs (Spec corrections) |
| A Playwright route can't sever the circuit on the entry form | Settled in Phase 2: `Fixtures/CircuitConnection.cs` severs and restores it on any page |
| A projector laptop draws 500 animated names slowly | The old site drew every name the same way; the load test's draw checks the host page stays responsive |

## Spec corrections

### Planning (2026-12-21, overview v1.5.1)

- CAP-04 and CAP-05 headers: Implementation Plan links this file.
- AC-05-03: 30,000 draws with each entrant picked between 9,500 and 10,500 times, in place of 3,000
  draws and 900 to 1,100. The old bounds are 3.9 standard deviations wide (√(3,000 × ⅓ × ⅔) ≈ 25.8),
  so a fair source fails them about once in 3,000 runs; the new ones are 6.1 (≈ 81.6), about once in
  350 million. The same promise, in a test that doesn't flake.
- CAP-04 Entrant state transitions: a device is connected while any of its tabs showing the entered
  view is connected, and disconnected when the last one drops or leaves it (as CAP-03-BR-05 counts host
  tabs).
- Overview: version 1.5.1 with a changelog row.

### Round 1 (2026-12-22, overview v1.5.2)

- CAP-04-DEC-16 added (stakeholder): **Join Session** has no human check and no rate limit for now,
  bounded by 500 entrants, one entry per browser and unique names; a per-address limit would block
  attendees sharing a venue's Wi-Fi. `cross-cutting-concerns.md` NF-SEC-11's exception now names Join
  Session as well as Create Session. Plan: A19, Waiting on, Risks.
- CAP-04-CALC-01 step 6 and DEC-09: names are compared with invisible formatting characters ignored and
  letter case fully folded (ß matches ss, ẞ matches ß); worked example extended. Plan: A3, tests.
- CAP-03-IF-03: the trigger now lists what CAP-04 and CAP-05 send (an entrant enters, disconnects,
  reconnects or is removed; a draw starts or lands; a shown winner is removed; the pool-reset notice
  appears or clears), matching the overview's interaction map.
- CAP-03-UC-03 and UC-04 (AE-02, AE-03): `winCount` counts wins whose reveal landed.
- Overview: version 1.5.2 with a changelog row.
- Plan only (no spec change): a "Reconcile with CAP-03 Phase 2" list opens Phases 1 and 3 (the phone
  snapshot is `EntryState`, `DeviceEntryKey` replaces `DeviceCredentialHash`, `DrawView` replaces
  `WinnerReveal`, `PoolRound` is the one round name, the existing `SubscribeEnded` and
  `IActivityRecorder` are reused); the removal timer trusts its generation number, not the clock, with
  a test for an early fire (A6); the load test runs in one process on one machine, creates its own
  session, reads server metrics by hand in the portal, and draws only from Phase 4 (A18); the
  starfield gains `stopReveal()`, a defined end without a landing, and steps counted back from the end
  so the landing keeps the flash limit (A11); after `TryEnter` the component subscribes on the live
  circuit, and a repeat `TryEnter` attaches its tab (A4, A5); **Show Winner** re-enables on a refused
  draw; no `maxlength` on the name field; AC_04_27 finishes the entry after the connection returns;
  the entrants test endpoint keeps the one-name body; an earlier winner's removal leaves the overlay
  (test); line references re-checked after rebasing onto CAP-03 Phase 1.

### Round 2 (2026-12-22, overview v1.5.3)

- CAP-05-DEC-16, CAP-05-CFG-02, CAP-05-BR-13 and AC-05-29 added (stakeholder question S1; the
  stakeholder didn't answer within two hours, so it is recorded as a default pending confirmation):
  after each landing **Show Winner** stays disabled for 2 seconds (0–10 s), so the winner is on screen
  at least that long. CAP-05-BR-06 and UC-01 step 7 refer to it; RaffleSession gains
  showWinnerLockedUntil. Alternatives recorded: the host dismisses the overlay before the next draw;
  no lockout. Plan: A10, A11, Before any code step 6, Phase 3 and 4 tests.
- AC-05-28 added: removing an earlier winner leaves the shown winner's overlay (CAP-05-UC-03 2.alt.1);
  the traceability rows for BR-11 and UC-03 2.alt.1 point at it.
- CAP-04 Amendments to Other Capabilities section added: the CAP-03-IF-03 trigger (round 1) and the
  CAP-03-BR-11 traceability row. CAP-05's amendments row now also names the IF-03 trigger and the
  winCount change (round 1). Overview CAP-03 row lists CAP-04's and CAP-05's amendments.
- `cross-cutting-concerns.md`: the NF-ACT project override names CAP-04-DEC-13 and CAP-05-DEC-14
  beside CAP-03-DEC-14.
- `docs/INDEX.md`: CAP-04 and CAP-05 rows say the plan is written and reviewed.
- Overview: version 1.5.3 with a changelog row.
- Plan only (no spec change): rebased onto `main` with CAP-03 Phase 2 (`8eeedb0`), so engine citations
  are `file:line` on `main` and the reconcile lists name every call site that moves to `TryEnter`
  (with a `SessionFixture.Enter` seeding helper), the unused `AddEntrantOutcome` and `AddEntrantResult`,
  `RaffleSessionServiceTests.cs:44`'s `Reveal` assertion, and `SnapshotSequencer.Accept(long)`; aligned
  with CAP-03 Phase 3's pre-build review (`CircuitIdentity`, `HostBrowser` from `HttpContext.Items`,
  `GET /api/test/sessions/{id}` in place of a separate state endpoint, its second-browser-context
  helper, the idempotent `starfield.init` with `isRunning()` and `loopCount()`, the .NET 10 paused and
  resume-failed states); the entry form sends the field's current value with the submit through a
  `joinsubmit` custom event, and AC_04_27 edits the name while disconnected (A16, major M1);
  attaching and subscribing are one call, `AttachEntry` or `TryEnter`, returning `Entered`, `Removed` or
  `Ended` (A5); after a removal the entered view switches to `SubscribeEnded` (A7); the starfield is
  called only on a change from the last rendered state, with a "newer version, same draw state:
  nothing" test (A11); a 400 ms spacing rule on every highlight change; names folded per `Rune` and
  lone surrogates dropped, never thrown (A3); E2E waits until the session endpoint shows a phone
  disconnected before removing it; "Before any code" renumbered.

### Pre-build review Phase 1 (2026-12-22)

No spec change. Plan only:
- M1: `GET /api/test/sessions/{id}` stays CAP-03 Phase 3's; Phase 1 adds `GET /api/test/sessions/{id}/entrants`
  (`[{ entrantId, name, connected, hasWon }]`, 404 for unknown or ended), which Phase 2's E2E waits use (A17).
- M2: entrant presence signatures are `(sessionId, entrantId, circuitId)` for `EntrantDetached`,
  `EntrantCircuitDown`, `EntrantCircuitUp` and `EntrantCircuitClosed` (and the attach in `TryEnter` and
  `AttachEntry`); entrant circuits live in their own store index, never in the host circuit map, and
  `HostCircuitClosed` is a no-op for a circuit that isn't a host's; an ended or reset session leaves no
  entrant circuits, removed entries or timers (CAP-03-BR-06).
- m1: `EntryState` includes `Removed` (A7).
- m2: `SessionFixture` takes the removal delay and the entrant name length, defaulting to the options'.
- m3: test-endpoint cases for the names and count bodies, 422, `remove-disconnected`, `reset-sessions`
  disposing timers, Development only, and `TryEnter` → `Ended` answering 404; seeded entrants attach on
  a synthetic circuit `test-<guid>`.
- m4: the globalization guard also rejects `-alpine` and plain `-chiseled` base image tags (`-extra` allowed).
- m5: a repeat `TryEnter` or attach from the same circuit replaces that circuit's subscription (A5).

### Pre-build review Phase 3 (2026-12-22)

No spec change. Plan only:
- M1: the unlock timer's callback is authoritative: under the lock, if the draw number still matches,
  it clears the lockout state and bumps the version; `CanDraw` and `Draw` → `Locked` read only that
  state, never the clock; `LockedUntil` is for the test endpoint only; a test calls the callback early.
  Same pattern as the landing timer (A10).
- m1: `file:line` citations updated to `93e9611` (A1, A10, A14, Code map); A13 is applied per entrant in
  `RemoveLocked(session, IReadOnlyList<Entrant>)`, the landed-only change is in `HasWonLocked`.
- m2: `ResetAll` disposes the landing and unlock timers too; the reset and end tests cover them.
- m3: tests for a draw on an ended session, ending during the lockout and `AddCoreServices` resolving
  `CryptoDrawRandom`; the constructor change, `ScriptedDrawRandom` and `SessionFixture`'s new parameters
  are checklist items.
- m4: `Draw` treats a null or empty credential as `NotHost` before hashing; `Locked` is in its outcome
  list; removing the shown winner during the lockout cancels the lockout; durations convert through
  `TimeProvider.TimestampFrequency`.
- m5: a new Development-only `GET /api/test/sessions/{id}/draw` (`DrawTestEndpoints.cs`, one mapping line),
  shape in Phase 3's checklist, with `revealingEntrantId` added for Phase 4's AC_05_18.
- m6: the fairness test runs `DrawPool.Choose` with the real `CryptoDrawRandom`; the `System.Random` guard
  doesn't flag `RandomNumberGenerator` (`SessionIds.cs`).

### Pre-build review Phase 2 (2026-12-22)

No spec change. Plan only:
- M1: `CircuitConnection` is a shared E2E fixture with `RestoreAsync()`; it replaces the
  `RouteWebSocketAsync` blocking AC_04_27 named (that route kills Playwright 1.51's connection;
  docs/dev/e2e-tests.md). The Risks row about severing the circuit on the entry form is settled: it works.
- M2: E2E waits on connected flags and counts read `GET /api/test/sessions/{id}/entrants` through `TestApi`.
- M3: `AC_04_12_AReconnectAndACircuitResumeKeepTheEntry` added (pause and resume, then a reconnect).
- M4: CAP-03's E2E tests repointed from the placeholder to the entry form.
- M5: the load tool's cookie handling, its first measurement (500 phones, about 6.5 GB, p95 360 ms
  locally; the host needs a browser of its own) and its build by hand (tools/load/README.md).
- Minor: pure classes for the view's mapping and the submitted name; the address checked after a
  submit; `pointer-events` only; `NoEntry` shows the plain form; the `:29` citation.
- Found while building: the `EventHandlers` class name Razor requires, and the browser's own form
  submit while disconnected (docs/dev/ui-gotchas.md, Custom Events). **Join Session** has no
  disabled or progress state: the entry is one synchronous step.

### Pre-build review Phase 4 (2026-12-22)

No spec change. Plan only:
- M1: the host screen moves its last-applied starfield state only after the JS call succeeds; after
  `starfield.init` and when the circuit's connection comes back (`HostPresenceCircuitHandler.OnConnectionUpAsync`
  raising `CircuitIdentity.ConnectionUp`) it resets to nothing applied and replays from the current
  snapshot. E2E: a drop during the reveal, restored after the landing, shows `starfield.currentWinner()`.
- M2: `starfield.updateNames` takes no winner; the reveal and landing state belong to `startReveal`,
  `land`, `stopReveal` and `clearWinner`; a star added later for the landed name comes back
  highlighted. E2E: `currentWinner()` survives a join after the landing.
- M3: `StarfieldCalls` is total over (previous, next): next Revealing with a different draw number or
  previous not Revealing → `startReveal`; next Ready with a name, and a name or draw number different
  from previous → `land`; previous Revealing and next Ready with no name → `stopReveal`; previous had a
  name and next has none → `clearWinner`; otherwise nothing. Every case unit-tested. Found while
  building: from nothing applied to Ready after a draw with no winner it calls `stopReveal`, so a
  starfield that missed a removal while its connection was down stops showing that winner.
- S1: the cutover readiness checklist and Waiting on carry the stakeholder's answer on the post-landing
  lockout (CAP-05-DEC-16, CFG-02).
- m1: AC_05_12 and AC_05_26 assert the new tab shows `data-draw-state=Revealing` and `isRevealing()`
  before the landing, with the default 3-second reveal.
- m2: a pure `ShowWinnerButtonState` maps CanDraw, a pending press and the draw's outcome to enabled.
- m3: `EntrantViewState` carries `HasWon`; the entered view shows "You are the winner!" while it is set.
- m4: AC-05-28 is unit-only.
- m5: `TestApi.DrawStateAsync` and `ExpectDrawAsync` over the draw endpoint; "one Win" assertions use
  `drawNumber` or the count of `hasWon`.
- m6: the overlay's live region stays in the page; only its text changes.
- Found while building: the starfield's highlight goes by name and every change passes one 400 ms
  spacing rule (only the latest change asked for is applied at the mark); a reveal that runs out with no
  `land` call stops highlighting after a 1.5-second grace, so a landing that arrives a little after the
  local end doesn't flicker to nothing first. The overlay spans the window less a margin and wraps, in
  place of the old `left: 50%` and `nowrap` (PR-UI-01).

## Code map

| Area | Files |
|---|---|
| Session engine (CAP-03 Phase 2 on `main`; this plan's Phases 1 and 3) | `src/PickAName.Core/Sessions/`: `RaffleSessionService.cs` (`Subscribe` `:372`, `SubscribeEnded` `:382`, `ResetAll` `:455`, `EndLocked` `:489` at `93e9611`), `.Entry.cs` (`RemoveLocked` `:465`, `HasWonLocked` `:543`), `RaffleSession.cs` (`:19-175`), `SnapshotSequencer.cs:9`, `SessionResults.cs`, `.Entry.cs`, `.Draw.cs`, `EntrantName.cs`, `DeviceEntryKey.cs`, `DrawPool.cs`, `IDrawRandom.cs`, `CryptoDrawRandom.cs`, `EntryState.cs`, `CaseFoldFull.cs`, `DrawView.cs`, `RemovalDelayText.cs`, `RaffleSessionOptions.cs`, `SessionActivity.cs` |
| Core registration | `src/PickAName.Core/CoreServiceCollectionExtensions.cs:13` (`TimeProvider.System` at `:15`, the session services at `:30-35`) |
| Activity events | `src/PickAName.Core/Telemetry/ActivityRecorder.cs:28` (`IActivityRecorder`), `Sessions/SessionActivity.cs:10`, `Telemetry/UserActivity.cs:55`; tests `tests/PickAName.Tests/TestHelpers/FakeActivityRecorder.cs` |
| Browser credential and presence (CAP-03 Phase 3; Phase 2) | `src/PickAName.UI/Security/HostBrowserMiddleware.cs`, `HostBrowser.cs`, `HostPresenceCircuitHandler.cs`, `EntrantPresenceCircuitHandler.cs` |
| Screens | `src/PickAName.UI/Components/Pages/Join.razor`, `Components/Sessions/HostScreen.razor`, `EntrantView.razor`, `StarfieldCalls.cs`, `RevealRemaining.cs`, `ShowWinnerButtonState.cs`, `JoinSubmitEventArgs.cs`, `Components/Layout/ReconnectModal.razor` and `.razor.js`, `wwwroot/PickAName.UI.lib.module.js` |
| Starfield and styles | `src/PickAName.UI/wwwroot/js/starfield.js`, `wwwroot/app.css`; scripts load in `src/PickAName.UI/Components/App.razor:17-18` (CAP-03 Phase 3 adds `starfield.js` there) |
| Configuration defaults | `src/PickAName.UI/appsettings.json` |
| Test endpoints | `src/PickAName.UI/Endpoints/TestEndpoints.cs` (`reset-sessions` `:21`, entrants `:42`, `AddEntrantRequest` `:84`) |
| Session engine tests (CAP-03 Phase 2) | `tests/PickAName.Tests/Sessions/` (`RaffleSessionServiceTests.cs`, `SessionActivityTests.cs`, `RaffleSessionExpiryTests.cs`), `TestHelpers/SessionFixture.cs` |
| Guard tests | `tests/PickAName.Tests/Architecture/` (`HtmlEscapingGuardTests.cs:21`; new `GlobalizationGuardTests` and `DrawRandomGuardTests`) |
| E2E fixtures, page objects, tests | `tests/PickAName.E2ETests/Fixtures/PlaywrightTestBase.cs:17-33`, `PageObjects/`, `Tests/EnterRaffleTests.cs`, `Tests/DrawWinnersTests.cs` |
| Load test | `tools/load/PickAName.LoadTest/`, `tools/load/README.md`, `.github/workflows/load-test.yml` |
| Replica size | `infra/modules/web-app.bicep:36-37` |
| Old site, for porting | branch `archive/original-site`: `PrizeWinner/Hubs/PrizeWinnerHub.cs` (`SelectWinner`), `Components/Pages/Home.razor` (the Joining and SessionJoined views, Show Winner, the overlay), `wwwroot/js/starfield.js` (`updateNames`, the winner style), `wwwroot/app.css` (`.starfield-winner-overlay`) |

## External references

- `RandomNumberGenerator.GetInt32`: a cryptographically strong generator that discards and retries to
  avoid modulo bias (learn.microsoft.com, .NET 10 API, checked 2026-12-21).
- `TimeProvider.CreateTimer` returns an `ITimer` (learn.microsoft.com, .NET 10 API, checked
  2026-12-21); `FakeTimeProvider` from Microsoft.Extensions.TimeProvider.Testing 10.3.0, already pinned.
- `CircuitOptions.DisconnectedCircuitMaxRetained` defaults to 100 and
  `DisconnectedCircuitRetentionPeriod` to 3 minutes (learn.microsoft.com, ASP.NET Core 10 API, checked
  2026-12-21).
- .NET globalization invariant mode is off unless `InvariantGlobalization`,
  `System.Globalization.Invariant` or `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT` turns it on
  (learn.microsoft.com, runtime configuration, checked 2026-12-21).
- Everything the CAP-03 plan lists (prerendered state persistence, the reconnection UI,
  `Page.RouteWebSocketAsync`, Container Apps prices) applies unchanged.
