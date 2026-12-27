# CAP-06: Manage Entrants

| Field | Value |
|-------|-------|
| Status | ◐ Partial — implemented except CAP-07's amendment (the panel in each look) |
| Last Updated | 2026-12-24 |
| Implementation Plan | [manage-entrants-implementation.md](../plans/manage-entrants-implementation.md) |

[← Back to Overview](00-specification-overview.md)

## Description

Lets the host take a specific person out of the drawing: a joke name, someone who left, a winner who
isn't in the room. The host opens the **Manage people** panel on the host screen, finds the person,
and chooses whether they may enter again or are blocked for the rest of the session. A block can be
lifted from the same panel.

## Personas Involved

- **P-01 Host:** Initiator — finds, removes, blocks and unblocks people
- **P-02 Entrant:** Recipient — sees on their phone that the host removed them, and whether they can enter again

## Dependencies

- **Depends on:** CAP-03 (Host a Raffle Session — the host screen and who the host is); CAP-04 (Enter a Raffle — the entrants, and entering again); CAP-05 (Draw Winners — a removed person's wins)
- **Required by:** None

## Information Flows

**CAP-06-IF-01: Entrant removed by the host**
- **Direction:** Outbound to CAP-03, CAP-04 and CAP-05
- **Trigger:** The host removes an entrant (CAP-06-UC-01).
- **Data Passed:** Entrant (entrantId, sessionId), whether the device is blocked
- **Expected Behavior:** CAP-03 updates the count and names on every host tab. CAP-04 shows the
  person's phone CAP-06-WARN-02 or CAP-06-WARN-03. CAP-05 discards their wins (CAP-05-BR-11).

**CAP-06-IF-02: Device unblocked**
- **Direction:** Outbound to CAP-04
- **Trigger:** The host unblocks a device (CAP-06-UC-02).
- **Data Passed:** BlockedDevice (sessionId, deviceEntryKey)
- **Expected Behavior:** CAP-04 offers that device the entry form again.

**CAP-06-IF-03: Entrants and wins to list**
- **Direction:** Inbound from CAP-04 and CAP-05
- **Trigger:** An entrant enters or is removed; a reveal starts or lands.
- **Data Passed:** Entrant (entrantId, name), Win (entrantId, revealLandsAt), drawState
- **Expected Behavior:** The open **Manage people** panel updates (CAP-06-BR-02).

**CAP-03-IF-02** (session ended) also reaches this capability: the session's blocks are discarded.

## Use Cases

### CAP-06-UC-01: Remove a Person

**Triggering Persona:** P-01 Host

**Preconditions:**
- This browser hosts a live session and shows its host screen, in either view.

**Primary Flow:**
1. Host chooses **Manage people**. Until then the panel is hidden and only the button shows (CAP-06-BR-11).
2. System expands the panel in this tab only: every current entrant's name in alphabetical order, a
   search box, and a **Remove** button beside each name. "Winner" shows beside anyone who has won.
3. Host optionally types in the search box, and the list narrows to matching names (CAP-06-CALC-01).
4. Host chooses **Remove** beside a name.
5. System asks CAP-06-WARN-01, with **Remove**, **Remove and block** and **Cancel**.
6. Host chooses **Remove**.
7. System removes that entrant: the name and the place are free, and their wins are discarded
   (CAP-05-BR-11).
8. System updates the count, the names and the panel on every host tab within 2 seconds. The panel
   stays open with the search text kept.
9. The person's phone shows CAP-06-WARN-02 above an empty entry form within 2 seconds, or when it
   next connects. They may enter again as a new entrant (CAP-04-UC-01 step 3).

**Alternative Flows:**
- **2.alt.1 No one has entered:**
  - 2.alt.1.1 The panel says "No one has joined yet."
- **3.alt.1 No name matches the search:**
  - 3.alt.1.1 The panel says "No one by that name."
- **6.alt.1 Host chooses Remove and block:**
  - 6.alt.1.1 System does steps 7 and 8, blocks the device for the rest of the session, and adds the
    name to the panel's **Blocked** list.
  - 6.alt.1.2 The person's phone shows CAP-06-WARN-03 and no entry form within 2 seconds, or when it
    next connects.
- **6.alt.2 Host chooses Cancel:**
  - 6.alt.2.1 Nothing changes; the panel stays open.
- **4.alt.1 A reveal is playing:**
  - 4.alt.1.1 **Remove** can't be chosen until the reveal lands (CAP-06-BR-05).

**Exception Flows:**
- **6.exc.1 The person is already gone (removed in another host tab, or after a disconnect):**
  - 6.exc.1.1 System changes nothing, blocks no one, closes the box, and shows CAP-06-WARN-04 in
    the panel until the host's next action there or the panel collapses. If
    someone has since entered under the same name, that new entry is untouched.
- **6.exc.2 A reveal started while the box was open:**
  - 6.exc.2.1 System changes nothing; the box's **Remove** and **Remove and block** can't be chosen
    until the reveal lands. **Cancel** still works.
- **6.exc.3 The service can't be reached:**
  - 6.exc.3.1 System shows CAP-03-WARN-05 and removes no one; the host retries once reconnected.
- **6.exc.4 The session has ended:**
  - 6.exc.4.1 The host tab goes to the home page, as when any session ends (CAP-03-UC-03 step 6).

**Emits:** `CAP-06-AE-01 EntrantRemovedByHost` (Delete) — sessionId, entrantCount (after the removal), blocked, hadWon

**Postconditions:**
- The person is not in the session, the count, the names or the drawing, and holds no win.
- If blocked, their device can't enter this session until the host unblocks it.

### CAP-06-UC-02: Unblock a Person

**Triggering Persona:** P-01 Host

**Preconditions:**
- This browser hosts a live session in which at least one device is blocked.

**Primary Flow:**
1. Host opens **Manage people**, which shows the **Blocked** list: the name each blocked person had,
   most recently blocked first, with **Unblock** beside each.
2. Host chooses **Unblock** beside a name. There is no confirmation.
3. System lifts the block and takes the name off the **Blocked** list on every host tab within 2 seconds.
4. The person's phone shows an empty entry form with no message within 2 seconds, or when it next
   connects. They enter again as a new entrant with no wins (CAP-04-UC-01 step 3).

**Alternative Flows:**
- **1.alt.1 No one is blocked:**
  - 1.alt.1.1 The panel shows no **Blocked** list.
- **2.alt.1 Another host tab already unblocked them:**
  - 2.alt.1.1 Nothing more changes; the name leaves the list.

**Exception Flows:**
- **2.exc.1 The service can't be reached:**
  - 2.exc.1.1 System shows CAP-03-WARN-05 and the block stays.

**Emits:** None (CAP-06-DEC-11).

**Postconditions:**
- The device may enter the session again. The old entry and its wins are not restored.

## UI Behavior & Display States

| View | Empty State | Loading State | Default Sort | Pagination | Key Interactions |
|------|-------------|---------------|--------------|------------|------------------|
| **Manage people** panel (over the host screen, both views, only in the tab that opened it) | "No one has joined yet."; for a search with no match, "No one by that name."; no **Blocked** list when no one is blocked | None: opens with the names the tab already has | People: alphabetical, ignoring case. **Blocked**: most recently blocked first | None: scrolls, at most CAP-03-CFG-02 names | Hidden by default; **Manage people** expands it and choosing it again collapses it. Search box; **Remove** beside each name; "Winner" beside anyone whose win has landed; **Unblock** beside each blocked name; A **Close** button in the panel and Escape also collapse it, and so does **Show Winner** in the same tab. Search clears when it collapses. Opening puts the keyboard focus in the search box; closing the remove box returns it to the panel; collapsing returns it to **Manage people**, except after **Show Winner** |
| Remove box (over the panel) | n/a | The buttons can't be pressed twice | n/a | None | CAP-06-WARN-01 with **Remove**, **Remove and block**, **Cancel**; Escape cancels |
| Entrant's phone (CAP-04) | n/a | As CAP-04 | n/a | None | Removed: CAP-06-WARN-02 above the entry form with an empty name field. Blocked: CAP-06-WARN-03 and no form |

## Calculation Logic

**CAP-06-CALC-01: Matching a search.**
- Compare the search text and each name the way CAP-04-CALC-01 step 6 compares names (letter case,
  accents typed either way and invisible characters make no difference). A name matches when it
  contains the search text anywhere. An empty search matches everyone.
- Worked example: with Ana Ruiz, Ben and Joana entered, "ANA" lists Ana Ruiz and Joana.

## Data Entities

### BlockedDevice

| Attribute | Type | Required | Constraints | Description |
|-----------|------|----------|-------------|-------------|
| blockId | identifier | Yes | Unique within the session; system-generated; never shown | Identifies the block to the panel |
| sessionId | identifier | Yes | A live RaffleSession (CAP-03) | The only session the block applies to |
| deviceEntryKey | identifier | Yes | At most one block per device per session; never shown to anyone, the host included (NF-SEC-06) | The device that can't enter |
| name | text | Yes | The entrant's name when blocked; need not be unique | What the **Blocked** list shows |
| blockedAt | date-time | Yes | System-set | Orders the **Blocked** list |

**Concrete Example:**
> blockId = "b-0003", sessionId = "k7Qm2xVt9LpR", name = "Seymour Butts", blockedAt = 2026-12-24T19:20:41Z

**Relationships:**
- BlockedDevice belongs-to RaffleSession (owned by CAP-03)
- Discarded when unblocked or when the session ends (CAP-03-BR-06). It has no status.

### Entrant (owned by CAP-04)

This capability adds the host as a cause of the Removed state, from Connected or Disconnected.

## Business Rules

| Rule ID | Rule Statement | Type | Enforcement Point |
|---------|----------------|------|-------------------|
| CAP-06-BR-01 | Only the session's host browser MAY open the panel, remove, block or unblock (CAP-03-BR-03). A request from any other browser MUST change nothing | Authorization | CAP-06-UC-01 steps 1 and 6; CAP-06-UC-02 step 2 |
| CAP-06-BR-02 | The panel MUST list every current entrant, connected or disconnected, and every blocked name, and MUST follow entries, removals, blocks, unblocks and landed wins within 2 seconds. It MUST open only in the tab where the host chose **Manage people**. It MUST NOT mark a winner before the reveal lands (CAP-05-BR-07) | Constraint | CAP-06-UC-01 steps 2 and 8 |
| CAP-06-BR-03 | Removing MUST require a choice in CAP-06-WARN-01. The choice MUST apply to the exact entry the host picked, never to a later entry with the same name; IF that entry is gone THEN the system MUST change nothing and show CAP-06-WARN-04 | Validation | CAP-06-UC-01 steps 5 and 6 |
| CAP-06-BR-04 | WHEN the host removes an entrant THEN the system MUST free the name and the place, discard their wins with the results of CAP-05-BR-11, and update every host tab within 2 seconds. This applies whether or not the session keeps disconnected entrants | Constraint | CAP-06-UC-01 step 7 |
| CAP-06-BR-05 | WHILE a reveal is playing the system MUST NOT remove or block anyone. Unblocking MAY happen at any time | Sequencing | CAP-06-UC-01 steps 4 and 6 |
| CAP-06-BR-06 | A person removed without a block MUST be shown CAP-06-WARN-02 with the entry form, the name field empty, and MAY enter again under the usual rules (CAP-04-BR-01, 02, 04) as a new entrant with no wins | Constraint | CAP-06-UC-01 step 9 |
| CAP-06-BR-07 | WHILE a device is blocked, every way into the session (join link, QR code, join code, an entry form already open) MUST show CAP-06-WARN-03 with no entry form, and an entry sent from it MUST be refused. The block MUST NOT affect other sessions, other devices, or anyone else's use of the name | Authorization | CAP-06-UC-01 6.alt.1; before an Entrant is created (CAP-04-UC-01 step 4) |
| CAP-06-BR-08 | WHEN the host unblocks a device THEN it MUST be offered the plain entry form again: no message, an empty name field. Entering then is a re-entry (CAP-04-AE-01). IF the session ends while a blocked device has it open THEN the device MUST show CAP-03-WARN-04 in place of CAP-06-WARN-03. Blocks MUST be discarded when the session ends | Constraint | CAP-06-UC-02 step 3 |
| CAP-06-BR-09 | IF the service can't be reached when the host removes, blocks or unblocks THEN nothing MUST change and the system MUST show CAP-03-WARN-05 | Validation | CAP-06-UC-01 6.exc.3; CAP-06-UC-02 2.exc.1 |
| CAP-06-BR-10 | Names in the panel and the box MUST be displayed as text, never interpreted as markup (NF-SEC-10) | Constraint | CAP-06-UC-01 steps 2 and 5; CAP-06-UC-02 step 1 |
| CAP-06-BR-11 | The panel MUST be hidden whenever a host tab opens, refreshes or switches view, showing only the **Manage people** button and no names from the panel. Choosing the button MUST expand the panel, and choosing it again, **Close** in the panel, or Escape MUST collapse it. **Close** MUST be in view whenever the panel is open. WHEN the host chooses **Show Winner** THEN the panel MUST collapse in that tab; a panel open in another host tab stays open. Expanding or collapsing MUST NOT move or resize the QR code; on a screen too narrow to fit the panel beside it, the panel MAY cover it while open. The panel shows in the session's look (CAP-07-BR-03) | Constraint | CAP-06-UC-01 steps 1 and 2 |

## Configuration Points

None. The limits here (2 seconds, the 500-entrant list) are set by CAP-03.

## Acceptance Criteria

| ID | Criterion |
|----|-----------|
| AC-06-01 | GIVEN Cy, ana and Ben are entered, WHEN the host chooses Manage people in either view, THEN the panel lists ana, Ben, Cy in that order, each with Remove, and other host tabs show no panel |
| AC-06-02 | GIVEN no one has entered, WHEN the host opens the panel, THEN it says "No one has joined yet." and shows no Blocked list |
| AC-06-03 | GIVEN Ana Ruiz, Ben and Joana are entered, WHEN the host searches "ANA", THEN only Ana Ruiz and Joana are listed; WHEN the host searches "zed", THEN the panel says "No one by that name." |
| AC-06-04 | GIVEN the panel is open, WHEN Dee enters, THEN Dee appears in it within 2 seconds |
| AC-06-05 | GIVEN Sam and Ana are entered, WHEN the host chooses Remove beside Sam, THEN CAP-06-WARN-01 names Sam and both are still entered; WHEN the host chooses Cancel, THEN nothing has changed |
| AC-06-06 | GIVEN Sam and Ana are entered in a session that keeps disconnected entrants, WHEN the host removes Sam, THEN within 2 seconds every host tab shows a count of 1 and no Sam, and the panel is still open with its search text |
| AC-06-07 | GIVEN Sam's phone shows the entered view, WHEN the host removes Sam without a block, THEN within 2 seconds the phone shows CAP-06-WARN-02 above an entry form with an empty name field; WHEN Sam enters again as Sam, THEN the entry is accepted as a new entrant |
| AC-06-08 | GIVEN Sam's phone is disconnected, WHEN the host removes Sam and the phone then opens the session, THEN it shows CAP-06-WARN-02, not CAP-04-WARN-05 |
| AC-06-09 | GIVEN Sam is entered, WHEN the host chooses Remove and block, THEN within 2 seconds Sam's phone shows CAP-06-WARN-03 with no entry form, and Sam is on the Blocked list |
| AC-06-10 | GIVEN Sam's device is blocked, WHEN it opens the join link, types the join code, or sends an entry from a form in another tab, THEN each shows CAP-06-WARN-03 and no entrant is made |
| AC-06-11 | GIVEN Sam's device is blocked, WHEN another phone enters as Sam, THEN it is accepted; and WHEN Sam's device opens a different session, THEN it gets the entry form |
| AC-06-12 | GIVEN Sam then Ben were blocked, WHEN the host opens the panel, THEN Blocked lists Ben, then Sam; WHEN the host chooses Unblock beside Sam, THEN within 2 seconds Sam is off the list on every host tab and Sam's phone shows an empty entry form with no message |
| AC-06-13 | GIVEN Sam won and was then blocked and unblocked, WHEN Sam enters again, THEN the phone shows no win and Sam can be drawn in the current round |
| AC-06-14 | GIVEN Sam's winner overlay is showing, WHEN the host removes Sam, THEN CAP-06-WARN-01 included its line about the win, within 2 seconds every host tab clears the overlay and highlight, and no one is drawn until the host chooses Show Winner |
| AC-06-15 | GIVEN Ana won earlier and Ben's overlay is showing, WHEN the host removes Ana, THEN Ben's overlay stays and Ana has no win |
| AC-06-16 | GIVEN Ana (won) and Ben (not won) are entered, WHEN the host removes Ben, THEN CAP-05-WARN-01 shows within 2 seconds; WHEN the host then removes Ana, THEN the notice clears and Show Winner is disabled |
| AC-06-17 | GIVEN a reveal is playing for Sam, THEN no Remove button can be chosen, no name is newly marked Winner, and a removal request changes nothing; WHEN the reveal lands, THEN Sam is marked Winner and can be removed |
| AC-06-18 | GIVEN the remove box is open for Sam, WHEN a reveal starts from another host tab, THEN Remove and Remove and block can't be chosen until it lands, and Cancel works |
| AC-06-19 | GIVEN the remove box is open for Sam, WHEN Sam is removed in another tab, a different phone enters as Sam, and the host then chooses Remove and block, THEN CAP-06-WARN-04 shows, the new Sam stays entered and no device is blocked |
| AC-06-20 | GIVEN a browser that isn't the host, WHEN it asks to remove, block or unblock someone, THEN nothing changes |
| AC-06-21 | GIVEN the host's connection is down, WHEN they choose Remove, Remove and block or Unblock, THEN CAP-03-WARN-05 shows and nothing changes |
| AC-06-22 | GIVEN an entrant named "<b>Sam</b>", WHEN the host opens the panel, the box and the Blocked list, THEN each shows those exact characters |
| AC-06-23 | GIVEN 3 entrants, WHEN the host removes one who has won, with a block, THEN exactly one CAP-06-AE-01 is recorded with sessionId, entrantCount 2, blocked true, hadWon true and no name; a cancel, a refused removal and an unblock record none |
| AC-06-24 | GIVEN a full session, WHEN the host removes one entrant, THEN one new entry is accepted and the next is refused with CAP-04-WARN-04 |
| AC-06-25 | GIVEN the panel is open and two host tabs both show Sam on the Blocked list, WHEN both choose Unblock, THEN Sam is unblocked once and neither shows an error |
| AC-06-26 | GIVEN the panel or the box is open, WHEN the session ends, THEN every host tab goes to the home page and the session's blocks are gone |
| AC-06-27 | GIVEN people have entered, WHEN a host tab opens, refreshes or switches view, THEN Manage people shows and the panel does not; WHEN the host chooses Manage people, THEN the panel expands and the QR code keeps its size and place; WHEN the host chooses it again, THEN the panel is hidden, and reopening it shows an empty search box |
| AC-06-28 | GIVEN the panel is open on a 375-pixel-wide screen, WHEN the host taps Close, THEN the panel is hidden and Manage people can be chosen; and on any screen, wherever the keyboard focus is, Escape closes the remove box first, then the panel |
| AC-06-29 | GIVEN the panel is open in two host tabs in the standard view, WHEN the host chooses Show Winner in one, THEN the panel collapses in that tab and stays open in the other |
| AC-06-30 | GIVEN a blocked phone that opened the join link and shows CAP-06-WARN-03, WHEN the session ends, THEN it shows CAP-03-WARN-04 within 2 seconds |

## Traceability

**Business Rule → Acceptance Criteria:**

| Rule ID | Acceptance Criteria |
|---------|---------------------|
| CAP-06-BR-01 | AC-06-20 |
| CAP-06-BR-02 | AC-06-01, AC-06-04, AC-06-12, AC-06-17 |
| CAP-06-BR-03 | AC-06-05, AC-06-19 |
| CAP-06-BR-04 | AC-06-06, AC-06-14, AC-06-15, AC-06-16, AC-06-24 |
| CAP-06-BR-05 | AC-06-17, AC-06-18 |
| CAP-06-BR-06 | AC-06-07, AC-06-08 |
| CAP-06-BR-07 | AC-06-09, AC-06-10, AC-06-11 |
| CAP-06-BR-08 | AC-06-12, AC-06-13, AC-06-26, AC-06-30 |
| CAP-06-BR-09 | AC-06-21 |
| CAP-06-BR-10 | AC-06-22 |
| CAP-06-BR-11 | AC-06-27, AC-06-28, AC-06-29 |

**Use Case Flow → Acceptance Criteria:**

| Use Case | Flow | Acceptance Criteria |
|----------|------|---------------------|
| CAP-06-UC-01 | Primary Flow | AC-06-01, AC-06-27, AC-06-03, AC-06-05 to AC-06-08, AC-06-23 |
| CAP-06-UC-01 | 2.alt.1 | AC-06-02 |
| CAP-06-UC-01 | 3.alt.1 | AC-06-03 |
| CAP-06-UC-01 | 4.alt.1 | AC-06-17 |
| CAP-06-UC-01 | 6.alt.1 | AC-06-09 |
| CAP-06-UC-01 | 6.alt.2 | AC-06-05 |
| CAP-06-UC-01 | 6.exc.1 | AC-06-19 |
| CAP-06-UC-01 | 6.exc.2 | AC-06-18 |
| CAP-06-UC-01 | 6.exc.3 | AC-06-21 |
| CAP-06-UC-01 | 6.exc.4 | AC-06-26 |
| CAP-06-UC-02 | Primary Flow | AC-06-12, AC-06-13 |
| CAP-06-UC-02 | 1.alt.1 | AC-06-02 |
| CAP-06-UC-02 | 2.alt.1 | AC-06-25 |
| CAP-06-UC-02 | 2.exc.1 | AC-06-21 |

## Current vs. New Behavior

| Aspect | Current Behavior | New Behavior | Migration Notes |
|--------|------------------|--------------|-----------------|
| Taking someone out | Only by the 2-minute disconnect rule, in a session that doesn't keep disconnected entrants | The host can remove anyone, in any session | None |
| Coming back | A removed phone can always enter again | As before, unless the host blocked it | None |

## Amendments to Other Capabilities

| Capability | Change |
|------------|--------|
| CAP-03 Host a Raffle Session | Both views of the host screen have **Manage people** (UI table, CAP-03-BR-14); CAP-03-IF-03 also comes from CAP-06 |
| CAP-04 Enter a Raffle | CAP-04-UC-01 1.alt.4 and 1.alt.5; CAP-04-BR-07 and CAP-04-WARN-05 cover the disconnect removal only; Removed can follow Connected; CAP-04-DEC-15 superseded |
| CAP-05 Draw Winners | CAP-05-BR-11 and CAP-05-UC-03 also apply when the host removes someone |

## Key Decisions

| Decision ID | Decision | Rationale | Alternatives Considered |
|-------------|----------|-----------|-------------------------|
| CAP-06-DEC-01 | The host chooses each time: **Remove** (may enter again) or **Remove and block** (stakeholder, 2026-12-24) | Covers a joke name, a mistake and a pest | Always allow re-entry; always block |
| CAP-06-DEC-02 | A **Blocked** list with **Unblock**, until the session ends (stakeholder, 2026-12-24) | A mistaken block can be fixed whenever it's noticed | Undo for a few seconds; no undo |
| CAP-06-DEC-03 | People are found in a **Manage people** panel with an alphabetical list and a search box; names elsewhere on the host screen can't be clicked (stakeholder, 2026-12-24) | Starfield names move and overlap, and the enlarged QR view leaves off names that don't fit | Clicking names where they show; both |
| CAP-06-DEC-04 | Removing a winner clears their win, with no automatic redraw (stakeholder, 2026-12-24) | The same rule as a disconnected winner (CAP-05-DEC-08); also the way to pass over a winner who isn't there | Keep the win until the next draw; winners can't be removed |
| CAP-06-DEC-05 | One box is both the choice and the confirmation, one person at a time (stakeholder, 2026-12-24) | A stray click removes no one | One click with no confirmation; selecting several people |
| CAP-06-DEC-06 | The phone says the host did it (stakeholder, 2026-12-24) | Clear, and they know whom to ask | Neutral wording |
| CAP-06-DEC-07 | No removing while a reveal plays. Default chosen during spec writing | Removing the chosen winner would give the result away and stop the reveal; it's a 3-second wait | Allow it, as a disconnect removal does |
| CAP-06-DEC-08 | The name field is empty after a host removal, unlike after a disconnect. Default chosen during spec writing | The name is often why they were removed | Fill in the previous name |
| CAP-06-DEC-09 | The panel opens only in the tab that asked for it. Default chosen during spec writing | A host with a second tab can manage people without the room watching | Mirror it in every host tab |
| CAP-06-DEC-10 | A block holds one browser. A private window, another browser or cleared site data gets around it. Accepted as a known limit, like CAP-04-DEC-11. Default chosen during spec writing | There are no accounts; blocking by network would block the whole venue's Wi-Fi | Block by internet connection; block the name |
| CAP-06-DEC-11 | One activity event, on a successful removal, with no name; unblocking records none. Default chosen during spec writing | Shows whether the feature is used without holding attendees' names | No events; an event for each action |
| CAP-06-DEC-12 | Still out: connection status in the list, locking entries, voiding a win while keeping the person. The panel does mark winners. Default chosen during spec writing | Not asked for; removal is the request | Building the rest of the candidate list |
| CAP-06-DEC-13 | The panel is hidden by default and expands to show the participants (stakeholder, 2026-12-24) | The room watches this screen; the list shows only when the host needs it | A list that is always showing |
| CAP-06-DEC-14 | **Show Winner** hides the panel in that tab (stakeholder, 2026-12-24, review round 1) | The panel sits where the reveal and the winner show, and the room must see both | A narrow panel beside a smaller winner display; no drawing while the panel is open |

## Warnings & Notifications

| Warning/Notification ID | Trigger Condition | Severity | Message | Target Persona | Action |
|-------------------------|-------------------|----------|---------|----------------|--------|
| CAP-06-WARN-01 | Host chooses **Remove** beside a name | Warning | "Remove <name>?" then "Remove lets them join again. Remove and block keeps their phone out until this session ends or you unblock them." If they have a landed win, also "Their win will be cleared." Buttons: **Remove** / **Remove and block** / **Cancel** | P-01 Host | Choose |
| CAP-06-WARN-02 | A device whose entry the host removed, not blocked, has the session open or opens it (CAP-06-BR-06) | Info | "The host removed you from this drawing. Enter your name to join again." | P-02 Entrant | Enter again |
| CAP-06-WARN-03 | A blocked device has the session open, opens it or tries to enter (CAP-06-BR-07) | Info | "The host removed you from this drawing, and you can't join again." | P-02 Entrant | Ask the host |
| CAP-06-WARN-04 | The person picked is already gone (CAP-06-BR-03) | Info | "<name> has already left the drawing." | P-01 Host | None needed |

## Open Questions

None.
