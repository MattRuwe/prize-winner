# Implementation Plan — CAP-06 Manage Entrants

> **Status: Done** (2026-12-24).
>
> - **Phase 1**: Done 2026-12-24, verified in production (f80e658; 455 unit and 120 E2E tests pass)
>
> **History:** Plan written 2026-12-24.
> Round 1 (2026-12-24, overview v1.8.1): 0 critical, 1 major, 1 stakeholder, 6 minor, 0 dropped. Settled
> how the panel closes on a phone and that **Show Winner** hides it.
> Pre-build review (2026-12-24, overview v1.8.2): 0 critical, 1 major, 0 stakeholder, 5 minor, 0 dropped.
> Escape is heard at the document, wherever the focus is.
>
> **Verdict:** Stopped after round 1: both meaningful findings were local to the panel, and the engine
> design held up against the code. The pre-build review found only local points.
>
> Read [CAP-06](../specs/06-cap-manage-entrants.md) first, then its amendments: CAP-03-BR-14 and the
> Host screen row of CAP-03's UI table; CAP-04-UC-01 1.alt.4 and 1.alt.5, CAP-04-BR-07, CAP-04-WARN-05;
> CAP-05-BR-11 and CAP-05-UC-03.

## The short version

The host screen gets a **Manage people** button. The list behind it is hidden until the host opens
it, and choosing the button again hides it. Open, it shows everyone in the drawing from A to Z with a
search box, and a **Remove** button beside each name. Remove asks one question: **Remove** (they can
join again), **Remove and block** (their phone is kept out of this session), or **Cancel**. Blocked
people are listed in the same panel with **Unblock**.

Most of the hard part exists. The app already removes people whose phones have been away for two
minutes, in sessions set up that way: it frees the name, clears their wins and tells their phone. This
work lets the host cause the same removal, keeps a record of why a phone was removed so the phone shows
the right message, and adds the block.

Nothing is stored and no setting changes. Like every release, shipping it restarts the site and ends
any live session (CAP-03-BR-10), so it ships when no event is running.

### Phases

| Phase | What it covers | Ships alone | Users see a change | Status |
|---|---|---|---|---|
| 1 | Remove, block and unblock from the **Manage people** panel (CAP-06-UC-01, UC-02), and the phone's messages | Yes | Yes | Done 2026-12-24, verified in production (f80e658) |

One phase: the panel is useless without the engine, and the engine alone changes nothing anyone sees.

### Waiting on

| Item | From | Blocks |
|---|---|---|
| None | | |

## Before any code

None.

## Architecture calls

