# CAP-05: Draw Winners

| Field | Value |
|-------|-------|
| Status | ✓ Implemented — 2026-12-22; CAP-06's amendment to BR-11 and UC-03 implemented 2026-12-24; the looks (CAP-07) 2026-12-26 |
| Last Updated | 2026-12-24 (amended by CAP-06: BR-11, UC-02, UC-03); 2026-12-26 amended by CAP-07: BR-07 |
| Implementation Plan | [enter-and-draw-implementation.md](../plans/enter-and-draw-implementation.md) |

[← Back to Overview](00-specification-overview.md)

## Description

Lets the host draw winners in front of the room. Each press of **Show Winner** on the host screen
picks one winner at random from the entrants who haven't won yet in this round, plays a few seconds
of suspense in the name starfield, then lands on the winner with an overlay that every host
tab shows. The winner's phone says "You are the winner!" and keeps saying it for the rest of the
session. Once everyone has won, the host is told and the next draw includes everyone again, as on
the old site. This is the moment the product exists for: a fair, visible draw that the room can
watch.

## Personas Involved

- **P-01 Host:** Initiator — presses Show Winner and announces the result to the room.
- **P-02 Entrant:** Recipient — learns on their own phone that they won.

## Dependencies

- **Depends on:** CAP-03 (Host a Raffle Session) — draws happen on a live session's host screen,
  only from its host browser, and stop when the session ends. CAP-04 (Enter a Raffle) — the entrants
  are who is drawn, and the entrant's phone shows the win.
- **Required by:** CAP-06 (Manage Entrants) — removing someone clears their wins, and its
  panel marks winners.

## Information Flows

**CAP-04-IF-01: Entrants for the draw** (defined in CAP-04)
- **Direction:** Inbound from CAP-04
- **Trigger:** An entrant enters or is removed.
- **Data Passed:** Entrant (entrantId, name, state)
- **Expected Behavior:** Every current entrant, connected or disconnected, can be drawn
  (CAP-05-BR-02). A removed entrant's wins are discarded, and if they are the winner on screen the
  overlay clears (CAP-05-BR-11).

**CAP-03-IF-02: Session ended** (defined in CAP-03)
- **Direction:** Inbound from CAP-03
- **Trigger:** The session ends for any reason.
- **Data Passed:** RaffleSession (sessionId, endReason)
- **Expected Behavior:** No further draws are accepted; a reveal in progress stops and never lands
  (CAP-05-BR-10); the session's wins cease to exist.

**CAP-03-IF-03: Host screen state** (defined in CAP-03; this capability is a sender)
- **Direction:** Outbound to CAP-03
- **Trigger:** A draw starts, its reveal lands, a winner on screen is removed, or the pool-reset
  notice appears or clears.
- **Data Passed:** Win (entrant name, round), reveal state, pool-reset notice
- **Expected Behavior:** Every open host tab shows the same reveal, overlay and notice within 2
  seconds (CAP-03-BR-09, CAP-05-BR-07).

**CAP-05-IF-01: Win shown on the winner's phone**
- **Direction:** Outbound to CAP-04
- **Trigger:** A draw's reveal lands on an entrant (CAP-05-UC-01 step 8).
- **Data Passed:** Win (entrantId)
- **Expected Behavior:** The entered view on that entrant's device shows "You are the winner!" within
  2 seconds, or when the device next connects, and keeps it for the rest of the session
  (CAP-05-BR-09).

## Use Cases

### CAP-05-UC-01: Draw a Winner

**Triggering Persona:** P-01 Host

**Preconditions:**
- The session is live and this browser is its host (CAP-03-BR-03), showing the host screen in the standard view (CAP-03-BR-14; the draw engine refuses a draw while the session is in the enlarged QR view).
- The session has at least one entrant, and no reveal is playing.

**Primary Flow:**
1. Host chooses **Show Winner**.
2. System works out the eligible entrants (CAP-05-CALC-01): every current entrant, connected or
   disconnected, with no win in the current round.
3. System picks one of them uniformly at random (CAP-05-BR-03) and records the Win in the current
   round. The winner is fixed from this moment (CAP-05-BR-08).
4. System clears the previous winner's overlay and highlight, disables **Show Winner** on every host
   tab, and starts the reveal on every host tab within 2 seconds (CAP-05-BR-07).
5. For CAP-05-CFG-01 (default 3 seconds), the starfield cycles through the entrants' names,
   highlighting them in turn, without showing who will win.
