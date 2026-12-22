# CAP-04: Enter a Raffle

| Field | Value |
|-------|-------|
| Status | ✓ Implemented — 2026-12-22 |
| Last Updated | 2026-12-22 |
| Implementation Plan | [enter-and-draw-implementation.md](../plans/enter-and-draw-implementation.md) |

[← Back to Overview](00-specification-overview.md)

## Description

Lets an event attendee get into a live drawing in a few seconds from their own phone, with no
account: they scan the host's QR code (or open the join link), type their name, and see that they
are in. The name must be one nobody else in the session is using, so the host can read out a winner
without confusion. The phone remembers its entry, so a screen lock, a refresh or reopening the link
brings the attendee back to the same entry instead of asking again, and each phone holds at most one
entry per session. Whether an entrant whose phone goes offline stays in the drawing is the session's
setting, chosen by the host at creation (CAP-03-BR-02): by default they stay; otherwise they are
dropped after 2 minutes offline. The entrants are who CAP-05 draws winners from, and the phone is
where a winner learns they won.

## Personas Involved

- **P-02 Entrant:** Initiator — opens the join link, enters a name, and watches their phone for a win.
- **P-01 Host:** Viewer — sees the entrant count and the names in the starfield change as people
  enter and drop (on the CAP-03 host screen).

## Dependencies

- **Depends on:** CAP-03 (Host a Raffle Session) — entrants join a live session through its join
  link, under its entrant limit (CAP-03-CFG-02) and its disconnected-entrant setting, and the session's
  end ends every entry.
- **Required by:** CAP-05 (Draw Winners) — draws pick from this capability's entrants, and the
  entrant's phone shows the win. CAP-06 (Manage Entrants) — would act on these entrants (not in the
  first release).

## Information Flows

**CAP-03-IF-01: Session opened for entry** (defined in CAP-03)
- **Direction:** Inbound from CAP-03
- **Trigger:** A session is created (CAP-03-UC-01).
- **Data Passed:** RaffleSession (sessionId, name, keepDisconnectedEntrants, joinLink)
- **Expected Behavior:** This capability accepts entries through the join link, shows the session
  name on the entrant's phone, applies keepDisconnectedEntrants (CAP-04-BR-05, CAP-04-BR-06) and refuses
  entries beyond CAP-03-CFG-02 (CAP-04-BR-04).

**CAP-03-IF-02: Session ended** (defined in CAP-03)
- **Direction:** Inbound from CAP-03
- **Trigger:** The session ends for any reason.
- **Data Passed:** RaffleSession (sessionId, endReason)
- **Expected Behavior:** Every entrant's phone shows CAP-03-WARN-04; open entry forms stop accepting
  entries; every Entrant of the session ceases to exist.

**CAP-03-IF-03: Host screen state** (defined in CAP-03; this capability is a sender)
- **Direction:** Outbound to CAP-03
- **Trigger:** An entrant enters, disconnects, reconnects or is removed (CAP-04-UC-01, UC-02, UC-03).
- **Data Passed:** Entrant (name, state)
- **Expected Behavior:** Every open host tab updates the entrant count and the name starfield within
  2 seconds (CAP-03-BR-09).

**CAP-04-IF-01: Entrants for the draw**
- **Direction:** Outbound to CAP-05
- **Trigger:** An entrant enters (CAP-04-UC-01) or is removed (CAP-04-UC-03).
- **Data Passed:** Entrant (entrantId, name, state)
- **Expected Behavior:** CAP-05 treats every current entrant, connected or disconnected, as a member
  of the session for drawing (CAP-05-BR-02). A removed entrant leaves the drawing, and CAP-05
  discards their wins (CAP-05-BR-11).

**CAP-05-IF-01: Win shown on the winner's phone** (defined in CAP-05)
- **Direction:** Inbound from CAP-05
- **Trigger:** A draw's reveal lands on an entrant.
- **Data Passed:** Win (entrantId)
- **Expected Behavior:** The entered view on that entrant's device shows "You are the winner!" and
  keeps showing it for the rest of the session (CAP-05-BR-09).

## Use Cases

### CAP-04-UC-01: Enter a Session

**Triggering Persona:** P-02 Entrant

**Preconditions:**
- The entrant has the session's join link (usually by scanning the QR code on the host screen).
- The device is not the session's host browser (that browser sees the host screen; CAP-03-BR-12).
- The device holds no current entry in this session (otherwise CAP-04-UC-02 applies).

**Primary Flow:**
1. Entrant opens the join link on their phone.
2. System shows the entry form: the session name as "Session: <name>" when the session has one,
   the line "Join a session by entering your name:", a **Your name** field and a **Join Session**
   button.
3. Entrant types their name and chooses **Join Session**.
4. System prepares the name (CAP-04-CALC-01) and checks that it is not empty, is at most
   CAP-04-CFG-02 (default 30) user-perceived characters (CAP-04-BR-01), is not already used in this
   session (CAP-04-BR-02), and that the session has room (CAP-04-BR-04).
