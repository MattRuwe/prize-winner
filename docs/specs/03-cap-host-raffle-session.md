# CAP-03: Host a Raffle Session

| Field | Value |
|-------|-------|
| Status | ✓ Implemented — 2026-12-22; the join code (CAP-03-BR-15 to BR-17) 2026-12-24; the looks (CAP-07) 2026-12-26 |
| Last Updated | 2026-12-24 (join code added: CAP-03-BR-15 to BR-17; amended by CAP-06); 2026-12-26 amended by CAP-07: the look picker, IF-01, AE-01 |
| Implementation Plan | [host-raffle-session-implementation.md](../plans/host-raffle-session-implementation.md); join code: [join-code-implementation.md](../plans/join-code-implementation.md) |

[← Back to Overview](00-specification-overview.md)

## Description

Lets a person running an in-person event start a live prize drawing in a few seconds, with no
account. The browser that creates a session becomes its host: it shows the host screen (the session
name, and the QR code and 6-digit join code that attendees use to enter) and stays the host across refreshes,
reconnects and extra tabs. A session lives only while it is in use. It ends when the host ends it,
when the same browser starts another one, or after the host has been away for 30 minutes, and
nothing about it is kept afterward. This is the anchor every other capability hangs off: entering
(CAP-04) and drawing (CAP-05) both happen inside a session.

## Personas Involved

- **P-01 Host:** Initiator — creates the session, shows the host screen to the room, ends it.
- **P-01 Host:** Administrator — chooses the session's name and whether disconnected entrants stay in.

## Dependencies

- **Depends on:** None.
- **Required by:** CAP-04 (Enter a Raffle) — entrants join a live session through its join link or join code and
  obey its disconnected-entrant setting and entrant limit. CAP-05 (Draw Winners) — draws happen on
  the host screen of a live session. CAP-06 (Manage Entrants) — acts on a live session's entrants.

## Information Flows

**CAP-03-IF-01: Session opened for entry**
- **Direction:** Outbound to CAP-04
- **Trigger:** A session is created (CAP-03-UC-01).
- **Data Passed:** RaffleSession (sessionId, name, keepDisconnectedEntrants, joinLink, joinCode, look (CAP-07))
- **Expected Behavior:** CAP-04 accepts entrants through the join link and the join code, shows the session name on
  the entrant's phone, applies the disconnected-entrant setting, and refuses entrants beyond the
  limit (CAP-03-CFG-02).

**CAP-03-IF-02: Session ended**
- **Direction:** Outbound to CAP-04, CAP-05, CAP-06
- **Trigger:** A session ends for any reason (CAP-03-UC-03, CAP-03-UC-04, CAP-03-UC-01 2.alt.1.3, or a restart per CAP-03-BR-10).
- **Data Passed:** RaffleSession (sessionId, endReason)
- **Expected Behavior:** Every entrant's phone shows the ended message (CAP-03-WARN-04); no further
  entries or draws are accepted; the session's entrants and wins cease to exist.

**CAP-03-IF-03: Host screen state**
- **Direction:** Inbound from CAP-04 and CAP-05
- **Trigger:** An entrant enters, disconnects, reconnects or is removed (CAP-04, or by the host in CAP-06); a draw starts or lands, a shown winner is removed, or the pool-reset notice appears or clears (CAP-05).
- **Data Passed:** Entrant (names, connected state), Win, the draw's reveal state and the pool-reset
  notice (CAP-05)
- **Expected Behavior:** Every open host tab updates the entrant count and the name starfield (or,
  in the enlarged QR view, the name list) within 2 seconds (CAP-03-BR-09), and shows the same
  reveal, winner overlay and pool-reset notice (CAP-05-BR-05, CAP-05-BR-07; hidden while the QR code
  is enlarged, CAP-03-BR-14).

## Use Cases

### CAP-03-UC-01: Create a Session

**Triggering Persona:** P-01 Host

**Preconditions:**
- The site is reachable. No account or sign-in is needed.

**Primary Flow:**
1. Host opens the home page and chooses **Let's Get Started** (shown only to a browser that hosts no
   live session; see 2.alt.1).
2. System shows the create form: **Session name** (optional, empty) and **Keep entrants who
   disconnect** (switched on), and the look picker with the default look picked (CAP-07-UC-01).
3. Host optionally types a name, optionally switches the setting off, optionally picks another look, and chooses **Create Session**.
4. System trims leading and trailing spaces from the name; an empty result means "no name".
5. System creates a live session with a new join link and join code (CAP-03-BR-15), records this browser as its host, and shows
   the host screen in this tab, in the enlarged QR view (CAP-03-UC-05, CAP-03-BR-13): the session
   name (if any), the QR code encoding the join link, the join instructions with the join code (CAP-03-BR-16),
   **Copy link**, and the entrant count (0).

**Alternative Flows:**
- **2.alt.1 This browser already hosts a live session:**
  - 2.alt.1.1 When this browser opens the home page, the system shows CAP-03-WARN-03 with two
    choices, **Return to my session** and **End it and start a new one**, in place of **Let's Get
    Started** (CAP-03-DEC-11).
  - 2.alt.1.2 **Return to my session** shows the existing host screen (CAP-03-UC-02); this use case ends.
  - 2.alt.1.3 **End it and start a new one** continues at step 2 with the create form; the existing
    session stays live while the form is open (CAP-03-DEC-12). When the host chooses **Create
    Session** and the name is valid, the system ends the existing session as in CAP-03-UC-03 steps
    4–6 (no second confirmation; choosing this option is the confirmation), with endReason Replaced,
    and then creates the new one (step 5). The ended session emits CAP-03-AE-02 (endReason Replaced),
    and the new one's CAP-03-AE-01 carries replacedPreviousSession = true.
  - 2.alt.1.4 If the host leaves the form without creating (back, closing the tab, going home), the
    existing session stays live and unchanged.