6. The reveal lands: the winner's name is highlighted in the starfield and the winner
   overlay, with the winner's name, appears on every host tab (CAP-07).
7. System enables **Show Winner** again once CAP-05-CFG-02 (default 2 seconds) has passed since the
   landing (CAP-05-BR-13), and shows CAP-05-WARN-01 if everyone has now won (CAP-05-BR-05).
8. The winner's phone shows "You are the winner!" within 2 seconds of the landing (CAP-05-IF-01).
9. The overlay stays until the next draw starts, across refreshes and new host tabs.

**Alternative Flows:**
- **2.alt.1 Every current entrant has already won in this round:**
  - 2.alt.1.1 System starts a new round: every current entrant is eligible again (CAP-05-BR-04).
    CAP-05-WARN-01 clears.
  - 2.alt.1.2 Continue at step 3.
- **4.alt.1 A host tab opens or refreshes during the reveal:**
  - 4.alt.1.1 The tab shows the rest of the reveal and lands with the other tabs.
- **8.alt.1 The winner's phone is disconnected (a session that keeps disconnected entrants):**
  - 8.alt.1.1 The draw is unaffected; the phone shows "You are the winner!" when it next connects
    (CAP-04-UC-02).

**Exception Flows:**
- **1.exc.1 The session has no entrants:**
  - 1.exc.1.1 **Show Winner** is disabled, and a draw request reaching the system anyway changes
    nothing (CAP-05-BR-06).
- **1.exc.2 A reveal is playing (a second press, or a press in another host tab):**
  - 1.exc.2.1 **Show Winner** is disabled; a request reaching the system anyway changes nothing.
    One press makes one draw (CAP-05-BR-06).
- **1.exc.3 The host's connection is down:**
  - 1.exc.3.1 System shows CAP-03-WARN-05 and makes no draw; the host retries once reconnected.
- **2.exc.1 The last entrant was removed between the press and the draw:**
  - 2.exc.1.1 System makes no draw; **Show Winner** is disabled because there are no entrants.
- **5.exc.1 The session ends during the reveal:**
  - 5.exc.1.1 The end wins: the reveal stops and never lands, and CAP-03-UC-03 steps 4–6 (or
    CAP-03-UC-04) apply. The winner's phone shows CAP-03-WARN-04, not a win (CAP-05-BR-10).
- **5.exc.2 The winner is removed during the reveal (a session that doesn't keep disconnected
  entrants; CAP-04-UC-03):**
  - 5.exc.2.1 The reveal stops without landing, the Win is discarded, and **Show Winner** is enabled
    on every host tab within 2 seconds (CAP-05-BR-11). Nothing is drawn automatically.

**Emits:** `CAP-05-AE-01 WinnerDrawn` (Create) — sessionId, roundNumber, drawNumber, eligibleCount, entrantCount, startedNewRound

**Postconditions:**
- The session holds one more Win, in the current round.
- Every host tab shows the winner's overlay; the winner's phone shows "You are the winner!".

### CAP-05-UC-02: See That I Won

**Triggering Persona:** P-02 Entrant

**Preconditions:**
- The entrant holds an entry in a live session (CAP-04) and has been drawn at least once.

**Primary Flow:**
1. The entrant looks at their phone, which shows the entered view (CAP-04-UC-02).
2. System shows "You are the winner!" under the entrant's name, and keeps showing it after later
   draws, after a new round starts, and after a refresh or reconnect, until the session ends
   (CAP-05-BR-09).

**Alternative Flows:**
- **2.alt.1 The entrant is removed (CAP-04-UC-03, or by the host, CAP-06-UC-01):**
  - 2.alt.1.1 Their wins are discarded; if they return they see CAP-04-WARN-05 (or, after a host
    removal, CAP-06-WARN-02 or CAP-06-WARN-03) and, if they enter
    again, no win (CAP-04-BR-07, CAP-05-BR-11).

**Exception Flows:**
- **2.exc.1 The session ends:**
  - 2.exc.1.1 The phone shows CAP-03-WARN-04 in place of the entered view.

**Postconditions:**
- Every entrant who has won in this session, and only they, see "You are the winner!".

### CAP-05-UC-03: Clear a Removed Winner

**Triggering Persona:** System

**Preconditions:**
- An entrant who has won is removed: after being disconnected for CAP-04-CFG-01 in a session that
  doesn't keep disconnected entrants (CAP-04-UC-03), or by the host in any session (CAP-06-UC-01).