5. System adds the entrant to the session in state Connected, and the device remembers the entry
   (CAP-04-BR-03).
6. System shows the entered view: "Session: <name>" (when the session has a name), "You've been
   entered with the name:" and the entrant's name.
7. System adds the name to the starfield and raises the entrant count on every host tab within 2
   seconds (CAP-03-BR-09).

**Alternative Flows:**
- **1.alt.1 The device is the session's host browser:**
  - 1.alt.1.1 System shows the host screen, never the entry form (CAP-03-UC-02 1.alt.1,
    CAP-04-BR-09). This use case ends.
- **1.alt.2 The device's entry in this session was removed while it was away (keep-disconnected
  off; CAP-04-UC-03):**
  - 1.alt.2.1 System shows CAP-04-WARN-05 above the entry form, with the name field filled in with
    the device's previous name.
  - 1.alt.2.2 Continue at step 3. The new entry is a new entrant with no wins (CAP-04-BR-07).
- **1.alt.3 The device already holds a current entry in this session:**
  - 1.alt.3.1 Continue at CAP-04-UC-02 step 2.
- **5.alt.1 The same device submits twice (double tap, or the form open in two tabs):**
  - 5.alt.1.1 System makes one entry; the second submission shows the entered view for the entry
    already made (CAP-04-BR-03).

**Exception Flows:**
- **1.exc.1 The link is for an ended or unknown session:**
  - 1.exc.1.1 System shows CAP-03-WARN-04 and no entry form (CAP-03-BR-07).
- **4.exc.1 The name is empty after preparing it:**
  - 4.exc.1.1 System makes no entry and shows CAP-04-WARN-01 under the name field.
  - 4.exc.1.2 Entrant types a name and continues at step 3.
- **4.exc.2 The name is longer than CAP-04-CFG-02 user-perceived characters:**
  - 4.exc.2.1 System makes no entry and shows CAP-04-WARN-02 under the name field, keeping what was
    typed.
  - 4.exc.2.2 Entrant shortens it and continues at step 3.
- **4.exc.3 The name matches a current entrant's name (CAP-04-BR-02):**
  - 4.exc.3.1 System makes no entry and shows CAP-04-WARN-03 under the name field, keeping what was
    typed.
  - 4.exc.3.2 Entrant changes the name and continues at step 3.
- **4.exc.4 The session already holds CAP-03-CFG-02 (default 500) entrants:**
  - 4.exc.4.1 System makes no entry and shows CAP-04-WARN-04 beside the **Join Session** button,
    keeping what was typed. The entrant may try again later; a place frees up only if an entrant is
    removed (CAP-04-UC-03).
- **4.exc.5 The session ended while the form was open:**
  - 4.exc.5.1 System makes no entry and shows CAP-03-WARN-04 in place of the form.
- **4.exc.6 The service can't be reached when Join Session is chosen:**
  - 4.exc.6.1 System makes no entry and shows CAP-04-WARN-06, keeping what was typed; the entrant
    retries from step 3.

**Emits:** `CAP-04-AE-01 EntrantJoined` (Create) — sessionId, entrantCount, reentry

**Postconditions:**
- The session holds one more entrant, in state Connected, under a name no other current entrant uses.
- The device remembers the entry and gets the entered view whenever it opens the join link while the
  entry exists.
- The entrant can be drawn (CAP-05).

### CAP-04-UC-02: Return to My Entry

**Triggering Persona:** P-02 Entrant

**Preconditions:**
- The device made an entry in this session (CAP-04-UC-01).

**Primary Flow:**
1. The entrant's phone reconnects after a screen lock or a dropped connection, the entrant refreshes
   the page, or opens the join link again (in the same or another tab of the same browser).
2. System recognizes the device's entry and marks the entrant Connected (stopping any removal timer
   of CAP-04-BR-06).
3. System shows the entered view with the entrant's name, and "You are the winner!" if the entrant
   has won in this session (CAP-05-BR-09). No entry form is shown and no second name can be entered
   from this device (CAP-04-BR-03).

**Alternative Flows:**
- **2.alt.1 The entry was removed while the device was away (keep-disconnected off):**
  - 2.alt.1.1 Continue at CAP-04-UC-01 1.alt.2.
- **2.alt.2 The session has ended:**
  - 2.alt.2.1 System shows CAP-03-WARN-04 (CAP-03-IF-02).

**Exception Flows:**
- **1.exc.1 The phone can't reach the service:**
  - 1.exc.1.1 System shows CAP-04-WARN-06 over the entered view and keeps trying to reconnect;
    once reconnecting gives up, the message offers **Reload**, which reloads the page and continues
    at step 2.

**Postconditions:**
- The entrant's existing entry is shown again; the session holds the same entrants as before.

### CAP-04-UC-03: Remove a Disconnected Entrant