- **5.alt.1 This browser already hosts a live session when Create Session is chosen** (the form was
  opened directly, or another tab of the browser created or replaced a session while this form was
  open):
  - 5.alt.1.1 System creates nothing and ends nothing, shows CAP-03-WARN-03 for the session this
    browser hosts now, and keeps what the host typed.
  - 5.alt.1.2 The host continues as in 2.alt.1.2 or 2.alt.1.3.

**Exception Flows:**
- **3.exc.1 Name longer than CAP-03-CFG-03 (default 60) characters after trimming:**
  - 3.exc.1.1 System does not create the session and shows CAP-03-WARN-01 under the name field,
    keeping what the host typed.
  - 3.exc.1.2 Host shortens the name and continues at step 3.
- **5.exc.1 The server can't be reached when Create Session is chosen:**
  - 5.exc.1.1 System shows CAP-03-WARN-05 and creates nothing; the host retries from step 3.

**Emits:** `CAP-03-AE-01 RaffleSessionCreated` (Create) — sessionId, hasName, keepDisconnectedEntrants, replacedPreviousSession, look (CAP-07)

**Postconditions:**
- One live session exists, hosted by this browser, accepting entrants through its join link and join code.
- Any session this browser hosted before has ended.

### CAP-03-UC-02: Return to the Host Screen

**Triggering Persona:** P-01 Host

**Preconditions:**
- This browser created a session that is still live.

**Primary Flow:**
1. The host's tab refreshes or reconnects after a dropped connection, or the host opens the
   session's join link in another tab or window of the same browser, or chooses **Return to my
   session** from the home page (CAP-03-UC-01 2.alt.1.2). Opening the home page itself shows
   CAP-03-WARN-03, not the host screen (CAP-03-DEC-11); a second tab for a projector is opened by
   choosing **Return to my session** or by opening the join link.
2. System recognizes the browser as the host of its live session and shows the host screen with the
   session's current name, QR code, join code, entrants and winners.
3. System treats the host as present again (the absence timer of CAP-03-BR-05 stops).

**Alternative Flows:**
- **2.alt.1 The session ended while the host was away (expired, or a restart):**
  - 2.alt.1.1 System shows the home page with CAP-03-WARN-04 above the **Let's Get Started** button.
- **1.alt.1 The host opens the join link in the same browser:**
  - 1.alt.1.1 System shows the host screen, not the entrant form: a host never enters their own drawing.

**Exception Flows:**
- **2.exc.1 A different browser or device opens the join link:**
  - 2.exc.1.1 System shows the entrant experience (CAP-04). It never shows host controls to any
    browser except the one that created the session (CAP-03-BR-03).

**Postconditions:**
- Every open tab of the host browser shows the same live host screen.

### CAP-03-UC-03: End a Session

**Triggering Persona:** P-01 Host

**Preconditions:**
- This browser hosts a live session and shows its host screen.

**Primary Flow:**
1. Host chooses **End session**.
2. System asks for confirmation with CAP-03-WARN-02.
3. Host confirms.
4. System ends the session: it stops accepting entries and draws, and discards the session's name,
   entrants and wins (CAP-03-BR-06).
5. System shows CAP-03-WARN-04 on every entrant's phone (CAP-03-IF-02).
6. System returns every tab of the host browser to the home page.

**Alternative Flows:**
- **3.alt.1 Host cancels:**
  - 3.alt.1.1 Nothing changes; the host screen stays as it was.

**Exception Flows:**
- **4.exc.1 Host's connection is down when they confirm:**
  - 4.exc.1.1 System shows CAP-03-WARN-05 and the session stays live; the host retries once
    reconnected. If the host never reconnects, CAP-03-UC-04 ends it.

**Emits:** `CAP-03-AE-02 RaffleSessionEnded` (Delete) — sessionId, entrantCount, winCount (wins whose reveal landed), endReason

**Postconditions:**
- The session no longer exists; its join link shows the ended message, and its join code is refused like an
  unknown one (CAP-04-WARN-08).

### CAP-03-UC-04: Expire an Abandoned Session

**Triggering Persona:** System

**Preconditions:**
- A live session has had no host tab connected for 30 minutes without a break (CAP-03-CFG-01).

**Primary Flow:**
1. System ends the session as in CAP-03-UC-03 steps 4–5.
2. If the host browser comes back later, it sees CAP-03-UC-02 alternative 2.alt.1.

**Emits:** `CAP-03-AE-03 RaffleSessionExpired` (SessionLifecycle) — sessionId, entrantCount, winCount (wins whose reveal landed)

**Postconditions:**
- The session no longer exists.

### CAP-03-UC-05: Enlarge or Shrink the QR Code

**Triggering Persona:** P-01 Host

**Preconditions:**
- This browser hosts a live session and shows its host screen.

**Primary Flow:**
1. A new session opens in the enlarged QR view (CAP-03-BR-13): the session name (if any), a QR code
   as large as fits (CAP-03-BR-14), the join instructions with the join code, **Copy link**, the entrant count, and the entrants' names as a list, newest first. The starfield, **Show
   Winner**, the winner overlay and the pool-reset notice are not shown. **End session** and
   **Shrink QR code** are.
2. As people enter or are removed, every host tab updates the count and the list within 2 seconds
   (CAP-03-BR-09). When the list has more names than fit, the oldest names are left off the bottom;
   the count still counts everyone.
3. When everyone has joined, the host chooses **Shrink QR code**.
4. Every host tab shows the standard view within 2 seconds: the QR panel at its standard size over
   the starfield of names, with **Show Winner** and the rest of CAP-05's draw controls, and
   **Enlarge QR code**.
5. If more people arrive later, the host chooses **Enlarge QR code**, and every host tab returns to
   the enlarged QR view within 2 seconds (as step 1, with the names entered so far). The host
   continues at step 3.

**Alternative Flows:**
- **5.alt.1 A reveal is playing:**
  - 5.alt.1.1 **Enlarge QR code** can't be chosen until the reveal lands (CAP-05-BR-07).
- **1.alt.1 A host tab opens, refreshes or reconnects:**
  - 1.alt.1.1 It shows whichever view the session is in now.

