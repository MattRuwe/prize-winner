# CAP-03: Host a Raffle Session

| Field | Value |
|-------|-------|
| Status | ✓ Implemented — 2026-12-22 |
| Last Updated | 2026-12-22 |
| Implementation Plan | [host-raffle-session-implementation.md](../plans/host-raffle-session-implementation.md) |

[← Back to Overview](00-specification-overview.md)

## Description

Lets a person running an in-person event start a live prize drawing in a few seconds, with no
account. The browser that creates a session becomes its host: it shows the host screen (the session
name, a QR code and the join link that attendees use to enter) and stays the host across refreshes,
reconnects and extra tabs. A session lives only while it is in use. It ends when the host ends it,
when the same browser starts another one, or after the host has been away for 30 minutes, and
nothing about it is kept afterward. This is the anchor every other capability hangs off: entering
(CAP-04) and drawing (CAP-05) both happen inside a session.

## Personas Involved

- **P-01 Host:** Initiator — creates the session, shows the host screen to the room, ends it.
- **P-01 Host:** Administrator — chooses the session's name and whether disconnected entrants stay in.

## Dependencies

- **Depends on:** None.
- **Required by:** CAP-04 (Enter a Raffle) — entrants join a live session through its join link and
  obey its disconnected-entrant setting and entrant limit. CAP-05 (Draw Winners) — draws happen on
  the host screen of a live session. CAP-06 (Manage Entrants) — acts on a live session's entrants.

## Information Flows

**CAP-03-IF-01: Session opened for entry**
- **Direction:** Outbound to CAP-04
- **Trigger:** A session is created (CAP-03-UC-01).
- **Data Passed:** RaffleSession (sessionId, name, keepDisconnectedEntrants, joinLink)
- **Expected Behavior:** CAP-04 accepts entrants through the join link, shows the session name on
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
- **Trigger:** An entrant enters, disconnects, reconnects or is removed (CAP-04); a draw starts or lands, a shown winner is removed, or the pool-reset notice appears or clears (CAP-05).
- **Data Passed:** Entrant (names, connected state), Win, the draw's reveal state and the pool-reset
  notice (CAP-05)
- **Expected Behavior:** Every open host tab updates the entrant count and the name starfield within
  2 seconds (CAP-03-BR-09), and shows the same reveal, winner overlay and pool-reset notice
  (CAP-05-BR-05, CAP-05-BR-07).

## Use Cases

### CAP-03-UC-01: Create a Session

**Triggering Persona:** P-01 Host

**Preconditions:**
- The site is reachable. No account or sign-in is needed.

**Primary Flow:**
1. Host opens the home page and chooses **Let's Get Started** (shown only to a browser that hosts no
   live session; see 2.alt.1).
2. System shows the create form: **Session name** (optional, empty) and **Keep entrants who
   disconnect** (switched on).
3. Host optionally types a name, optionally switches the setting off, and chooses **Create Session**.
4. System trims leading and trailing spaces from the name; an empty result means "no name".
5. System creates a live session with a new join link, records this browser as its host, and shows
   the host screen in this tab: the session name (if any), the QR code encoding the join link, the
   join link as text, and the entrant count (0).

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

**Emits:** `CAP-03-AE-01 RaffleSessionCreated` (Create) — sessionId, hasName, keepDisconnectedEntrants, replacedPreviousSession

**Postconditions:**
- One live session exists, hosted by this browser, accepting entrants through its join link.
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
   session's current name, QR code, join link, entrants and winners.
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
- The session no longer exists; its join link shows the ended message.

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

## UI Behavior & Display States

| View | Empty State | Loading State | Default Sort | Pagination | Key Interactions |
|------|-------------|---------------|--------------|------------|------------------|
| Home | Title "Pick-a-Name", the line "Easily enroll and select winners during your events!" and **Let's Get Started**. With a previous session ended: CAP-03-WARN-04 above the button | None (static) | n/a | None | **Let's Get Started**; when this browser hosts a live session, CAP-03-WARN-03 with **Return to my session** / **End it and start a new one** in place of **Let's Get Started** |
| Create session | Name empty; **Keep entrants who disconnect** on | **Create Session** shows it is working and can't be pressed twice | n/a | None | Inline length error (CAP-03-WARN-01) |
| Host screen | Session name (if any) above the QR code, join link, and "No one has joined yet. Scan the QR code to enter." with entrant count 0 | "Connecting…" until the live session is shown | Starfield: no order | None; all names (up to 500) appear in the starfield | **End session** (confirmed); **Show Winner**, the reveal, the winner overlay "🏆 <name> 🏆" and the pool-reset notice (CAP-05-WARN-01) are CAP-05's (CAP-05-UC-01, CAP-05-BR-05 to BR-07) and show identically in every host tab; layout as the current site: QR panel over an animated starfield of entrant names. Connection lost: CAP-03-WARN-05 over the page; when reconnecting gives up, CAP-03-WARN-05 with **Reload** |