**Triggering Persona:** System

**Preconditions:**
- The session was created with keepDisconnectedEntrants off (CAP-03-BR-02).
- An entrant's device has been disconnected for CAP-04-CFG-01 (default 2 minutes) without a break.

**Primary Flow:**
1. System removes the entrant from the session: the name is free for anyone to use, the place
   counts toward CAP-03-CFG-02 no longer, and CAP-05 discards the entrant's wins (CAP-04-IF-01,
   CAP-05-BR-11).
2. System removes the name from the starfield and lowers the entrant count on every host tab within
   2 seconds (CAP-03-BR-09).
3. If the device comes back while the session is live, it sees CAP-04-UC-01 1.alt.2.

**Alternative Flows:**
- **1.alt.1 The session keeps disconnected entrants (the default):**
  - 1.alt.1.1 Nothing is removed, however long the device is away. The entrant stays in the count,
    in the starfield and in the drawing until the session ends (CAP-04-BR-05).
- **1.alt.2 The device reconnects before CAP-04-CFG-01 has passed:**
  - 1.alt.2.1 The timer stops and the entrant stays (CAP-04-UC-02 step 2). A later disconnect
    starts a fresh timer.

**Postconditions:**
- The entrant no longer exists in the session; their name and place are free.

## UI Behavior & Display States