**Exception Flows:**
- **3.exc.1 The service can't be reached when the host chooses Shrink QR code (step 3) or Enlarge QR code (step 5):**
  - 3.exc.1.1 System shows CAP-03-WARN-05 and no tab changes view; the host retries.

**Emits:** None (CAP-03-DEC-19).

**Postconditions:**
- Every host tab shows the session's current view. Entrants' phones are unaffected.

### CAP-03-UC-06: Copy the Join Link

**Triggering Persona:** P-01 Host

**Preconditions:**
- This browser hosts a live session and shows its host screen, in either view.

**Primary Flow:**
1. Host chooses **Copy link**.
2. System puts the session's join link on the device's clipboard and shows CAP-03-WARN-06 beside the
   button.
3. Host pastes the link wherever they want to send it.

**Exception Flows:**
- **2.exc.1 The browser doesn't allow the copy:**
  - 2.exc.1.1 System shows CAP-03-WARN-07 with the join link as selectable text, so the host can
    copy it by hand. The message stays until the host closes it.

**Emits:** None (CAP-03-DEC-25).

**Postconditions:**
- The session is unchanged.

## UI Behavior & Display States

| View | Empty State | Loading State | Default Sort | Pagination | Key Interactions |
|------|-------------|---------------|--------------|------------|------------------|
| Home | Title "Pick-a-Name", the line "Easily enroll and select winners during your events!", then the join code field and **Join** (CAP-04-UC-04), then **Let's Get Started** below them (CAP-04-DEC-20). With a previous session ended: CAP-03-WARN-04 above the button | None (static) | n/a | None | **Let's Get Started**; when this browser hosts a live session, CAP-03-WARN-03 with **Return to my session** / **End it and start a new one** in place of **Let's Get Started**, above the join code field (CAP-04-DEC-20) |
| Create session | Name empty; **Keep entrants who disconnect** on; the default look picked in the look picker (CAP-07-BR-14) | **Create Session** shows it is working and can't be pressed twice | n/a | None | Inline length error (CAP-03-WARN-01) |
| Host screen | Session name (if any) above the QR code, the join instructions with the join code, **Copy link**, and "No one has joined yet. Scan the QR code or type the code to enter." with entrant count 0 | "Connecting…" until the live session is shown | Starfield: no order; the enlarged QR view's list: newest first | None; in the standard view all names (up to 500) appear in the starfield, by turns in the looks where they don't all fit (CAP-07-BR-06); in the enlarged QR view's list the oldest names that don't fit are left off | **End session** (confirmed); **Show Winner**, the reveal, the winner overlay "🏆 <name> 🏆" and the pool-reset notice (CAP-05-WARN-01) are CAP-05's (CAP-05-UC-01, CAP-05-BR-05 to BR-07) and show identically in every host tab; two views (CAP-03-UC-05): the **enlarged QR view** (the default for a new session: a large QR code, the join instructions with the join code, **Copy link**, the entrant count and the names as a list, newest first, oldest left off when they don't fit; **Shrink QR code** and **End session**) and the **standard view** (QR panel, with the join instructions and **Copy link**, over an animated starfield of entrant names, CAP-05's draw controls, **Enlarge QR code** and **End session**). Both views have **Manage people**, which opens CAP-06's panel in that tab only (CAP-06-UC-01). Every host tab shows the same view, in the session's look; what "starfield" and "winner overlay" are in each look is in CAP-07. Connection lost: CAP-03-WARN-05 over the page; when reconnecting gives up, CAP-03-WARN-05 with **Reload** |

## Data Entities

### RaffleSession

| Attribute | Type | Required | Constraints | Description |
|-----------|------|----------|-------------|-------------|
| sessionId | identifier | Yes | Unique among live sessions; not guessable from any other session's identifier or link | Identifies the session in its join link |
| name | text | No | 1 to CAP-03-CFG-03 (default 60) characters after trimming; absent when blank | Shown on the host screen and entrants' phones |
| keepDisconnectedEntrants | boolean | Yes | Default true; fixed at creation | Whether entrants stay in the drawing while their device is disconnected (applied by CAP-04) |
| joinLink | text | Yes | Derived from sessionId; the address the QR code encodes | Where entrants go to enter |
| joinCode | text | Yes | Exactly 6 digits, 000000 to 999999, leading zeros kept; chosen at random; unique among live sessions; fixed for the session's life (CAP-03-BR-15) | What entrants type on the home page to enter; shown as two groups of three |
| hostBrowser | identifier | Yes | One browser; never shown to anyone | The browser allowed to act as host |
| hostAbsentSince | date-time | No | Set when the session is created (it starts with no host tab attached); cleared when a host tab attaches; set again when the last host tab detaches or disconnects | Drives expiry (CAP-03-BR-05) |
| state | enum | Yes | Live, Ended | Where the session is in its life |
| endReason | enum | No | HostEnded, Replaced, Expired, Restart; set on entering Ended | Why it ended |
| qrEnlarged | boolean | Yes | True when the session is created; changed only by the host (CAP-03-UC-05) | Which view every host tab shows: the enlarged QR view (true) or the standard view (false) |

**Concrete Example:**
> sessionId = "k7Qm2xVt9LpR", name = "Holiday Party 2026", keepDisconnectedEntrants = true,
> joinLink = "https://www.picka.name/join/k7Qm2xVt9LpR", joinCode = "482913" (shown as
> "482 913"), hostAbsentSince = absent, state = Live,
> qrEnlarged = true

**Relationships:**
- RaffleSession has-many Entrant (CAP-04)
- RaffleSession has-many Win (CAP-05)

**State Transitions:**

| From State | To State | Trigger | Conditions |
|------------|----------|---------|------------|
| (none) | Live | Host chooses Create Session (CAP-03-UC-01) | Name valid |
| Live | Ended | Host confirms End session (CAP-03-UC-03) | endReason = HostEnded |
| Live | Ended | Same browser creates a new session after choosing End it and start a new one (CAP-03-UC-01 2.alt.1.3, at Create Session) | endReason = Replaced; leaving the form without creating changes nothing |
| Live | Ended | No host tab connected for CAP-03-CFG-01 (CAP-03-UC-04) | endReason = Expired |
| Live | Ended | The service restarts or is redeployed | endReason = Restart |

An Ended session is not kept: once ended, it and its entrants and wins are discarded, its join
link behaves as an unknown link, and its join code behaves as an unknown code.

## Business Rules

| Rule ID | Rule Statement | Type | Enforcement Point |
|---------|----------------|------|-------------------|
| CAP-03-BR-01 | The session name is optional. The system MUST trim leading and trailing spaces; IF the result is empty THEN the session has no name; IF it is longer than CAP-03-CFG-03 (default 60) characters, counted as user-perceived characters (an emoji or an accented letter counts as one) after trimming, THEN the system MUST NOT create the session and MUST show CAP-03-WARN-01 | Validation | CAP-03-UC-01 step 4 |
| CAP-03-BR-02 | keepDisconnectedEntrants MUST default to on, MUST be chosen only when the session is created, and MUST NOT change while the session is live | Constraint | CAP-03-UC-01 step 2; no later use case offers a change |
| CAP-03-BR-03 | Only the browser that created a session MAY see its host screen or end it. Any other browser or device opening the session's link MUST get the entrant experience (CAP-04) | Authorization | CAP-03-UC-02 step 2, CAP-03-UC-03 step 1 |
| CAP-03-BR-04 | A browser MUST host at most one live session. IF it starts a new session while hosting one THEN the system MUST end the old one (endReason Replaced) before creating the new one, and only when the new one is created: choosing End it and start a new one ends nothing by itself (CAP-03-DEC-12) | Constraint | CAP-03-UC-01 2.alt.1.3 |
| CAP-03-BR-05 | IF no tab of the host browser has been connected to a live session (a tab showing that session's host screen) for CAP-03-CFG-01 without a break THEN the system MUST end the session (endReason Expired). Any host tab reconnecting before then MUST reset the timer. The timer measures elapsed time, so clock changes (daylight saving) do not affect it | Sequencing | CAP-03-UC-04, CAP-03-UC-02 step 3 |
| CAP-03-BR-06 | WHEN a session ends, for any reason, the system MUST discard its name, entrants and wins and MUST NOT keep any record of them, apart from the activity events of CAP-03-AE-02 and CAP-03-AE-03 | Constraint | CAP-03-UC-03 step 4, CAP-03-UC-04 step 1 |
| CAP-03-BR-07 | Each session's join link MUST be unique among live sessions and MUST NOT be guessable from another session's link (the join code is short on purpose and is protected by CAP-04-BR-16 instead); a link to an ended or unknown session MUST show CAP-03-WARN-04 instead of an entry form | Constraint | CAP-03-UC-01 step 5 |
| CAP-03-BR-08 | Ending a session from the host screen MUST require confirmation (CAP-03-WARN-02) | Validation | CAP-03-UC-03 step 2 |
| CAP-03-BR-09 | Every open tab of the host browser MUST show the same session state, and an entrant joining or leaving, a draw, or the session ending MUST appear in every host tab within 2 seconds | Constraint | CAP-03-UC-02, CAP-03-IF-03 |
| CAP-03-BR-10 | IF the service restarts or is redeployed THEN every live session ends (endReason Restart). Hosts and entrants MUST see CAP-03-WARN-04 when their page next reaches the service. No activity event is emitted for a restart | Constraint | Service start |
| CAP-03-BR-11 | A session MUST NOT accept more than CAP-03-CFG-02 entrants; CAP-04 enforces it when an entrant joins | Constraint | CAP-04 entry (via CAP-03-IF-01) |
| CAP-03-BR-12 | The host browser MUST NOT be entered as an entrant in its own session | Authorization | CAP-03-UC-02 1.alt.1 |
| CAP-03-BR-13 | A new session MUST start in the enlarged QR view. The host MAY switch between the enlarged QR view and the standard view at any time while no reveal is playing, any number of times; every host tab, including one opened, refreshed or reconnected later, MUST show the session's current view, and a switch MUST reach every host tab within 2 seconds. Entrants' phones MUST NOT change | Constraint | CAP-03-UC-01 step 5, CAP-03-UC-05 |
| CAP-03-BR-14 | WHILE the enlarged QR view is shown, the host screen MUST show the session name (on one line, cut short with "…" if longer), the QR code, the join instructions with the join code (CAP-03-BR-16), **Copy link**, the entrant count, **Shrink QR code**, **Manage people** (CAP-06) and **End session** without scrolling, and the entrants' names that fit as a list, newest first. The QR code MUST be as large as the screen allows, never smaller than the standard view's QR code on the same screen, and on a screen 1280×900 or larger at least twice its width (CAP-03-DEC-20). The QR code has first claim on the space: the name list gets what is left, down to none on a small screen (CAP-03-DEC-21). The view MUST NOT show the starfield, **Show Winner**, the winner overlay or the pool-reset notice (CAP-05-WARN-01). Names in the list are displayed as text (CAP-04-BR-12). Shrinking MUST bring back the winner overlay and pool-reset notice if they would otherwise be showing | Constraint | CAP-03-UC-05 steps 1, 2 and 4 |
| CAP-03-BR-15 | WHEN a session is created THEN the system MUST give it a join code of exactly 6 digits, chosen at random with every unused code equally likely, that no other live session has. The code MUST NOT change while the session is live, MUST NOT be derivable from the join link or from another session's code, and MUST stop working when the session ends. An ended session's code MAY be given to a later session | Constraint | CAP-03-UC-01 step 5 |
| CAP-03-BR-16 | Both views of the host screen MUST show the join instructions: "Go to picka.name and enter" followed by the join code as two groups of three digits ("482 913"). The address is the site's own address without "https://" or "www.". On a screen 1280×900 or larger in the enlarged QR view, the code MUST be the largest text on the screen. The host screen MUST NOT show the join link as text, except in CAP-03-WARN-07 | Constraint | CAP-03-UC-01 step 5, CAP-03-UC-05 steps 1 and 4 |
| CAP-03-BR-17 | Both views of the host screen MUST offer **Copy link**, which copies the full join link and confirms it with CAP-03-WARN-06; IF the browser doesn't allow the copy THEN the system MUST show CAP-03-WARN-07 | Constraint | CAP-03-UC-06 |

## Configuration Points

| Config ID | Name | Default Value | Valid Range | Configured By | Description |
|-----------|------|---------------|-------------|---------------|-------------|
| CAP-03-CFG-01 | Host absence limit | 30 minutes | 5–720 minutes | Deployment | How long a live session waits with no host tab connected before it ends |
| CAP-03-CFG-02 | Entrants per session | 500 | 10–2,000 | Deployment | Most entrants one session accepts |
| CAP-03-CFG-03 | Session name length | 60 characters | 20–200 | Deployment | Longest session name accepted, in user-perceived characters after trimming (CAP-03-BR-01); the input's own length limit is advisory only |

## Acceptance Criteria

| ID | Criterion |
|----|-----------|
| AC-03-01 | GIVEN a browser with no live session, WHEN the host creates a session named "Holiday Party 2026" with the setting left on, THEN the host screen shows "Holiday Party 2026", a QR code that opens the join link, the join instructions with a 6-digit code, **Copy link**, "No one has joined yet. Scan the QR code or type the code to enter." and the session's keepDisconnectedEntrants is on |
| AC-03-02 | GIVEN the create form, WHEN the host leaves the name blank (or only spaces) and creates, THEN the session is created with no name and the host screen shows no name line |
| AC-03-03 | GIVEN the create form, WHEN the host enters a 60-character name, THEN the session is created with that name |
| AC-03-04 | GIVEN the create form, WHEN the host enters a 61-character name, THEN no session is created, CAP-03-WARN-01 shows, and the typed name is kept |
| AC-03-05 | GIVEN the create form, WHEN the host switches "Keep entrants who disconnect" off and creates, THEN the session's keepDisconnectedEntrants is off, and the host screen offers no way to change it |
| AC-03-06 | GIVEN a live session, WHEN the host refreshes the host tab, THEN the same host screen returns with the same entrants and winners |
| AC-03-07 | GIVEN a live session, WHEN the host browser opens the join link in a second tab (or opens the home page there and chooses Return to my session), THEN both tabs show the host screen, and an entrant joining appears in both within 2 seconds |
| AC-03-08 | GIVEN a live session, WHEN the host browser opens the session's join link, THEN it sees the host screen and no entrant form |
| AC-03-09 | GIVEN a live session, WHEN a different browser opens the join link, THEN it sees the entrant experience and no host controls |
| AC-03-10 | GIVEN a live session, WHEN the host chooses End session and confirms, THEN every entrant phone shows CAP-03-WARN-04, every host tab returns to the home page, and the join link shows CAP-03-WARN-04 |
| AC-03-11 | GIVEN a live session, WHEN the host chooses End session and cancels, THEN the session stays live and unchanged |
| AC-03-12 | GIVEN a browser hosting a live session, WHEN it opens the home page, THEN it sees CAP-03-WARN-03 with Return to my session and End it and start a new one, and no Let's Get Started |
| AC-03-13 | GIVEN CAP-03-WARN-03 is shown, WHEN the host chooses End it and start a new one and creates a session, THEN the old session's entrants see CAP-03-WARN-04 and the new session is live |
| AC-03-14 | GIVEN CAP-03-WARN-03 is shown, WHEN the host chooses Return to my session, THEN the existing host screen shows unchanged |
| AC-03-15 | GIVEN a live session whose host tabs all disconnected 29 minutes ago, WHEN a host tab reconnects, THEN the session is still live and the absence timer resets |
| AC-03-16 | GIVEN a live session whose host tabs have all been disconnected for 30 minutes, THEN the session ends and every entrant phone shows CAP-03-WARN-04 |
| AC-03-17 | GIVEN a session that expired while the host was away, WHEN the host browser returns, THEN it sees the home page with CAP-03-WARN-04 |
| AC-03-18 | GIVEN live sessions, WHEN the service restarts, THEN each host and entrant page that reaches the service shows CAP-03-WARN-04 and the old join links show CAP-03-WARN-04 |
| AC-03-19 | GIVEN a link to a session id that never existed, WHEN anyone opens it, THEN they see CAP-03-WARN-04 and no entry form |
| AC-03-20 | GIVEN two sessions created in a row, THEN their join links differ, and neither can be derived from the other |
| AC-03-21 | GIVEN a session has ended, THEN no data about its name, entrants or wins can be retrieved from the system |
| AC-03-22 | GIVEN the create form, WHEN the server can't be reached as the host chooses Create Session, THEN CAP-03-WARN-05 shows and no session is created |
| AC-03-23 | GIVEN a live session, WHEN the host confirms End session while their connection is down, THEN CAP-03-WARN-05 shows and the session stays live |
| AC-03-24 | GIVEN a session created, ended by the host, or expired, THEN exactly one activity event (CAP-03-AE-01, AE-02 or AE-03 respectively) is recorded; GIVEN a session replaced, THEN one CAP-03-AE-02 (endReason Replaced) is recorded for the old session and one CAP-03-AE-01 (replacedPreviousSession = true) for the new one. Each carries the listed properties and no session name or entrant names; a refused create or a failed end records none (CAP-03-DEC-14) |
| AC-03-25 | GIVEN CAP-03-WARN-03 is shown, WHEN the host chooses End it and start a new one and then leaves the create form without choosing Create Session, THEN the existing session is still live and unchanged, and its entrants see no change |
| AC-03-26 | GIVEN a browser hosting a live session with the create form open in another tab (opened at the form's address, or before another tab replaced the session), WHEN the host chooses Create Session there, THEN no session is created or ended, CAP-03-WARN-03 shows for the session the browser hosts now, and the typed name is kept |
| AC-03-27 | GIVEN a session name of 60 user-perceived characters that include emoji and accented letters, WHEN the host creates the session, THEN it is accepted; with 61 such characters, CAP-03-WARN-01 shows |
| AC-03-28 | GIVEN the host creates a session, THEN the host screen shows the enlarged QR view: on a 1440×900 screen a QR code at least twice the width of the standard view's, the join instructions with the join code, **Copy link**, "No one has joined yet. Scan the QR code or type the code to enter.", **Shrink QR code**, **Manage people** (CAP-06) and **End session**, and no starfield and no **Show Winner**; a draw requested for the session is refused and changes nothing |
| AC-03-29 | GIVEN the enlarged QR view, WHEN Ana, then Ben, then Cy enter, THEN within 2 seconds of each entry every host tab's list shows the names newest first (Cy, Ben, Ana) and the count is 3; WHEN Ben is removed, THEN the list shows Cy, Ana and the count is 2 |
| AC-03-30 | GIVEN the enlarged QR view on a 1366×768 screen with 500 entrants and a 60-character session name, THEN the page doesn't scroll, the session name is on one line, the QR code is at least as wide as the standard view's on that screen, the join instructions with the join code, **Copy link**, count, **Shrink QR code**, **Manage people** (CAP-06) and **End session** are all on screen, the newest names show as a list, the oldest are left off, and the count shows 500; the same holds at 1024×768 and at 375×667, where the list may show no names |
| AC-03-31 | GIVEN the enlarged QR view with two host tabs open, WHEN the host chooses Shrink QR code in one, THEN within 2 seconds both show the standard view with the starfield and **Show Winner**; WHEN the host then chooses Enlarge QR code in either, THEN within 2 seconds both show the enlarged QR view |
| AC-03-32 | GIVEN a session in the standard view, WHEN the host refreshes or opens a new host tab, THEN it shows the standard view; GIVEN it is in the enlarged QR view, THEN it shows the enlarged QR view |
| AC-03-33 | GIVEN a reveal is playing, THEN **Enlarge QR code** can't be chosen; GIVEN the winner overlay for Ana is showing, WHEN the host enlarges and then shrinks the QR code, THEN the overlay is hidden while enlarged and "🏆 Ana 🏆" shows again after shrinking. In looks other than Classic, that look's winner display stands in for "🏆 Ana 🏆" (CAP-07) |
| AC-03-34 | GIVEN the host's connection is down, WHEN they choose Shrink QR code, THEN CAP-03-WARN-05 shows and every host tab stays in the enlarged QR view |
| AC-03-35 | GIVEN an entrant's phone showing the entered view, WHEN the host enlarges or shrinks the QR code, THEN the phone does not change |
| AC-03-36 | GIVEN two live sessions, THEN each has a join code of exactly 6 digits and the codes differ; GIVEN a session whose random choice is a code another live session has, THEN it gets a different code |
| AC-03-37 | GIVEN a session whose join code is 004271, THEN the host screen shows "Go to picka.name and enter" and "004 271" in both views, the join link is not shown as text, and at 1440×900 in the enlarged QR view the code is the largest text on the screen |
| AC-03-38 | GIVEN a live session, WHEN the host refreshes, opens a second host tab, or enlarges or shrinks the QR code, THEN every host tab shows the same join code |
| AC-03-39 | GIVEN the host screen in either view, WHEN the host chooses Copy link, THEN the clipboard holds the session's full join link and CAP-03-WARN-06 shows |
| AC-03-40 | GIVEN a browser that refuses the copy, WHEN the host chooses Copy link, THEN CAP-03-WARN-07 shows with the full join link as selectable text, all of it on screen at 1440×900 and at 375×667, until the host closes it |

## Traceability

**Business Rule → Acceptance Criteria:**

| Rule ID | Acceptance Criteria |
|---------|---------------------|
| CAP-03-BR-01 | AC-03-02, AC-03-03, AC-03-04, AC-03-27 |
| CAP-03-BR-02 | AC-03-01, AC-03-05 |
| CAP-03-BR-03 | AC-03-08, AC-03-09 |
| CAP-03-BR-04 | AC-03-12, AC-03-13, AC-03-25, AC-03-26 |
| CAP-03-BR-05 | AC-03-15, AC-03-16 |
| CAP-03-BR-06 | AC-03-21 |
| CAP-03-BR-07 | AC-03-19, AC-03-20 |
| CAP-03-BR-08 | AC-03-10, AC-03-11 |
| CAP-03-BR-09 | AC-03-07 |
| CAP-03-BR-10 | AC-03-18 |
| CAP-03-BR-11 | AC-04-15, AC-04-16 (in CAP-04: entry refused when full) |
| CAP-03-BR-12 | AC-03-08 |
| CAP-03-BR-13 | AC-03-28, AC-03-31, AC-03-32, AC-03-33, AC-03-35 |
| CAP-03-BR-14 | AC-03-28, AC-03-29, AC-03-30, AC-03-33, AC-04-29 |
| CAP-03-BR-15 | AC-03-36, AC-03-38, AC-04-36 (in CAP-04: an ended session's code is refused) |
| CAP-03-BR-16 | AC-03-01, AC-03-28, AC-03-37 |
| CAP-03-BR-17 | AC-03-39, AC-03-40 |

**Use Case Flow → Acceptance Criteria:**

| Use Case | Flow | Acceptance Criteria |
|----------|------|---------------------|
| CAP-03-UC-01 | Primary Flow | AC-03-01, AC-03-02, AC-03-03, AC-03-05, AC-03-24 |
| CAP-03-UC-01 | 2.alt.1 | AC-03-12, AC-03-13, AC-03-14, AC-03-24, AC-03-25 |
| CAP-03-UC-01 | 3.exc.1 | AC-03-04, AC-03-27 |
| CAP-03-UC-01 | 5.alt.1 | AC-03-26 |
| CAP-03-UC-01 | 5.exc.1 | AC-03-22 |
| CAP-03-UC-02 | Primary Flow | AC-03-06, AC-03-07, AC-03-15 |
| CAP-03-UC-02 | 1.alt.1 | AC-03-08 |
| CAP-03-UC-02 | 2.alt.1 | AC-03-17 |
| CAP-03-UC-02 | 2.exc.1 | AC-03-09 |
| CAP-03-UC-03 | Primary Flow | AC-03-10, AC-03-24 |
| CAP-03-UC-03 | 3.alt.1 | AC-03-11 |
| CAP-03-UC-03 | 4.exc.1 | AC-03-23 |
| CAP-03-UC-04 | Primary Flow | AC-03-16, AC-03-24 |
| CAP-03-UC-05 | Primary Flow | AC-03-28, AC-03-29, AC-03-30, AC-03-31, AC-03-35 |
| CAP-03-UC-05 | 5.alt.1 | AC-03-33 |
| CAP-03-UC-05 | 1.alt.1 | AC-03-32 |
| CAP-03-UC-05 | 3.exc.1 | AC-03-34 |
| CAP-03-UC-06 | Primary Flow | AC-03-39 |
| CAP-03-UC-06 | 2.exc.1 | AC-03-40 |

## Current vs. New Behavior

| Aspect | Current Behavior | New Behavior | Migration Notes |
|--------|------------------|--------------|-----------------|
| Host refresh | Refreshing the host page lost the session | The same browser returns to its live session | None: nothing is carried over from the old site |
| Session end | A session ended only when every participant had disconnected | Ends by End session, by starting another, after 30 minutes with no host, or on restart | None |
| Session name | Shown only on entrants' phones, no length limit | Shown on the host screen too; up to 60 characters | None |
| Disconnected entrants | Always removed | Kept by default; host chooses at creation (applied by CAP-04) | None |
| Several sessions per browser | Each tab could create its own | One live session per host browser | None |
| QR code size | Fixed; the host zoomed the browser to make it bigger while people joined | A new session opens with an enlarged QR code and a list of names; the host shrinks it to the starfield to draw, and can enlarge it again | None |
| Analytics | Every page loaded Google Analytics (gtag.js) | No third-party analytics; usage is read from the app's own activity events (CAP-03-DEC-13) | None |
| Join link on the host screen | The full link shown as text | A 6-digit join code with "Go to picka.name and enter"; **Copy link** copies the full link (2026-12-24) | None: sessions don't outlive the deploy |

## Amendments to Other Capabilities

| Capability | Change |
|------------|--------|
| CAP-04 Enter a Raffle | Host-screen updates (CAP-04-BR-11, UI row) name the enlarged QR view's name list alongside the starfield; CAP-04-BR-12 and AC-04-29 include the list (2026-12-22). Joining by typed code: CAP-04-UC-04, BR-14 to BR-17 (2026-12-24) |
| CAP-05 Draw Winners | **Show Winner**, the winner overlay and the pool-reset notice show only in the standard view (CAP-03-BR-14), and a draw is refused while the session is in the enlarged QR view; CAP-05-BR-05, BR-06, BR-07, CAP-05-UC-01's preconditions and the host-screen UI row say so (2026-12-22) |

## Key Decisions

| Decision ID | Decision | Rationale | Alternatives Considered |
|-------------|----------|-----------|-------------------------|
| CAP-03-DEC-01 | The host is the browser that created the session; no accounts | Product has no stored data; matches the old site | A private host link usable from any device; sign-in with Microsoft/Google |
| CAP-03-DEC-02 | The host browser resumes its session after a refresh or reconnect | A refresh mid-event must not lose the drawing | Ending the session when the host page closes (the old behavior) |
| CAP-03-DEC-03 | A session with no host connected ends after 30 minutes | Clears abandoned sessions quickly | 2 hours; 12 hours |
| CAP-03-DEC-04 | An End session button with confirmation; one live session per host browser | Lets the host finish cleanly and avoids orphaned sessions | No end button with several sessions per browser; end button with several sessions |
| CAP-03-DEC-05 | Keep-disconnected-entrants is chosen at creation, default on, and fixed after | Stakeholder choice | A switch changeable during the event; a one-time "remove disconnected now" button; both |
| CAP-03-DEC-06 | At most 500 entrants per session | Covers meetups to mid-size conferences while every name fits the starfield | 200; 2,000 |
| CAP-03-DEC-07 | Session name optional, up to 60 characters, shown on the host screen and entrants' phones | Lets the room see which drawing it is | Phones only (as before); required |
| CAP-03-DEC-08 | Every tab of the host browser shows the live host screen, in sync | Supports a projector tab plus a laptop tab | Newest tab takes over |
| CAP-03-DEC-09 | A restart or redeploy ends every live session; accepted | Surviving restarts needs a paid store, which the product rules out | Holding deploys while sessions are live; a temporary store |
| CAP-03-DEC-10 | Create Session has no abuse protection for now: no human check, no rate limit, no cap on live sessions. A deliberate exception to NF-SEC-11 (2026-12-21) | Free, low-traffic site; revisit if it is abused | Rate limit per address plus a live-session cap; a human check (Cloudflare Turnstile); both |
| CAP-03-DEC-11 | A host browser with a live session that opens the home page sees CAP-03-WARN-03 (Return to my session / End it and start a new one), not the host screen; a refresh, a reconnect or the join link still shows the host screen (2026-12-21) | Keeps the one way to start a new drawing; a projector tab is one click away | Home goes straight to the host screen, with a new-session control there; home goes to the host screen and WARN-03 is dropped |
| CAP-03-DEC-12 | **End it and start a new one** only opens the create form; the old session ends when the new one is created, and backing out leaves it live (2026-12-21) | A host who changes their mind mid-event must not lose the drawing | Ending the old session as soon as the option is chosen |
| CAP-03-DEC-13 | The new site loads no third-party analytics; the old site's Google Analytics is dropped (2026-12-21) | Fewer third parties seeing attendees; the activity events answer usage questions | Keep Google Analytics |
| CAP-03-DEC-14 | Activity events (NF-ACT-01 to 03, 06, 07) apply to these anonymous actions as written here: AE-01 to AE-03 are emitted on success only, with no actor identity; a refused create (name too long) or a failed end emits nothing. NF-ACT-04, 05 and 08 do not apply (no sign-in, no accounts) (2026-12-21) | With no actor identity a refusal event says nothing a support question needs; low value for its cost | Emitting BusinessFailure events for refusals |
| CAP-03-DEC-15 | The host can enlarge the QR code while people join, in an enlarged QR view showing the QR code, join link, count and a list of names, newest first (stakeholder, 2026-12-22) | Attendees scan from across the room, and still see their own name appear | QR code plus a narrow starfield strip; QR code and count only |
| CAP-03-DEC-16 | **Show Winner** is not offered in the enlarged QR view; the host shrinks it first (stakeholder, 2026-12-22) | Keeps the big view simple, and the draw always plays in the starfield | Show Winner in either view, shrinking automatically |
| CAP-03-DEC-17 | The view is the session's, so every host tab follows a switch within 2 seconds (stakeholder, 2026-12-22) | The host can run the projector from a laptop tab, as with the draw (CAP-03-DEC-08) | Each tab keeps its own view |
| CAP-03-DEC-18 | A new session starts in the enlarged QR view (stakeholder, 2026-12-22) | The host always enlarges it while people join | Start in the standard view |
| CAP-03-DEC-19 | The controls are **Enlarge QR code** and **Shrink QR code**; they can be used any number of times, so late arrivals can be let in after a draw; switching emits no activity event. Defaults chosen during spec writing (2026-12-22) | Plain words; a switch is a display choice, not a usage fact worth recording | One-way shrink; a recorded event per switch |
| CAP-03-DEC-20 | The enlarged QR code is as large as fits with the name, link, count and buttons still on screen without scrolling; "at least twice the standard size" is required only on screens 1280×900 or larger (stakeholder, review round 1, 2026-12-22) | On phones, small laptops and 1366×768 projectors twice the size doesn't fit beside everything else, and a Shrink button below the fold is worse than a slightly smaller code | Twice everywhere, letting the page scroll; the QR code alone in the paper column with everything else in the sky |
| CAP-03-DEC-21 | When space is short, the name list shrinks before the QR code does, down to no list on a small screen, and the enlarged QR code is never smaller than the standard one; the session name stays on one line in the enlarged view (stakeholder, review round 1, 2026-12-22; floor and one-line name follow from it in round 2) | Scanning from across the room is the point of the view; the list only has to show each person their own name arriving | Splitting the space evenly |
| CAP-03-DEC-22 | Each session has a short join code of 6 digits, shown as "482 913" (stakeholder, 2026-12-24) | People who can't scan can type it on a number pad; no look-alike characters; easy to read aloud | 4 digits (easy to land in a stranger's raffle); 5 letters and digits (slower to type and say); two short words (more typing, spelling mistakes, a word list to keep clean) |
| CAP-03-DEC-23 | The join code replaces the join link text on the host screen, and **Copy link** is added (stakeholder, 2026-12-24) | Nobody types the long link from a screen, and it leaves the most room for the QR code; the host can still send the link | No copy button; showing both |
| CAP-03-DEC-24 | A code is unique only among live sessions and can be used again after its session ends; the entry form's session name is what tells a person they are in the wrong raffle. Default chosen during spec writing (2026-12-24) | Nothing is kept after a session ends (CAP-03-BR-06); with a million codes, a quick reuse is very unlikely | Holding ended codes back for a time |
| CAP-03-DEC-25 | Copying the link emits no activity event. In the enlarged QR view on a large screen the code is the largest text, and the QR code keeps first claim on the space. Defaults chosen during spec writing (2026-12-24) | A copy is not a usage fact worth recording; the code has to be read from across the room | A recorded event per copy |

## Warnings & Notifications

| Warning/Notification ID | Trigger Condition | Severity | Message | Target Persona | Action |
|-------------------------|-------------------|----------|---------|----------------|--------|
| CAP-03-WARN-01 | Session name over CAP-03-CFG-03 (default 60) characters | Error | "Session names can be up to 60 characters." (the number is the configured CAP-03-CFG-03 value) | P-01 Host | Shorten the name |
| CAP-03-WARN-02 | Host chooses End session | Warning | "End this session? Everyone who entered will be removed and the winners cleared. This can't be undone." Buttons: **End session** / **Cancel** | P-01 Host | Confirm or cancel |
| CAP-03-WARN-03 | A browser hosting a live session opens the home page, or chooses Create Session while it hosts one (CAP-03-UC-01 5.alt.1) | Info | "You already have a session running." When the session has a name: "You already have a session running: <session name>." Buttons: **Return to my session** / **End it and start a new one** | P-01 Host | Return or replace |
| CAP-03-WARN-04 | A page reaches an ended or unknown session | Info | "This session has ended." | P-01 Host, P-02 Entrant | Host: start a new session; entrant: none |
| CAP-03-WARN-05 | The service can't be reached for a host action | Error | "Can't reach Pick-a-Name right now. Check your connection and try again." | P-01 Host | Retry; once reconnecting has given up, a **Reload** button reloads the page, which shows the host screen again, or CAP-03-WARN-04 if the session ended |
| CAP-03-WARN-06 | The join link was copied (CAP-03-UC-06) | Info | "Link copied." | P-01 Host | None |
| CAP-03-WARN-07 | The browser doesn't allow the copy (CAP-03-UC-06 2.exc.1) | Error | "Couldn't copy the link. Select it here and copy it:" followed by the join link | P-01 Host | Copy it by hand |

## Open Questions

| ID | Question | Raised | Blocks | Status |
|----|----------|--------|--------|--------|
| CAP-03-OQ-01 | How long does a session live with no host connected before it ends? | 2026-12-21, discovery | CAP-03 spec | Answered 2026-12-21 — CAP-03-DEC-03 |
| CAP-03-OQ-02 | Largest session size to support (was overview OQ-01)? | 2026-12-21, discovery | CAP-03, CAP-04, CAP-05 specs | Answered 2026-12-21 — CAP-03-DEC-06 |