## Data Entities

### RaffleSession

| Attribute | Type | Required | Constraints | Description |
|-----------|------|----------|-------------|-------------|
| sessionId | identifier | Yes | Unique among live sessions; not guessable from any other session's identifier or link | Identifies the session in its join link |
| name | text | No | 1 to CAP-03-CFG-03 (default 60) characters after trimming; absent when blank | Shown on the host screen and entrants' phones |
| keepDisconnectedEntrants | boolean | Yes | Default true; fixed at creation | Whether entrants stay in the drawing while their device is disconnected (applied by CAP-04) |
| joinLink | text | Yes | Derived from sessionId; the address the QR code encodes | Where entrants go to enter |
| hostBrowser | identifier | Yes | One browser; never shown to anyone | The browser allowed to act as host |
| hostAbsentSince | date-time | No | Set when the session is created (it starts with no host tab attached); cleared when a host tab attaches; set again when the last host tab detaches or disconnects | Drives expiry (CAP-03-BR-05) |
| state | enum | Yes | Live, Ended | Where the session is in its life |
| endReason | enum | No | HostEnded, Replaced, Expired, Restart; set on entering Ended | Why it ended |

**Concrete Example:**
> sessionId = "k7Qm2xVt9LpR", name = "Holiday Party 2026", keepDisconnectedEntrants = true,
> joinLink = "https://www.picka.name/join/k7Qm2xVt9LpR", hostAbsentSince = absent, state = Live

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

An Ended session is not kept: once ended, it and its entrants and wins are discarded, and its join
link behaves as an unknown link.

## Business Rules