| View | Empty State | Loading State | Default Sort | Pagination | Key Interactions |
|------|-------------|---------------|--------------|------------|------------------|
| Entry form (phone) | "Session: <name>" when the session has a name; "Join a session by entering your name:"; **Your name** field (empty, or the previous name after a removal); **Join Session** | "Connecting…" until the session is found; **Join Session** shows it is working and can't be pressed twice | n/a | None | Inline refusals under the field (CAP-04-WARN-01 to 03) or beside the button (WARN-04, WARN-06); CAP-04-WARN-05 above the form after a removal; CAP-03-WARN-04 instead of the form for an ended or unknown session |
| Entered view (phone) | "Session: <name>" when the session has a name; "You've been entered with the name:"; the entrant's name | "Connecting…" until the entry is confirmed | n/a | None | No controls: no withdraw, no rename (CAP-04-BR-08). "You are the winner!" appears once the entrant has won (CAP-05). Connection lost: CAP-04-WARN-06 over the page, with **Reload** once reconnecting gives up. Session ended: CAP-03-WARN-04 |
| Host screen (CAP-03) | Count 0 and CAP-03's "No one has joined yet." line | As CAP-03 | Starfield: no order; enlarged QR view's list: newest first (CAP-03-BR-14) | None | Entrant count and starfield names (or the enlarged QR view's name list) change within 2 s as entrants enter or are removed. Disconnected entrants who are kept look the same as connected ones |

## Calculation Logic

**CAP-04-CALC-01: Preparing and comparing a name.**
1. Treat line breaks and tabs as spaces; drop other control characters.
2. Trim spaces from both ends; replace each run of spaces inside the name with one space.
3. If no visible character remains (only spaces or invisible characters), the name is empty.
4. Length is counted in user-perceived characters (an emoji, including one built from several
   parts, or an accented letter counts as one), as CAP-03-BR-01 counts session names.
5. The prepared name is what is kept and shown, with its letter case as typed.
6. Two names are the same when their prepared forms are equal after putting them in one standard
   character form (so an accented letter typed either way matches), ignoring invisible formatting
   characters (such as a zero-width space) and ignoring letter case in every alphabet, with full case
   folding (so "ß" matches "ss" and "ẞ"). Accents themselves still count: "Jose" and "José" differ.
- Worked example: "  Sam   Lee " is kept as "Sam Lee" (7 characters) and matches a current
  entrant "sam lee", so it is refused with CAP-04-WARN-03. "José" typed with a combined accent and
  "JOSÉ" typed with a separate accent mark match. "👩‍👩‍👧 Mia" is 5 characters. A name of 30 "é"
  is accepted; 31 is refused with CAP-04-WARN-02. "STRASSE" matches a current entrant "Straße".

## Data Entities

### Entrant

| Attribute | Type | Required | Constraints | Description |
|-----------|------|----------|-------------|-------------|
| entrantId | identifier | Yes | Unique within the session, system-generated; never shown | Identifies the entrant to CAP-05 |
| sessionId | identifier | Yes | A live RaffleSession (CAP-03) | The session entered |
| name | text | Yes | Prepared per CAP-04-CALC-01; 1 to CAP-04-CFG-02 (default 30) user-perceived characters; unique among the session's current entrants per CAP-04-CALC-01 step 6 | Shown on the entrant's phone, in the host's starfield and in the winner overlay |
| deviceEntryKey | identifier | Yes | Held only by the entering device and the system; not guessable; never shown and never put in a web address (NF-SEC-06) | Lets that device, and only it, return to this entry (CAP-04-BR-03) |
| state | enum | Yes | Connected, Disconnected, Removed | Whether the device is currently connected |
| disconnectedSince | date-time | No | Set when the state becomes Disconnected; cleared on reconnect; measured as elapsed time | Drives removal in a session that doesn't keep disconnected entrants (CAP-04-BR-06) |
| joinedAt | date-time | Yes | System-set at entry | When the entrant entered |

**Concrete Example:**
> entrantId = "e-0042", sessionId = "k7Qm2xVt9LpR", name = "Sam Lee", state = Disconnected,
> disconnectedSince = 2026-12-21T19:04:10Z, joinedAt = 2026-12-21T18:52:33Z

**Relationships:**
- Entrant belongs-to RaffleSession (owned by CAP-03)
- Entrant has-many Win (owned by CAP-05)
- Created by the entrant's own device through the join link. Like everything in a session, it is
  discarded when the session ends (CAP-03-BR-06).

**State Transitions:**

| From State | To State | Trigger | Conditions |
|------------|----------|---------|------------|
| (none) | Connected | Entrant chooses Join Session (CAP-04-UC-01) | Name valid and free; session live and not full |
| Connected | Disconnected | The device's connection drops (screen lock, network loss, page closed): every tab of the device showing the entered view has disconnected or left it; while any one of them is connected, the entrant is Connected | None |
| Disconnected | Connected | The device reconnects or reopens the join link (CAP-04-UC-02) | The entry still exists |
| Disconnected | Removed | CAP-04-CFG-01 passes with no reconnect (CAP-04-UC-03) | Session's keepDisconnectedEntrants is off |

Removed is terminal: the entrant is discarded at once, its name and place are freed, and its wins
are discarded. A returning device makes a new entrant (CAP-04-BR-07). When the session ends, every
entrant in any state is discarded (CAP-03-BR-06).

### RaffleSession (owned by CAP-03)

Relied on, not changed: sessionId, name, keepDisconnectedEntrants, joinLink, hostBrowser, state.

## Business Rules

| Rule ID | Rule Statement | Type | Enforcement Point |
|---------|----------------|------|-------------------|
| CAP-04-BR-01 | The entrant name is required. The system MUST prepare it per CAP-04-CALC-01; IF the result is empty THEN it MUST refuse the entry with CAP-04-WARN-01; IF it is longer than CAP-04-CFG-02 (default 30) user-perceived characters THEN it MUST refuse the entry with CAP-04-WARN-02. Names are not checked against any word list (CAP-04-DEC-03) | Validation | Before the Entrant is created — CAP-04-UC-01 step 4 |
| CAP-04-BR-02 | IF the prepared name is the same (CAP-04-CALC-01 step 6) as the name of a current entrant of the session, connected or disconnected, THEN the system MUST refuse the entry with CAP-04-WARN-03. A removed entrant's name is free. Of two simultaneous entries with the same name, exactly one MUST succeed | Validation | Before the Entrant is created — CAP-04-UC-01 step 4 |
| CAP-04-BR-03 | A device MUST hold at most one current entry per session. WHILE its entry exists, opening the join link, refreshing or reconnecting on that device MUST show that entry (the entered view) and MUST NOT offer the entry form; a second submission from that device MUST NOT create a second entrant. Only the device that made an entry MAY return to it | Constraint | CAP-04-UC-01 step 5 and 5.alt.1; CAP-04-UC-02 step 2 |
| CAP-04-BR-04 | IF the session already holds CAP-03-CFG-02 (default 500) current entrants, connected or disconnected, THEN the system MUST refuse a new entry with CAP-04-WARN-04. Returning to an existing entry is not a new entry and MUST be allowed. Simultaneous entries MUST NOT take the session past the limit (CAP-03-BR-11) | Constraint | Before the Entrant is created — CAP-04-UC-01 step 4 |
| CAP-04-BR-05 | IF the session's keepDisconnectedEntrants is on THEN a disconnected entrant MUST stay in the session, in the entrant count, in the starfield and in the drawing (CAP-05-BR-02) until the session ends, however long the device is away | Constraint | Whenever an entrant's device disconnects — CAP-04-UC-03 1.alt.1 |
| CAP-04-BR-06 | IF the session's keepDisconnectedEntrants is off AND an entrant's device has been disconnected for CAP-04-CFG-01 (default 2 minutes) without a break THEN the system MUST remove the entrant: free the name and the place, discard their wins (CAP-05-BR-11), and update every host tab within 2 seconds. A reconnect before then MUST stop the timer, and the next disconnect starts it from zero. The timer measures elapsed time, so clock changes do not affect it | Sequencing | CAP-04-UC-03 step 1; CAP-04-UC-02 step 2 |
| CAP-04-BR-07 | IF a device whose entry was removed opens the session while it is live THEN the system MUST show CAP-04-WARN-05 with the entry form, the name field filled in with the previous name, and MAY accept a new entry under the usual rules (CAP-04-BR-01, 02, 04). The new entrant MUST start with no wins | Constraint | CAP-04-UC-01 1.alt.2 |
| CAP-04-BR-08 | An entrant MUST NOT be able to withdraw their entry or change their name; the entered view MUST offer no control for either | Constraint | CAP-04-UC-02 step 3 |
| CAP-04-BR-09 | The session's host browser MUST NOT be shown the entry form for its own session, and an entry submitted from it MUST be refused (CAP-03-BR-12). Any other browser, including one hosting a different session, MAY enter | Authorization | CAP-04-UC-01 1.alt.1; before the Entrant is created |
| CAP-04-BR-10 | IF the join link is for an ended or unknown session, or the session ends before an entry is made, THEN the system MUST show CAP-03-WARN-04 and MUST NOT create an entrant | Constraint | CAP-04-UC-01 1.exc.1 and 4.exc.5 |
| CAP-04-BR-11 | An entry and a removal MUST appear on every open host tab (entrant count and starfield, or the name list in CAP-03's enlarged QR view) within 2 seconds (CAP-03-BR-09) | Constraint | CAP-04-UC-01 step 7; CAP-04-UC-03 step 2 |
| CAP-04-BR-12 | An entrant's name MUST be displayed as text everywhere it appears (phone, starfield, the enlarged QR view's name list, winner overlay), never interpreted as markup (NF-SEC-10) | Constraint | CAP-04-UC-01 step 6 and 7 |
| CAP-04-BR-13 | IF the service can't be reached when the entrant chooses Join Session THEN the system MUST make no entry, show CAP-04-WARN-06 and keep what was typed | Validation | CAP-04-UC-01 4.exc.6 |

## Configuration Points

| Config ID | Name | Default Value | Valid Range | Configured By | Description |
|-----------|------|---------------|-------------|---------------|-------------|
| CAP-04-CFG-01 | Disconnected entrant removal delay | 2 minutes | 30 seconds – 30 minutes | Deployment | How long an entrant's device may be disconnected without a break, in a session that doesn't keep disconnected entrants, before the entrant is removed; the number shown in CAP-04-WARN-05 follows it |
| CAP-04-CFG-02 | Entrant name length | 30 characters | 10–60 | Deployment | Longest entrant name accepted, in user-perceived characters after preparing (CAP-04-CALC-01); the number shown in CAP-04-WARN-02 follows it |

## Acceptance Criteria

| ID | Criterion |
|----|-----------|
| AC-04-01 | GIVEN a live session named "Holiday Party 2026", WHEN a phone opens its join link, THEN it shows "Session: Holiday Party 2026", "Join a session by entering your name:", a Your name field and Join Session |
| AC-04-02 | GIVEN a live session with no name, WHEN a phone opens its join link, THEN the entry form shows no session line |
| AC-04-03 | GIVEN the entry form, WHEN the entrant enters "Sam Lee" and chooses Join Session, THEN the phone shows "You've been entered with the name:" and "Sam Lee", and within 2 seconds every host tab shows the count raised by one and "Sam Lee" in the starfield |
| AC-04-04 | GIVEN the entry form, WHEN the entrant enters "  Sam   Lee " , THEN the entry is made as "Sam Lee" |
| AC-04-05 | GIVEN the entry form, WHEN the entrant submits an empty name, only spaces, or only invisible characters, THEN no entry is made and CAP-04-WARN-01 shows under the field |
| AC-04-06 | GIVEN the entry form, WHEN the entrant submits a 30-character name (including emoji and accented letters, counted as one each), THEN the entry is made; with 31 such characters, no entry is made, CAP-04-WARN-02 shows and the typed name is kept |
| AC-04-07 | GIVEN a current entrant "Sam", WHEN another phone submits "sam" or "SAM", THEN no entry is made, CAP-04-WARN-03 shows and the typed name is kept |
| AC-04-08 | GIVEN a current entrant "José" (one accent form), WHEN another phone submits "JOSÉ" typed with the other accent form, THEN CAP-04-WARN-03 shows |
| AC-04-09 | GIVEN a session that keeps disconnected entrants with a disconnected entrant "Sam", WHEN another phone submits "Sam", THEN CAP-04-WARN-03 shows |
| AC-04-10 | GIVEN two phones that submit the same new name at the same moment, THEN exactly one entry is made and the other phone shows CAP-04-WARN-03 |
| AC-04-11 | GIVEN a name containing an offensive word, WHEN it is submitted and otherwise valid, THEN the entry is made |
| AC-04-12 | GIVEN a phone with an entry in a live session, WHEN it refreshes, reopens the join link, or reconnects after a screen lock, THEN it shows the entered view with the same name and no entry form, and the session's entrant count is unchanged |
| AC-04-13 | GIVEN a phone with an entry, WHEN the entry form is submitted again from that phone (double tap, or a second tab opened before the first entry was made), THEN the session holds one entrant for that phone |
| AC-04-14 | GIVEN a different phone that knows an entrant's name, WHEN it opens the join link, THEN it gets the entry form and cannot reach that entrant's entry |
| AC-04-15 | GIVEN a session holding 500 entrants (CAP-03-CFG-02), WHEN a new phone submits a valid free name, THEN no entry is made and CAP-04-WARN-04 shows beside Join Session; GIVEN 499, THEN the entry is made |
| AC-04-16 | GIVEN a session holding 499 entrants, WHEN two new phones submit at the same moment, THEN exactly one entry is made and the other phone shows CAP-04-WARN-04 |
| AC-04-17 | GIVEN a full session, WHEN an existing entrant's phone refreshes, THEN it shows its entered view |
| AC-04-18 | GIVEN a session that keeps disconnected entrants, WHEN an entrant's phone is disconnected for 1 hour and then reconnects, THEN the entrant was in the count and the starfield throughout and the phone shows the entered view |
| AC-04-19 | GIVEN a session that doesn't keep disconnected entrants, WHEN an entrant's phone is disconnected for 1 minute 59 seconds and reconnects, THEN the entrant is still entered and the removal timer starts from zero on the next disconnect |
| AC-04-20 | GIVEN a session that doesn't keep disconnected entrants, WHEN an entrant's phone has been disconnected for 2 minutes without a break, THEN within 2 seconds every host tab shows the count lowered by one and the name gone from the starfield, and another phone can now enter that name |
| AC-04-21 | GIVEN an entrant removed after a disconnect, WHEN their phone opens the session while it is live, THEN it shows CAP-04-WARN-05 and the entry form with the previous name filled in; WHEN they choose Join Session and the name is still free, THEN a new entry is made and it has no wins |
| AC-04-22 | GIVEN an entrant's entered view, THEN it offers no control to withdraw or rename the entry |
| AC-04-23 | GIVEN a live session, WHEN its host browser opens the join link, THEN it sees the host screen and no entry form; WHEN an entry for the session is submitted from the host browser by other means, THEN it is refused and no entrant is created |
| AC-04-24 | GIVEN a browser hosting session A, WHEN it opens session B's join link, THEN it gets B's entry form and can enter B |
| AC-04-25 | GIVEN a link to an ended or unknown session, WHEN a phone opens it, THEN it shows CAP-03-WARN-04 and no entry form |
| AC-04-26 | GIVEN an open entry form, WHEN the session ends and the entrant then chooses Join Session, THEN no entrant is created and CAP-03-WARN-04 shows |
| AC-04-27 | GIVEN the entry form, WHEN the service can't be reached as the entrant chooses Join Session, THEN CAP-04-WARN-06 shows beside the button, no entry is made and the typed name is kept |
| AC-04-28 | GIVEN an entered view whose connection drops, THEN CAP-04-WARN-06 shows over the page; WHEN reconnecting gives up, THEN it offers Reload, and Reload shows the entered view again (or CAP-03-WARN-04 if the session ended) |
| AC-04-29 | GIVEN an entrant named `<b>Sam</b>`, THEN the phone, the starfield, the enlarged QR view's name list (CAP-03-BR-14) and the winner overlay show those characters literally |
| AC-04-30 | GIVEN an entry is made, THEN exactly one CAP-04-AE-01 is recorded with sessionId, entrantCount and reentry (true only for a re-entry after removal) and no entrant name; a refused entry, a return to an entry and a removal record none |
| AC-04-31 | GIVEN CAP-04-CFG-01 set to 5 minutes, WHEN an entrant in a session that doesn't keep disconnected entrants is disconnected for 4 minutes and reconnects, THEN they are still entered, and CAP-04-WARN-05 names 5 minutes |

## Traceability

**Business Rule → Acceptance Criteria:**

| Rule ID | Acceptance Criteria |
|---------|---------------------|
| CAP-04-BR-01 | AC-04-04, AC-04-05, AC-04-06, AC-04-11 |
| CAP-04-BR-02 | AC-04-07, AC-04-08, AC-04-09, AC-04-10, AC-04-20 |
| CAP-04-BR-03 | AC-04-12, AC-04-13, AC-04-14 |
| CAP-04-BR-04 | AC-04-15, AC-04-16, AC-04-17 |
| CAP-04-BR-05 | AC-04-18 |
| CAP-04-BR-06 | AC-04-19, AC-04-20, AC-04-31 |
| CAP-04-BR-07 | AC-04-21 |
| CAP-04-BR-08 | AC-04-22 |
| CAP-04-BR-09 | AC-04-23, AC-04-24 |
| CAP-04-BR-10 | AC-04-25, AC-04-26 |
| CAP-04-BR-11 | AC-04-03, AC-04-20 |
| CAP-04-BR-12 | AC-04-29 |
| CAP-04-BR-13 | AC-04-27 |

**Use Case Flow → Acceptance Criteria:**

| Use Case | Flow | Acceptance Criteria |
|----------|------|---------------------|
| CAP-04-UC-01 | Primary Flow | AC-04-01, AC-04-02, AC-04-03, AC-04-04, AC-04-30 |
| CAP-04-UC-01 | 1.alt.1 | AC-04-23 |
| CAP-04-UC-01 | 1.alt.2 | AC-04-21, AC-04-30 |
| CAP-04-UC-01 | 1.alt.3 | AC-04-12 |
| CAP-04-UC-01 | 5.alt.1 | AC-04-13 |
| CAP-04-UC-01 | 1.exc.1 | AC-04-25 |
| CAP-04-UC-01 | 4.exc.1 | AC-04-05 |
| CAP-04-UC-01 | 4.exc.2 | AC-04-06 |
| CAP-04-UC-01 | 4.exc.3 | AC-04-07, AC-04-08, AC-04-09, AC-04-10 |
| CAP-04-UC-01 | 4.exc.4 | AC-04-15, AC-04-16 |
| CAP-04-UC-01 | 4.exc.5 | AC-04-26 |
| CAP-04-UC-01 | 4.exc.6 | AC-04-27 |
| CAP-04-UC-02 | Primary Flow | AC-04-12, AC-04-17, AC-04-18 |
| CAP-04-UC-02 | 2.alt.1 | AC-04-21 |
| CAP-04-UC-02 | 2.alt.2 | AC-04-25, AC-04-28 |
| CAP-04-UC-02 | 1.exc.1 | AC-04-28 |
| CAP-04-UC-03 | Primary Flow | AC-04-20, AC-04-31 |
| CAP-04-UC-03 | 1.alt.1 | AC-04-18 |
| CAP-04-UC-03 | 1.alt.2 | AC-04-19, AC-04-31 |

## Current vs. New Behavior

| Aspect | Current Behavior | New Behavior | Migration Notes |
|--------|------------------|--------------|-----------------|
| Name rules | Any text, blank allowed, no length limit, duplicates allowed | Required, trimmed, 1–30 characters, unique in the session ignoring case | None: nothing is carried over from the old site |
| Reconnect or refresh | The phone lost its entry and showed a new entry form; it could enter again under another name | The phone returns to its entry; one entry per device per session | None |
| Disconnect | The entrant was removed at once | Kept by default; in a session that doesn't keep them, removed after 2 minutes offline | None |
| Session full | No limit | 500 entrants; later entries refused with a message | None |
| Ended or unknown link | The join call failed with no message | CAP-03-WARN-04 | None |
| Winner message | "You are the winner!" only while the entrant was the latest winner | Stays for the rest of the session (CAP-05) | None |

## Amendments to Other Capabilities

| Capability | Change |
|------------|--------|
| CAP-03 Host a Raffle Session | CAP-03-IF-03's trigger names an entrant entering, disconnecting, reconnecting or being removed, as this capability sends them (plan review round 1, 2026-12-22). CAP-03-BR-11's traceability row points at AC-04-15 and AC-04-16, which test the entrant limit here (2026-12-21) |

## Key Decisions

| Decision ID | Decision | Rationale | Alternatives Considered |
|-------------|----------|-----------|-------------------------|
| CAP-04-DEC-01 | The name is required, trimmed, 1–30 user-perceived characters (counted as CAP-03 counts session names); the 30 is CAP-04-CFG-02 (2026-12-21) | Short enough to read on the big screen and the overlay; one counting rule across the product | No limit (the old site) |
| CAP-04-DEC-02 | Names are unique within a session ignoring letter case (Sam = sam) (2026-12-21) | The host reads a winner's name aloud; two people answering to "Sam" is the confusion this prevents | Exact-match uniqueness (Sam and sam both allowed); duplicates allowed (old site) |
| CAP-04-DEC-03 | No offensive-word filter on names (2026-12-21) | Small in-person events; a filter blocks real names and is easy to dodge | An offensive-word filter |
| CAP-04-DEC-04 | One entry per device per session; the phone remembers its entry and returns to it on reconnect, refresh or reopening the link, and can't enter a second name (2026-12-21) | Screen locks are routine at events; an entrant must not lose or duplicate their entry | A fresh entry after every reconnect (old site); one entry per name with no device memory |
| CAP-04-DEC-05 | In a session that doesn't keep disconnected entrants, an entrant is removed after 2 minutes disconnected without a break; brief locks and blips don't remove anyone; the 2 minutes is CAP-04-CFG-01 (2026-12-21) | The host who chose to drop absent people means people who left, not phones that dimmed | Remove at once (old site); keep everyone and only skip disconnected entrants at draw time |
| CAP-04-DEC-06 | In a session that keeps disconnected entrants (the default), a disconnected entrant stays in the count, the starfield and the drawing until the session ends (2026-12-21) | The stakeholder's default: people in the room whose phones sleep are still entered | Skip disconnected entrants at draw time (CAP-05-DEC-02) |
| CAP-04-DEC-07 | Entrants can neither withdraw nor rename (2026-12-21) | Keeps the phone screen as simple as today; rename would let a winner's name change mid-draw | A withdraw button; withdraw and rename |
| CAP-04-DEC-08 | A removed entrant who returns on the same phone sees why (CAP-04-WARN-05) and may enter again as a new entrant, with the old name filled in; the new entrant has no wins and is drawable like anyone who just joined. Default chosen during spec writing | The setting exists to drop people who left; someone who comes back is entering again, as on the old site | Refuse re-entry for the rest of the session; restore the old entry and its wins |
| CAP-04-DEC-09 | Names are prepared and compared per CAP-04-CALC-01: runs of inner spaces become one, a name of only spaces or invisible characters is empty, and accents typed either way, invisible formatting characters and letter case in any alphabet (fully folded, so ß = ss) compare equal. Default chosen during spec writing; formatting characters and full folding added in plan review round 1 (2026-12-22) | Stops "Sam  Lee" and "Sam Lee" from both entering, and blank-looking names | Compare the exact typed text after trimming |
| CAP-04-DEC-10 | When the session is full, the entry form still shows and the refusal appears beside Join Session; an existing entrant returning to their entry is never refused. Default chosen during spec writing | A place can free up in a session that drops disconnected entrants; the room is never stuck | Hide the form while full |
| CAP-04-DEC-11 | A device is known only by what its browser remembers. A different browser, a private window or cleared site data is a new device and can enter again under a different name, while its old entry stays (in a session that keeps disconnected entrants). Accepted as a known limit. Default chosen during spec writing | No accounts (CAP-03-DEC-01); the room can see who is entered and the host draws in person | Returning to an entry by typing the same name (lets anyone take someone else's entry) |
| CAP-04-DEC-12 | A browser that hosts a different session may enter this one; only the session's own host browser is kept out (CAP-03-BR-03, BR-12). Default chosen during spec writing | Follows CAP-03's rule; a host attending someone else's event is an ordinary attendee | Keep every hosting browser out of every session |
| CAP-04-DEC-13 | One activity event, CAP-04-AE-01 EntrantJoined, on a successful entry only, with no entrant name; refusals, returns and removals emit none (follows CAP-03-DEC-14). Default chosen during spec writing | Counts entries without holding attendees' names | Events for refusals and removals |
| CAP-04-DEC-14 | Message wording of CAP-04-WARN-01 to WARN-06. Default chosen during spec writing | Each says what to do next (NF-ERR-05) | None |
| CAP-04-DEC-15 | The host can't remove or manage individual entrants in the first release; CAP-06 Manage Entrants stays Could Have (2026-12-21) | First release keeps the old site's controls plus the disconnect setting | Any CAP-06 control now |
| CAP-04-DEC-16 | **Join Session** has no human check and no rate limit for now, a deliberate exception to NF-SEC-11 like CAP-03-DEC-10 (2026-12-22) | Each session is already bounded: at most 500 entrants, one entry per browser, unique names, and it ends; a per-address limit would block attendees sharing a venue's Wi-Fi, and a human check slows entry from a phone. Revisit if abused | A per-session entry rate limit; a human check (Cloudflare Turnstile); a per-address rate limit |

## Warnings & Notifications

| Warning/Notification ID | Trigger Condition | Severity | Message | Target Persona | Action |
|-------------------------|-------------------|----------|---------|----------------|--------|
| CAP-04-WARN-01 | Name empty after preparing (CAP-04-BR-01) | Error | "Enter your name to join." | P-02 Entrant | Type a name |
| CAP-04-WARN-02 | Name over CAP-04-CFG-02 characters (CAP-04-BR-01) | Error | "Names can be up to 30 characters." (the number is the configured CAP-04-CFG-02 value) | P-02 Entrant | Shorten the name |
| CAP-04-WARN-03 | Name already used in the session (CAP-04-BR-02) | Error | "Someone here is already using that name. Try adding an initial or a nickname." | P-02 Entrant | Change the name |
| CAP-04-WARN-04 | Session full (CAP-04-BR-04) | Error | "This session is full, so no more entries can be accepted. You can try again later in case a place opens up." | P-02 Entrant | Try again later |
| CAP-04-WARN-05 | A device whose entry was removed returns (CAP-04-BR-07) | Info | "You were removed from the drawing because your phone was disconnected for more than 2 minutes. Enter your name to join again." (the duration is the configured CAP-04-CFG-01 value) | P-02 Entrant | Enter again |
| CAP-04-WARN-06 | The service can't be reached for an entry or by an entered phone | Error | "Can't reach Pick-a-Name right now. Check your connection and try again." | P-02 Entrant | Retry; once reconnecting has given up, a **Reload** button reloads the page |

## Open Questions

None.