**Primary Flow:**
1. System discards every Win of that entrant. The entrant no longer counts toward "everyone has won"
   (CAP-05-CALC-02).
2. If that entrant is the winner the overlay shows, every host tab clears the overlay and the
   starfield highlight within 2 seconds; the host screen shows no winner until the next draw.
3. System re-checks CAP-05-BR-05: CAP-05-WARN-01 shows or clears to match the remaining entrants.

**Alternative Flows:**
- **2.alt.1 The removed entrant is an earlier winner, not the one on screen:**
  - 2.alt.1.1 The overlay stays; only step 1 and step 3 apply.

**Postconditions:**
- No Win of the removed entrant remains, and no host tab shows them as a winner.

## UI Behavior & Display States

| View | Empty State | Loading State | Default Sort | Pagination | Key Interactions |
|------|-------------|---------------|--------------|------------|------------------|
| Host screen, draw controls (within CAP-03's host screen; standard view only, none of this shows in the enlarged QR view, CAP-03-BR-14) | With no entrants, **Show Winner** is disabled; no overlay before the first draw | **Show Winner** disabled while a draw is being made, while the reveal plays, and for CAP-05-CFG-02 (default 2 seconds) after it lands | Starfield: no order | None | **Show Winner** (no confirmation); reveal of CAP-05-CFG-01 seconds; then the winner highlighted in the starfield and the winner overlay (CAP-07) until the next draw; CAP-05-WARN-01 near **Show Winner** when everyone has won; CAP-03-WARN-05 when the connection is down. Every host tab shows the same thing, in the session's look (CAP-07) |
| Entered view (phone, CAP-04), in the session's look (CAP-07) | No winner line until the entrant wins | As CAP-04 | n/a | None | "You are the winner!" below the name once the entrant has won, for the rest of the session. Phones of entrants who haven't won show no change during or after a draw |

## Calculation Logic

**CAP-05-CALC-01: Choosing a winner.**
1. Entrants = the session's current entrants (CAP-04 state Connected or Disconnected). The host is
   never an entrant (CAP-03-BR-12).
2. If Entrants is empty, no draw is made.
3. Eligible = Entrants with no Win in the current round. If Eligible is empty (everyone has won in
   this round), the round number goes up by one and Eligible = Entrants.
4. Pick one member of Eligible, each with probability 1 ÷ (number of Eligible), from a source that
   neither the host nor any entrant can predict or influence.
5. Record a Win for that entrant in the current round, with the next draw number.
- Worked example: Ana, Ben and Cy enter (round 1). Draw 1: Eligible = {Ana, Ben, Cy}, each 1/3;
  Ben wins. Draw 2: {Ana, Cy}, each 1/2; Cy wins. Draw 3: {Ana}, Ana wins with certainty;
  CAP-05-WARN-01 shows. Dee enters: the notice clears (Dee hasn't won). Draw 4: {Dee}; Dee wins;
  the notice shows again. Draw 5: round 2 starts; Eligible = {Ana, Ben, Cy, Dee}, each 1/4. With a
  single entrant, every draw picks that entrant, and the notice shows after each one.

**CAP-05-CALC-02: Everyone has won.**
- True when the session has at least one current entrant and every current entrant has a Win in the
  current round. A removed entrant is not a current entrant; a new entrant has no Win, so their entry
  makes it false.
- Worked example: round 1, entrants Ana (won) and Ben (won): true. Ben is removed after a
  disconnect: still true (Ana has won). Cy enters: false.

## Data Entities

### Win

| Attribute | Type | Required | Constraints | Description |
|-----------|------|----------|-------------|-------------|
| winId | identifier | Yes | Unique within the session, system-generated; never shown | Identifies the win |
| sessionId | identifier | Yes | A live RaffleSession (CAP-03) | Session of the draw |
| entrantId | identifier | Yes | A current Entrant of the session (CAP-04) | Who won |
| roundNumber | number | Yes | Integer ≥ 1; the session's current round when drawn | Pool round of the win |
| drawNumber | number | Yes | Integer ≥ 1; counts the session's draws in order, across rounds | Order of the draw |
| drawnAt | date-time | Yes | System-set at the press | When the winner was picked |
| revealLandsAt | date-time | Yes | drawnAt + CAP-05-CFG-01 | When the overlay and the winner's phone show the result |

**Concrete Example:**
> winId = "w-0007", sessionId = "k7Qm2xVt9LpR", entrantId = "e-0042", roundNumber = 2,
> drawNumber = 7, drawnAt = 2026-12-21T20:15:02Z, revealLandsAt = 2026-12-21T20:15:05Z
> (the overlay on every host tab shows "Sam Lee")

**Relationships:**
- Win belongs-to Entrant (owned by CAP-04)
- Win belongs-to RaffleSession (owned by CAP-03)
- Created by the system when the host chooses Show Winner. Discarded when its entrant is removed
  (CAP-05-BR-11) or the session ends (CAP-03-BR-06). It has no status.

### RaffleSession (owned by CAP-03)

Attributes this capability adds:

| Attribute | Type | Required | Constraints | Description |
|-----------|------|----------|-------------|-------------|
| currentRound | number | Yes | Integer ≥ 1; starts at 1; goes up by one when a draw starts a new round (CAP-05-CALC-01 step 3) | The pool round now in progress |
| drawState | enum | Yes | Ready, Revealing; starts Ready | Whether a reveal is playing |
| shownWin | identifier | No | The latest Win, while its entrant is current; absent before the first draw and after CAP-05-UC-03 step 2 | The winner the overlay shows |
| showWinnerLockedUntil | date-time | No | Landing + CAP-05-CFG-02; measured as elapsed time; absent before the first landing | Until when **Show Winner** stays disabled after a landing (CAP-05-BR-13) |

**Concrete Example:**
> currentRound = 2, drawState = Ready, shownWin = "w-0007"

**State Transitions (drawState):**

| From State | To State | Trigger | Conditions |
|------------|----------|---------|------------|
| Ready | Revealing | Host chooses Show Winner (CAP-05-UC-01 step 3) | Session live; at least one entrant |
| Revealing | Ready | CAP-05-CFG-01 has passed since the press (CAP-05-UC-01 step 6) | The winner is still a current entrant |
| Revealing | Ready | The winner is removed during the reveal (CAP-05-UC-01 5.exc.2) | shownWin becomes absent |

When the session ends in either state, the session and its wins are discarded (CAP-03-BR-06).

### Entrant (owned by CAP-04)

Relied on, not changed: entrantId, name, state.

## Business Rules

| Rule ID | Rule Statement | Type | Enforcement Point |
|---------|----------------|------|-------------------|
| CAP-05-BR-01 | Only the session's host browser MAY draw (CAP-03-BR-03). The winner MUST be picked by the system itself, never by the host's device (NF-SEC-04) | Authorization | CAP-05-UC-01 step 1 |
| CAP-05-BR-02 | Every current entrant, connected or disconnected, MUST be eligible unless they already have a Win in the current round (CAP-05-CALC-01). The host MUST never be eligible | Calculation | CAP-05-UC-01 step 2 |
| CAP-05-BR-03 | Each draw MUST pick exactly one winner, each eligible entrant with equal probability, from a source neither the host nor any entrant can predict or influence (CAP-05-CALC-01 step 4) | Calculation | CAP-05-UC-01 step 3 |
| CAP-05-BR-04 | IF every current entrant has a Win in the current round (CAP-05-CALC-02) THEN the next draw MUST start a new round in which every current entrant is eligible again. Wins from earlier rounds MUST be kept until the session ends (for CAP-05-BR-09) | Sequencing | CAP-05-UC-01 2.alt.1 |
| CAP-05-BR-05 | WHILE CAP-05-CALC-02 is true and no reveal is playing, every host tab in the standard view (CAP-03-BR-14) MUST show CAP-05-WARN-01. It MUST clear when the next draw starts or when it stops being true (a new entrant) | Notification | CAP-05-UC-01 step 7 and 2.alt.1.1; CAP-05-UC-03 step 3 |
| CAP-05-BR-06 | **Show Winner** MUST be enabled only when the session has at least one current entrant, drawState is Ready, the post-landing lockout has passed (CAP-05-BR-13) and the session is in the standard view (CAP-03-BR-14). A draw request when there are no entrants, during the lockout, while the session is in the enlarged QR view, or while a reveal is playing (including simultaneous presses in several host tabs), MUST change nothing, so one reveal yields one Win | Constraint | CAP-05-UC-01 1.exc.1, 1.exc.2, 2.exc.1 |
| CAP-05-BR-07 | The reveal MUST last CAP-05-CFG-01 (default 3 seconds) from the press, cycling through entrants' names in the starfield without making the winner distinguishable before it lands, and with nothing on screen flashing more than three times a second. It then MUST land: the winner highlighted in the starfield and the overlay with the winner's name shown until the next draw starts (hidden while the host screen is in CAP-03's enlarged QR view, CAP-03-BR-14). Every host tab MUST start the reveal within 2 seconds of the press and show the same winner landing; a tab opened during the reveal MUST show its remainder; a tab opened after it MUST show the overlay. The starfield, the highlight and the overlay take the form the session's look gives them (CAP-07); names on screen may be only some of the entrants (CAP-07-BR-06, BR-08) | Constraint | CAP-05-UC-01 steps 4–6, 9 and 4.alt.1 |
| CAP-05-BR-08 | The winner MUST be fixed at the press. Entrants who enter during the reveal, or other entrants removed during it, MUST NOT change the result | Sequencing | CAP-05-UC-01 step 3 |
| CAP-05-BR-09 | The winner's phone MUST show "You are the winner!" within 2 seconds after the reveal lands, and MUST NOT show it before. IF the phone is disconnected THEN it MUST show it when it next connects. An entrant who has won MUST keep seeing it for the rest of the session, after later draws, new rounds, refreshes and reconnects. Phones of entrants who haven't won MUST show no change | Notification | CAP-05-UC-01 step 8; CAP-05-UC-02 step 2 |
| CAP-05-BR-10 | IF the session ends during a reveal THEN the end MUST win: the reveal stops without landing, no phone shows a win, and CAP-03's end behavior applies. After a session ends no draw MUST be accepted | Sequencing | CAP-05-UC-01 5.exc.1 |
| CAP-05-BR-11 | IF an entrant is removed (CAP-04-BR-06, or by the host, CAP-06-BR-04) THEN the system MUST discard all their Wins. IF they are the winner on screen or in a reveal THEN every host tab MUST clear the overlay and highlight (or stop the reveal without landing) within 2 seconds and enable **Show Winner** where CAP-05-BR-06 allows; the system MUST NOT draw again by itself | Constraint | CAP-05-UC-03; CAP-05-UC-01 5.exc.2 |
| CAP-05-BR-12 | IF the host's connection is down when they choose Show Winner THEN the system MUST make no draw and show CAP-03-WARN-05 | Validation | CAP-05-UC-01 1.exc.3 |
| CAP-05-BR-13 | WHEN a reveal lands, **Show Winner** MUST stay disabled on every host tab for CAP-05-CFG-02 (default 2 seconds), measured as elapsed time, so the winner stays on screen at least that long; a draw request during it MUST change nothing. A value of 0 means no lockout | Sequencing | CAP-05-UC-01 step 7 |

## Configuration Points

| Config ID | Name | Default Value | Valid Range | Configured By | Description |
|-----------|------|---------------|-------------|---------------|-------------|
| CAP-05-CFG-01 | Reveal duration | 3 seconds | 1–10 seconds | Deployment | How long the names cycle before the winner lands (CAP-05-BR-07) |
| CAP-05-CFG-02 | Post-landing lockout | 2 seconds | 0–10 seconds | Deployment | How long **Show Winner** stays disabled after a winner lands (CAP-05-BR-13) |

## Acceptance Criteria

| ID | Criterion |
|----|-----------|
| AC-05-01 | GIVEN a live session with no entrants, THEN Show Winner is disabled on every host tab; GIVEN one entrant, THEN it is enabled |
| AC-05-02 | GIVEN entrants Ana, Ben and Cy, WHEN the host chooses Show Winner, THEN exactly one of them becomes the winner and the session holds one Win in round 1 |
| AC-05-03 | GIVEN entrants Ana, Ben and Cy at the start of a round, WHEN that first draw is repeated 30,000 times (each in a fresh session or round), THEN each of them is picked between 9,500 and 10,500 times (6 standard deviations either side of 10,000, so a fair draw fails this about once in 350 million runs) |
| AC-05-04 | GIVEN round 1 in which Ben and Cy have won, WHEN the host draws, THEN Ana wins |
| AC-05-05 | GIVEN every current entrant has won in round 1, THEN every host tab shows CAP-05-WARN-01; WHEN the host draws, THEN the notice clears, round 2 starts and any entrant can win |
| AC-05-06 | GIVEN CAP-05-WARN-01 shows, WHEN a new entrant joins, THEN the notice clears within 2 seconds and the next draw picks the new entrant |
| AC-05-07 | GIVEN a session that keeps disconnected entrants and its only entrant has a disconnected phone, WHEN the host draws, THEN that entrant wins, and their phone shows "You are the winner!" when it reconnects |
| AC-05-08 | GIVEN a draw, WHEN the host chooses Show Winner, THEN for 3 seconds the starfield cycles through names with no overlay and no winner highlight, then the winner's name is highlighted and shows in the winner display of the session's look (CAP-07) |
| AC-05-09 | GIVEN a reveal is playing, THEN Show Winner is disabled on every host tab, and a draw request sent anyway records no second Win |
| AC-05-10 | GIVEN two host tabs, WHEN Show Winner is chosen in both at the same moment, THEN exactly one Win is recorded and both tabs land on the same winner |
| AC-05-11 | GIVEN two host tabs, WHEN the host draws in one, THEN the other starts its reveal within 2 seconds and lands on the same winner |
| AC-05-12 | GIVEN a reveal is playing, WHEN a host tab refreshes or a new host tab opens, THEN it shows the rest of the reveal and lands on the same winner; GIVEN the reveal has landed, WHEN a host tab refreshes, THEN it shows the overlay for that winner |
| AC-05-13 | GIVEN a winner's overlay is showing, WHEN the host draws again, THEN the overlay clears as the new reveal starts and the new winner's overlay replaces it when it lands |
| AC-05-14 | GIVEN a draw, THEN the winner's phone shows "You are the winner!" within 2 seconds after the reveal lands and not before it lands; phones of other entrants show no change |
| AC-05-15 | GIVEN Ana won draw 1, WHEN Ben wins draw 2 and round 2 starts later, THEN Ana's phone still shows "You are the winner!", including after a refresh |
| AC-05-16 | GIVEN a reveal is playing, WHEN the host ends the session (or it expires), THEN the reveal never lands, every host tab returns to the home page and the winner's phone shows CAP-03-WARN-04 and never "You are the winner!" |
| AC-05-17 | GIVEN a session that doesn't keep disconnected entrants and Sam's overlay is showing, WHEN Sam is removed after 2 minutes disconnected, THEN within 2 seconds every host tab clears the overlay and highlight, no other winner is drawn, and Show Winner stays enabled if entrants remain |
| AC-05-18 | GIVEN a session that doesn't keep disconnected entrants and a reveal is playing for Sam, WHEN Sam is removed, THEN the reveal stops without landing, no Win for Sam remains and Show Winner is enabled within 2 seconds |
| AC-05-19 | GIVEN Sam won in round 1 and was removed, WHEN Sam's phone enters again, THEN the phone shows no win and the new entry is eligible in round 1 |
| AC-05-20 | GIVEN Ana (won) and Ben (not won) in round 1, WHEN Ben is removed, THEN CAP-05-WARN-01 shows within 2 seconds |
| AC-05-21 | GIVEN a reveal is playing for Ana, WHEN Dee enters, THEN Dee's name joins the starfield (in the looks where names take turns, by CAP-07-BR-07) and the reveal still lands on Ana |
| AC-05-22 | GIVEN a live session, WHEN a draw request comes from any browser other than the host browser, THEN no Win is recorded |
| AC-05-23 | GIVEN the host's connection is down, WHEN the host chooses Show Winner, THEN CAP-03-WARN-05 shows and no Win is recorded |
| AC-05-24 | GIVEN a draw, THEN exactly one CAP-05-AE-01 is recorded with sessionId, roundNumber, drawNumber, eligibleCount, entrantCount and startedNewRound, and no entrant name; a refused draw records none |
| AC-05-25 | GIVEN CAP-05-CFG-01 set to 6 seconds, WHEN the host draws, THEN the reveal lasts 6 seconds before landing |
| AC-05-26 | GIVEN the reveal of any draw, THEN no area of the screen flashes more than three times in any one second |
| AC-05-27 | GIVEN a session with a single entrant, WHEN the host draws twice, THEN that entrant wins both times, CAP-05-WARN-01 shows after each landing, and the second draw starts round 2 |
| AC-05-28 | GIVEN Ana won draw 1 and Ben's overlay is showing from draw 2, in a session that doesn't keep disconnected entrants, WHEN Ana is removed, THEN Ben's overlay and highlight stay and Ana has no Win |
| AC-05-29 | GIVEN a reveal has just landed, THEN **Show Winner** is disabled on every host tab and a draw request records no Win until 2 seconds after the landing, when it is enabled again; GIVEN CAP-05-CFG-02 set to 0, THEN it is enabled at the landing |

## Traceability

**Business Rule → Acceptance Criteria:**

| Rule ID | Acceptance Criteria |
|---------|---------------------|
| CAP-05-BR-01 | AC-05-22 |
| CAP-05-BR-02 | AC-05-02, AC-05-04, AC-05-07 |
| CAP-05-BR-03 | AC-05-02, AC-05-03 |
| CAP-05-BR-04 | AC-05-05, AC-05-27 |
| CAP-05-BR-05 | AC-05-05, AC-05-06, AC-05-20, AC-05-27 |
| CAP-05-BR-06 | AC-05-01, AC-05-09, AC-05-10, AC-05-29, AC-03-28 |
| CAP-05-BR-07 | AC-05-08, AC-05-11, AC-05-12, AC-05-13, AC-05-25, AC-05-26 |
| CAP-05-BR-08 | AC-05-21 |
| CAP-05-BR-09 | AC-05-07, AC-05-14, AC-05-15 |
| CAP-05-BR-10 | AC-05-16 |
| CAP-05-BR-11 | AC-05-17, AC-05-18, AC-05-19, AC-05-28 |
| CAP-05-BR-12 | AC-05-23 |
| CAP-05-BR-13 | AC-05-29 |

**Use Case Flow → Acceptance Criteria:**

| Use Case | Flow | Acceptance Criteria |
|----------|------|---------------------|
| CAP-05-UC-01 | Primary Flow | AC-05-02, AC-05-03, AC-05-08, AC-05-11, AC-05-13, AC-05-14, AC-05-24, AC-05-25, AC-05-29 |
| CAP-05-UC-01 | 2.alt.1 | AC-05-05, AC-05-27 |
| CAP-05-UC-01 | 4.alt.1 | AC-05-12 |
| CAP-05-UC-01 | 8.alt.1 | AC-05-07 |
| CAP-05-UC-01 | 1.exc.1 | AC-05-01 |
| CAP-05-UC-01 | 1.exc.2 | AC-05-09, AC-05-10 |
| CAP-05-UC-01 | 1.exc.3 | AC-05-23 |
| CAP-05-UC-01 | 2.exc.1 | AC-05-01 |
| CAP-05-UC-01 | 5.exc.1 | AC-05-16 |
| CAP-05-UC-01 | 5.exc.2 | AC-05-18 |
| CAP-05-UC-02 | Primary Flow | AC-05-14, AC-05-15 |
| CAP-05-UC-02 | 2.alt.1 | AC-05-19 |
| CAP-05-UC-02 | 2.exc.1 | AC-05-16 |
| CAP-05-UC-03 | Primary Flow | AC-05-17, AC-05-20 |
| CAP-05-UC-03 | 2.alt.1 | AC-05-28 |

## Current vs. New Behavior

| Aspect | Current Behavior | New Behavior | Migration Notes |
|--------|------------------|--------------|-----------------|
| Reveal | The winner appeared at once | Names cycle for 3 seconds, then the winner lands | None: nothing is carried over from the old site |
| Show Winner while revealing | n/a (instant) | Disabled until the reveal lands | None |
| Winner's phone | "You are the winner!" only while they were the latest winner | Kept for the rest of the session | None |
| Pool reset | Silent | CAP-05-WARN-01 before the draw that starts a new round | None |
| Winner leaves | Overlay cleared when the winner disconnected | Overlay clears only when the winner is removed (a session that doesn't keep disconnected entrants, after 2 minutes); a kept winner's overlay stays | None |
| Fairness | Random pick on the server; skip prior winners until everyone won | Unchanged, with an unpredictable source required | None |

## Amendments to Other Capabilities

| Capability | Change |
|------------|--------|
| CAP-03 Host a Raffle Session | Host screen row of UI Behavior & Display States now names CAP-05's **Show Winner**, reveal, winner overlay and pool-reset notice (CAP-05-WARN-01) as parts of the host screen; CAP-03-IF-03 lists the reveal and notice in Data Passed and cites CAP-05-BR-07 (2026-12-21). CAP-03-IF-03's trigger names a draw starting or landing, a shown winner removed and the pool-reset notice appearing or clearing; CAP-03-AE-02 and AE-03 winCount counts only wins whose reveal landed (plan review round 1, 2026-12-22) |

## Key Decisions

| Decision ID | Decision | Rationale | Alternatives Considered |
|-------------|----------|-----------|-------------------------|
| CAP-05-DEC-01 | One winner per draw, uniformly at random among eligible entrants; earlier winners are skipped until everyone has won once, then the pool resets (old behavior) (2026-12-21) | Fair, familiar to the stakeholder's hosts, and spreads prizes | Allow repeat winners; several winners per press; named prizes per draw (overview Scope Exclusions) |
| CAP-05-DEC-02 | Disconnected entrants who are kept are eligible (2026-12-21) | A sleeping phone doesn't mean the person left; the setting already handles people who left | Skip disconnected entrants at draw time |
| CAP-05-DEC-03 | The reveal adds suspense: names cycle in the starfield for a few seconds before the winner lands, then the trophy overlay shows until the next draw; Show Winner is disabled while it plays (2026-12-21) | The draw is the event's big moment | Instant reveal (old site) |
| CAP-05-DEC-04 | The reveal lasts 3 seconds by default, CAP-05-CFG-01 (1–10 s). Default chosen during spec writing | Long enough for suspense, short enough for many prizes | 5 seconds; host chooses per session |
| CAP-05-DEC-05 | Winners keep "You are the winner!" for the rest of the session, even after later draws and new rounds (2026-12-21) | A winner who looks away mustn't lose the proof they won | Latest winner only (old site) |
| CAP-05-DEC-06 | Before the draw that starts a new round, the host screen shows "Everyone has won once. The next draw includes everyone again." (2026-12-21) | The host can decide whether to keep drawing before winners repeat | A silent reset (old site) |
| CAP-05-DEC-07 | If the session ends mid-reveal, the end wins (2026-12-21) | Ending is deliberate or a restart; nothing about the session may outlive it | Let the reveal finish first |
| CAP-05-DEC-08 | A removed winner (a session that doesn't keep disconnected entrants) loses their wins; if they are on screen the overlay and highlight clear (as on the old site) or the reveal stops, and nothing is redrawn automatically. Default chosen during spec writing | The host chose to drop people who left; the host decides whether to draw again | Keep the overlay until the next draw; redraw automatically |
| CAP-05-DEC-09 | The winner's phone shows the win when the reveal lands, not at the press. Default chosen during spec writing | A phone buzzing early would spoil the suspense in the room | Show at the press |
| CAP-05-DEC-10 | The winner is fixed at the press; the reveal only presents it. Default chosen during spec writing | Makes the draw one atomic, testable choice; late entrants can't change a result already chosen | Pick at the end of the reveal |
| CAP-05-DEC-11 | The draw button keeps the old label **Show Winner** and has no confirmation. Default chosen during spec writing | Screens stay as they are (2026-12-21); a draw is cheap to repeat | "Draw a Winner" |
| CAP-05-DEC-12 | All host tabs show the same reveal; a tab opened mid-reveal shows its remainder; a later tab shows the overlay (2026-12-21 for sync, CAP-03-DEC-08; mid-reveal tab: default chosen during spec writing) | Projector and laptop tabs must agree | Newest tab only |
| CAP-05-DEC-13 | The reveal never flashes more than three times a second. Default chosen during spec writing | Accessibility (NF-ACC-02); avoids seizure risk on a big screen | None |
| CAP-05-DEC-14 | One activity event, CAP-05-AE-01 WinnerDrawn, on a successful draw only, with no names (follows CAP-03-DEC-14). Default chosen during spec writing | Counts draws and rounds without holding attendees' names | Events for refused draws |
| CAP-05-DEC-15 | The host is never eligible (2026-12-21; CAP-03-BR-12) | The host runs the drawing | None |
| CAP-05-DEC-16 | After each landing **Show Winner** stays disabled for 2 seconds (CAP-05-CFG-02, 0–10 s), so the winner is on screen at least that long before the next reveal can start. Raised 2026-12-22 in plan review as a default; confirmed by the stakeholder 2026-12-24 | A quick double press, or a host drawing again at once, would otherwise replace a winner the room hasn't read yet | The host dismisses the overlay before the next draw; no lockout |

## Warnings & Notifications

| Warning/Notification ID | Trigger Condition | Severity | Message | Target Persona | Action |
|-------------------------|-------------------|----------|---------|----------------|--------|
| CAP-05-WARN-01 | Everyone has won in the current round (CAP-05-CALC-02) and no reveal is playing (CAP-05-BR-05) | Info | "Everyone has won once. The next draw includes everyone again." | P-01 Host | Draw again (starts a new round) or end the session |

## Open Questions

None.