| Rule ID | Rule Statement | Type | Enforcement Point |
|---------|----------------|------|-------------------|
| CAP-03-BR-01 | The session name is optional. The system MUST trim leading and trailing spaces; IF the result is empty THEN the session has no name; IF it is longer than CAP-03-CFG-03 (default 60) characters, counted as user-perceived characters (an emoji or an accented letter counts as one) after trimming, THEN the system MUST NOT create the session and MUST show CAP-03-WARN-01 | Validation | CAP-03-UC-01 step 4 |
| CAP-03-BR-02 | keepDisconnectedEntrants MUST default to on, MUST be chosen only when the session is created, and MUST NOT change while the session is live | Constraint | CAP-03-UC-01 step 2; no later use case offers a change |
| CAP-03-BR-03 | Only the browser that created a session MAY see its host screen or end it. Any other browser or device opening the session's link MUST get the entrant experience (CAP-04) | Authorization | CAP-03-UC-02 step 2, CAP-03-UC-03 step 1 |
| CAP-03-BR-04 | A browser MUST host at most one live session. IF it starts a new session while hosting one THEN the system MUST end the old one (endReason Replaced) before creating the new one, and only when the new one is created: choosing End it and start a new one ends nothing by itself (CAP-03-DEC-12) | Constraint | CAP-03-UC-01 2.alt.1.3 |
| CAP-03-BR-05 | IF no tab of the host browser has been connected to a live session (a tab showing that session's host screen) for CAP-03-CFG-01 without a break THEN the system MUST end the session (endReason Expired). Any host tab reconnecting before then MUST reset the timer. The timer measures elapsed time, so clock changes (daylight saving) do not affect it | Sequencing | CAP-03-UC-04, CAP-03-UC-02 step 3 |
| CAP-03-BR-06 | WHEN a session ends, for any reason, the system MUST discard its name, entrants and wins and MUST NOT keep any record of them, apart from the activity events of CAP-03-AE-02 and CAP-03-AE-03 | Constraint | CAP-03-UC-03 step 4, CAP-03-UC-04 step 1 |
| CAP-03-BR-07 | Each session's join link MUST be unique among live sessions and MUST NOT be guessable from another session's link; a link to an ended or unknown session MUST show CAP-03-WARN-04 instead of an entry form | Constraint | CAP-03-UC-01 step 5 |
| CAP-03-BR-08 | Ending a session from the host screen MUST require confirmation (CAP-03-WARN-02) | Validation | CAP-03-UC-03 step 2 |
| CAP-03-BR-09 | Every open tab of the host browser MUST show the same session state, and an entrant joining or leaving, a draw, or the session ending MUST appear in every host tab within 2 seconds | Constraint | CAP-03-UC-02, CAP-03-IF-03 |
| CAP-03-BR-10 | IF the service restarts or is redeployed THEN every live session ends (endReason Restart). Hosts and entrants MUST see CAP-03-WARN-04 when their page next reaches the service. No activity event is emitted for a restart | Constraint | Service start |
| CAP-03-BR-11 | A session MUST NOT accept more than CAP-03-CFG-02 entrants; CAP-04 enforces it when an entrant joins | Constraint | CAP-04 entry (via CAP-03-IF-01) |
| CAP-03-BR-12 | The host browser MUST NOT be entered as an entrant in its own session | Authorization | CAP-03-UC-02 1.alt.1 |

## Configuration Points

| Config ID | Name | Default Value | Valid Range | Configured By | Description |
|-----------|------|---------------|-------------|---------------|-------------|
| CAP-03-CFG-01 | Host absence limit | 30 minutes | 5–720 minutes | Deployment | How long a live session waits with no host tab connected before it ends |
| CAP-03-CFG-02 | Entrants per session | 500 | 10–2,000 | Deployment | Most entrants one session accepts |
| CAP-03-CFG-03 | Session name length | 60 characters | 20–200 | Deployment | Longest session name accepted, in user-perceived characters after trimming (CAP-03-BR-01); the input's own length limit is advisory only |

## Acceptance Criteria

| ID | Criterion |
|----|-----------|
| AC-03-01 | GIVEN a browser with no live session, WHEN the host creates a session named "Holiday Party 2026" with the setting left on, THEN the host screen shows "Holiday Party 2026", a QR code that opens the join link, the join link as text, "No one has joined yet. Scan the QR code to enter." and the session's keepDisconnectedEntrants is on |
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

## Current vs. New Behavior

| Aspect | Current Behavior | New Behavior | Migration Notes |
|--------|------------------|--------------|-----------------|
| Host refresh | Refreshing the host page lost the session | The same browser returns to its live session | None: nothing is carried over from the old site |
| Session end | A session ended only when every participant had disconnected | Ends by End session, by starting another, after 30 minutes with no host, or on restart | None |
| Session name | Shown only on entrants' phones, no length limit | Shown on the host screen too; up to 60 characters | None |
| Disconnected entrants | Always removed | Kept by default; host chooses at creation (applied by CAP-04) | None |
| Several sessions per browser | Each tab could create its own | One live session per host browser | None |
| Analytics | Every page loaded Google Analytics (gtag.js) | No third-party analytics; usage is read from the app's own activity events (CAP-03-DEC-13) | None |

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

## Warnings & Notifications

| Warning/Notification ID | Trigger Condition | Severity | Message | Target Persona | Action |
|-------------------------|-------------------|----------|---------|----------------|--------|
| CAP-03-WARN-01 | Session name over CAP-03-CFG-03 (default 60) characters | Error | "Session names can be up to 60 characters." (the number is the configured CAP-03-CFG-03 value) | P-01 Host | Shorten the name |
| CAP-03-WARN-02 | Host chooses End session | Warning | "End this session? Everyone who entered will be removed and the winners cleared. This can't be undone." Buttons: **End session** / **Cancel** | P-01 Host | Confirm or cancel |
| CAP-03-WARN-03 | A browser hosting a live session opens the home page, or chooses Create Session while it hosts one (CAP-03-UC-01 5.alt.1) | Info | "You already have a session running." When the session has a name: "You already have a session running: <session name>." Buttons: **Return to my session** / **End it and start a new one** | P-01 Host | Return or replace |
| CAP-03-WARN-04 | A page reaches an ended or unknown session | Info | "This session has ended." | P-01 Host, P-02 Entrant | Host: start a new session; entrant: none |
| CAP-03-WARN-05 | The service can't be reached for a host action | Error | "Can't reach Pick-a-Name right now. Check your connection and try again." | P-01 Host | Retry; once reconnecting has given up, a **Reload** button reloads the page, which shows the host screen again, or CAP-03-WARN-04 if the session ended |

## Open Questions

| ID | Question | Raised | Blocks | Status |
|----|----------|--------|--------|--------|
| CAP-03-OQ-01 | How long does a session live with no host connected before it ends? | 2026-12-21, discovery | CAP-03 spec | Answered 2026-12-21 — CAP-03-DEC-03 |
| CAP-03-OQ-02 | Largest session size to support (was overview OQ-01)? | 2026-12-21, discovery | CAP-03, CAP-04, CAP-05 specs | Answered 2026-12-21 — CAP-03-DEC-06 |