- **A1 The rules live in `RaffleSessionService`, in a new partial file `RaffleSessionService.Manage.cs`** (PR-ARCH-01, PR-ARCH-02, PR-ARCH-04). `RemoveByHost(sessionId, hostCredential, entrantId, block)` and `Unblock(sessionId, hostCredential, blockId)`, each one step under the store's lock, shaped like `SetQrEnlarged` (`RaffleSessionService.cs:227`): session, host credential, then state. Both return a result with an outcome, never throw for a refusal (PR-ARCH-05). Entrants are picked by `EntrantId`, never by name (CAP-06-BR-03).
- **A2 One record of why a device is out** (CAP-06-BR-06 to BR-08). `RaffleSession.RemovedEntries` (`RaffleSession.cs:63`) changes from device key → previous name to device key → `RemovedEntry(Name, Cause, BlockId, BlockSequence)`, with Cause one of Disconnected, Host, Blocked, Unblocked. The Blocked list is the entries whose cause is Blocked. Unblock changes the cause to Unblocked, which shows the plain form but still counts as a re-entry in CAP-04-AE-01 (AC-04-30). A second dictionary for blocks could disagree with this one.
- **A3 Host removal reuses `RemoveLocked`** (`RaffleSessionService.Entry.cs:465`), which gains the cause (PR-ARCH-07). It already frees the name and the device, stops the timer, discards wins through `RemoveWinsLocked` (`RaffleSessionService.Draw.cs:234`) and tells the phone and the host tabs. The disconnect timer and `RemoveDisconnectedNow` pass Disconnected.
- **A4 The engine says which message a phone shows.** `EntryState.Removed` (a bool) becomes a nullable cause with its message, and `OpenEntryResult` and `AttachEntryResult` carry the cause with the message, so `EntrantView` stops building CAP-04-WARN-05 itself (`EntrantView.razor:239`). `OpenEntryOutcome`, `AttachEntryOutcome` and `EntryOutcome` each gain Blocked.
- **A5 The block is checked in `TryEnter` right after the host check** (`RaffleSessionService.Entry.cs:96`), before the name checks, so a blocked phone never gets a name error (CAP-06-BR-07).
- **A6 A blocked phone hears about an unblock.** After a removal the phone's tab has no subscription but the session's end, and only the entry form subscribes to that (`EntrantView.razor:202`), so the Blocked screen subscribes to it too (AC-06-30). A tab showing CAP-06-WARN-03 calls `WatchBlock(sessionId, credential, onUnblocked)`, which under the lock either adds a watcher or answers that the device isn't blocked any more, so an unblock can't fall in between. Unblock calls that device's watchers after the lock. Watchers go when the tab does and when the session ends.
- **A7 The snapshot carries what the panel shows.** `EntrantSnapshot` gains `HasWon` (landed wins only, `HasWonLocked`, `RaffleSessionService.Entry.cs:547`, so the panel can't give a reveal away) and `RaffleSessionSnapshot` gains `Blocked`, newest first, as (BlockId, Name). Never the device key (NF-SEC-06). Snapshots go only to host tabs. Whether someone has won is worked out once per snapshot from a set of winners, not by a search per entrant, because a snapshot is built on every join with up to 500 entrants.
- **A8 Sorting and searching are a pure class, `PeopleList`, in the UI project.** Search is `EntrantName.Key` of the prepared search text contained in `EntrantName.Key` of the name (CAP-06-CALC-01). Order is `StringComparer.InvariantCultureIgnoreCase`, with the entrant id to break ties, so É sorts with E. Keys are kept per entrant while the panel is open.
- **A9 The panel is its own component, `ManagePeople.razor`, over the sky beside the rail**, never over the QR code (CAP-06-BR-11; PR-UI-08). On screens 760 px and narrower it covers the whole screen below the top bar, since there is no room beside the QR code; the page under it doesn't move. That hides **Manage people**, so the panel has its own **Close**, always in view while the lists scroll. `ShowWinner` in `HostScreen` closes the panel in its own tab before it draws (CAP-06-DEC-14). It renders as a sibling of `.rail`, as `entrant-list` does (`HostScreen.razor:115`): `.rail` is its own layer at `z-index: 1` (`app.css:67`), so nothing inside it can rise above the winner overlay at 2. `HostScreen` holds whether it is open, false at the start and set back to false when `QrEnlarged` changes. While hidden the panel isn't rendered, so no names are in the page. The button carries `aria-expanded`.
- **A10 The remove box is drawn inside the panel, not with `IDialogService`**, because it has to follow the live snapshot: a reveal disables its buttons (CAP-06-UC-01 6.exc.2) and a landing adds the line about the win. It is an `alertdialog` that takes focus on **Cancel**, and Escape closes the box first, then the panel (PR-UI-11, PR-UI-12). Focus goes to the search box when the panel opens, to the panel itself when the box closes (the row it came from may be gone), and back to **Manage people** when the panel collapses, except when **Show Winner** collapsed it: a second press of Space must not reopen the panel over the reveal. The focus rules alone can't keep Escape working (an unblocked row takes its focused button with it, and the rail stays usable beside the panel), so Escape is listened for at the document while the panel is open, in `PickAName.UI.lib.module.js`, and ignored while a dialog is open. That file already handles Escape for the copy-failed message (`:55`); when both are open, one press closes one thing: the copy-failed message first.
- **A11 One activity event** (CAP-06-DEC-11, PR-SEC-12): `EntrantRemovedByHost`, category Delete, with sessionId, entrantCount, blocked and hadWon, recorded after the lock.

## Phases

### Phase 1 — Remove, block and unblock

Before building this phase, run a single clean-context review of this phase alone against the
code as it stands then (Phase 7 reviewer prompt).

Needs: nothing.

**Engine** (`src/PickAName.Core/Sessions/`)
- [x] `RaffleSession.cs`: `RemovedEntry` and its cause in place of the previous name (`:63`); block watchers; `EntrantSnapshot.HasWon` (`:270`) and `RaffleSessionSnapshot.Blocked` (`:252`), filled in `ToSnapshot` (`:141`) — A2, A6, A7, CAP-06-BR-02
- [x] `RaffleSessionService.Manage.cs` (new): `RemoveByHost`, refusing an unknown session, another browser, a reveal in progress and an entrant already gone, in that order; `Unblock`, where an unknown or already lifted block changes nothing and is not an error; `WatchBlock` — CAP-06-BR-01, BR-03 to BR-05, BR-08, UC-01, UC-02
- [x] `RaffleSessionService.Entry.cs`: `RemoveLocked` takes the cause (`:465`); `OpenEntry` (`:49`), `TryEnter` (`:96`) and `AttachEntry` (`:205`) answer by cause — A3 to A5, CAP-06-BR-06, BR-07
- [x] `EntryState.cs`, `SessionResults.cs`: the cause, the Blocked outcomes, `RemovePersonResult`, `UnblockResult`; CAP-06-WARN-01 to WARN-04 in a new `ManageMessages` — A4
- [x] `SessionActivity.cs`: `EntrantRemovedByHost` — A11, CAP-06-AE-01
- [x] Test data reset: `DiscardEntrantsLocked` (`RaffleSessionService.cs:615`) already clears the removed entries for a reset and an ended session; it clears the block watchers too — CAP-06-BR-08

**Host screen** (`src/PickAName.UI/Components/Sessions/`)
- [x] `HostScreen.razor`: **Manage people** in both views' controls (`:62`, `:95`), the open flag, closed on a view switch and by **Show Winner** — CAP-06-BR-11, CAP-03-BR-14
- [x] `ManagePeople.razor` (new): the search box, the people list with "Winner" and **Remove**, the **Blocked** list with **Unblock**, the empty and no-match lines, the remove box, **Close**, focus, and CAP-06-WARN-04, which clears on the next action. **Remove** is disabled while `Draw.State` is Revealing. With no host credential it reloads the page, as `SetQrEnlarged` does — CAP-06-UC-01, UC-02, BR-02, BR-03, BR-05, BR-10
- [x] `PeopleList.cs` (new): order and search — A8, CAP-06-CALC-01
- [x] `app.css`: the panel beside the rail (`--pan-rail`), above the winner overlay and below the reconnect notice; full width at 760 px and under; rows a finger can hit; the enlarged view still fits without scrolling with the extra button at 1280×900, 1024×768 and 375×667. At 375×667 the third button wraps to a new row and pushes "No one has joined yet…" off a view that can't scroll: raise the `17.5rem` allowance in the narrow `.host-enlarged .qr-image` rule or tighten the footer — A9, CAP-03-BR-14, PR-UI-01

**Phone**
- [x] `EntrantViewState.cs`: a Blocked screen; a host removal shows the form with CAP-06-WARN-02 and an empty name field; the existing null Prefill means "leave the field as typed", so emptying it needs its own value. `FromOpen` (`:76`), `FromAttach` (`:88`) and `AfterEntry` (`:103`) all fall back to Ended, so each maps Blocked by name — CAP-06-BR-06, BR-07
- [x] `EntrantView.razor`: show CAP-06-WARN-03 with no form, watch for the unblock and the session's end, then show the empty form — A6, CAP-06-UC-02 step 4

**Docs**
- [x] Spec statuses, the overview rows and this plan in the same commit; anything learned goes in `docs/dev/`

**Unit tests** (expected values from the spec or hand arithmetic, never from running the code):
- [x] `ManageEntrantsTests`: remove (AC-06-06, AC-06-08, AC-06-24), block and refused entry (AC-06-09 to AC-06-11), unblock with its watcher (AC-06-12, AC-06-25), wins (AC-06-13 to AC-06-16), a reveal (AC-06-17), a stale pick with the name taken again (AC-06-19), another browser (AC-06-20), the session's end (AC-06-26)
- [x] `ManageEntrantsTests`: a removal and an unblock racing an entry from the same device leave either the entry or the block, never both (CAP-06-BR-07)
- [x] `PeopleListTests`: order and search (AC-06-01, AC-06-03, CAP-06-CALC-01's example, "É", "ß")
- [x] `EntrantViewStateTests`: the phone's screens by cause, through the open, the attach and a refused entry (AC-06-07 to AC-06-10, AC-06-12); CAP-04-WARN-05 still shows after a disconnect (AC-04-21)
- [x] `SessionActivityTests`: the event's exact properties, and none for a refusal or an unblock (AC-06-23)
- [x] Existing tests that build `EntryState`, `OpenEntryResult`, `AttachEntryResult` and `EntrantSnapshot` move to the new shapes without loosening what they assert

**Integration tests:**
- [x] None: nothing is stored and nothing needs Docker.

**End-to-end tests:** `ManageEntrantsTests`, with a page object for the panel
- [x] Hidden at first, expands, collapses, and closes on a refresh and a view switch; the QR code's box is the same before and after; other host tabs show no panel (AC-06-01, AC-06-02, AC-06-27)
- [x] Search, a live join, cancel (AC-06-03 to AC-06-05)
- [x] Remove: count and names on two host tabs, the phone's message and empty field, entering again (AC-06-06, AC-06-07)
- [x] Block, the join link and the join code refused, unblock, entering again (AC-06-09, AC-06-10, AC-06-12)
- [x] Removing the winner on screen clears the overlay (AC-06-14); **Remove** disabled during a reveal, and in an open box (AC-06-17, AC-06-18)
- [x] The connection down: CAP-03-WARN-05 and nothing changes (AC-06-21); a name with markup shows as typed (AC-06-22)
- [x] At 375×667 the panel opens, removes someone and closes with **Close**, with no sideways scrolling; Escape closes the box, then the panel, and still closes the panel after an **Unblock** and after a click in the rail (AC-06-28, PR-UI-01)
- [x] **Show Winner** hides the panel in its own tab only (AC-06-29); a blocked phone shows the session ending (AC-06-30)
- [x] `QrViewTests` (AC-03-28, AC-03-30): **Manage people** joins the controls that must be in view, with a zero-entrant check at 375×667; the class runs in the final run with `ManageEntrantsTests`

**Users see:** a **Manage people** button on the host screen; a removed person's phone says the host
removed them. **Verify in production:** on picka.name, start a session, enter from a second browser,
remove it, enter again, block it, unblock it; then find the two `EntrantRemovedByHost` events, with no
name in them, using `docs/dev/production-logs.md`.

## Risks

| Risk | Mitigation |
|---|---|
| The room sees the list on the projector while the host uses it | Hidden by default, and it opens only in the tab that asked, so a host with a second tab can manage people there (CAP-06-DEC-09, DEC-13) |
| Someone blocked comes back in a private window | A known limit without accounts (CAP-06-DEC-10); the host removes them again |
| The extra button pushes the enlarged view into scrolling on a small laptop | Checked at 1024×768 in the E2E run (CAP-03-BR-14) |
| 500 names in the panel slow each keystroke | Keys are worked out once per entrant (A8) |

## Spec corrections

### Planning (2026-12-24, overview v1.8.0)

- None.

### Review round 1 (2026-12-24, overview v1.8.1)

- CAP-06-BR-11, AC-06-28: a **Close** button and where the focus goes (M1, m1).
- CAP-06-DEC-14, AC-06-29: **Show Winner** hides the panel in that tab (S1, stakeholder).
- CAP-06-BR-08, AC-06-30: a blocked phone sees the session end, and an unblocked phone's next entry counts as a re-entry (m2, m6).
- CAP-06-UC-01 6.exc.1: when CAP-06-WARN-04 clears (m4).
- Plan only: `EntryState` carries the message (m5); `QrViewTests` and a 375-pixel check (m3).

### Pre-build review (2026-12-24, overview v1.8.2)

- CAP-06 UI table: no focus move after **Show Winner** (m4). AC-06-28: Escape works wherever the focus is (M1).
- AC-03-28 and AC-03-30 name **Manage people** (m5).
- Plan only: the panel's place in the page (m1), the 375×667 allowance (m2), the three phone mappings (m3).

## Code map

| Area | Files |
|---|---|
| Removal today | `src/PickAName.Core/Sessions/RaffleSessionService.Entry.cs:465`, `RaffleSessionService.Draw.cs:234` |
| Session state and snapshot | `src/PickAName.Core/Sessions/RaffleSession.cs:63`, `:141`, `:252` |
| Host actions, the pattern to follow | `src/PickAName.Core/Sessions/RaffleSessionService.cs:227` |
| Host screen | `src/PickAName.UI/Components/Sessions/HostScreen.razor:62`, `:95` |
| Phone | `src/PickAName.UI/Components/Sessions/EntrantView.razor:225`, `EntrantViewState.cs:110` |
| Names compared | `src/PickAName.Core/Sessions/EntrantName.cs:92` |

## External references

None.
