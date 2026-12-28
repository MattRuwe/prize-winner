# Specification Overview

The format of this file and of every capability spec is defined in
[`../process/requirements-gathering.md`](../process/requirements-gathering.md). Product discovery
fills in the sections marked `[NOT YET SPECIFIED]`.

## Document Information

| Field | Value |
|-------|-------|
| Version | 1.12.0 |
| Last Updated | 2026-12-27 |
| Status | In Progress: CAP-03 to CAP-07 implemented and live, Warp speed (CAP-07-BR-16) being built |

---

## Product Context

| Field | Description |
|-------|-------------|
| **Product Name** | Pick-a-Name |
| **Purpose Statement** | Lets someone running an in-person event hold a live prize drawing: attendees enter by scanning a QR code or typing a short code, then typing their name, and the host draws winners on a shared screen. It replaces paper tickets and hand-drawn names. |
| **System Boundaries** | **In scope:** creating a live raffle session, entering it from a phone, drawing winners on a shared screen, and the host's control of entrants. **Out of scope:** user accounts and sign-in, anything kept after a session ends, payments, scheduled or online-only (non-live) drawings. |
| **Key Assumptions** | Entrants are physically present and join from their own phone. The host runs the session from one browser, usually shown on a projector or large display. A session holds at most 500 entrants (CAP-03-DEC-06), so every name can appear on the drawing screen. A restart or redeploy of the service ends every live session (CAP-03-DEC-09). |
| **Known Constraints** | **No user accounts:** the host is identified only as the browser that created the session. **No persistent data.** Everything the system holds lives only as long as a live session; nothing is kept after it ends (stakeholder decision, 2026-12-21). **Running cost must stay minimal:** no paid data store. |

---

## Scope Exclusions

| Excluded Item | Reason | Disposition |
|---------------|--------|-------------|
| User accounts, sign-in, roles and permissions (template CAP-01, CAP-02) | Need a stored user directory; the product keeps no persistent data and the host is the creating browser (2026-12-21) | Permanently excluded |
| Keeping sessions, entrants or winners after a session ends (history, reports) | Everything is ephemeral; avoids the cost of a data store (2026-12-21) | Permanently excluded |
| Payments, paid tiers, advertising | Free public site (2026-12-21) | Permanently excluded |
| Named prizes per draw | Draws stay one winner per press, as today (2026-12-21) | Deferred |
| Showing a running winners list, or telling every entrant who won | Screens stay as today (2026-12-21) | Deferred |
| Entrants withdrawing from a drawing or changing their name | Keeps the phone screen as simple as today; a winner's name can't change mid-draw (CAP-04-DEC-07, 2026-12-21) | Permanently excluded |
| Filtering offensive words out of entrant names | Small in-person events; a filter blocks real names and is easy to dodge (CAP-04-DEC-03, 2026-12-21) | Permanently excluded |

---

## Personas

### P-01 Host

| Attribute | Description |
|-----------|-------------|
| **ID** | P-01 |
| **Role Name** | Runs a prize drawing at an in-person event, from the browser that created the session |
| **Goals** | Start a session quickly; get attendees entered; draw winners in front of the room; recover the session if the page refreshes |
| **Constraints** | No account; controls only the session(s) created from their own browser |
| **Frequency of Use** | Occasional (per event) |
| **Relationship to Other Personas** | Invites P-02 Entrants by showing the QR code and join code; draws winners from them |

### P-02 Entrant

| Attribute | Description |
|-----------|-------------|
| **ID** | P-02 |
| **Role Name** | An event attendee who enters the drawing from their own phone |
| **Goals** | Enter with their name in seconds; find out whether they won |
| **Constraints** | One entry per device per session, under a name not already taken in that session; no account |
| **Frequency of Use** | Once per event |
| **Relationship to Other Personas** | Joins a P-01 Host's session |

P-01 and P-02 keep the IDs of the template's Administrator and Member personas, which the shelved
CAP-01 and CAP-02 referred to.

---

## Capabilities Overview

| ID | Capability | Priority | Status | Dependencies | Spec |
|----|-----------|----------|--------|--------------|------|
| CAP-01 | User Identity & Authentication | — | ⊘ Shelved | None | [spec](01-cap-user-identity-authentication.md) — template foundation; no accounts in this product. Its code is still present and is removed by the first plan |
| CAP-02 | Permission-Based Authorization | — | ⊘ Shelved | CAP-01 | [spec](02-cap-permission-based-authorization.md) — as CAP-01 |
| CAP-03 | Host a Raffle Session | Must Have | ✓ Implemented | None | [spec](03-cap-host-raffle-session.md) — amended by CAP-07 (2026-12-26); 6-digit join code and **Copy link** added 2026-12-24; enlarged QR view added 2026-12-22 (sessions start with a big QR code and a name list; the host shrinks it to draw); amended by CAP-05 (2026-12-21): host screen carries Show Winner, the reveal, the winner overlay and the pool-reset notice; by CAP-04 and CAP-05 (2026-12-22): CAP-03-IF-03 trigger, CAP-03-BR-11 traceability, AE-02/AE-03 winCount counts landed wins |
| CAP-04 | Enter a Raffle | Must Have | ✓ Implemented | CAP-03 | [spec](04-cap-enter-raffle.md) — amended by CAP-07 (2026-12-26); joining by typed code on the home page (CAP-04-UC-04) added 2026-12-24; amended by CAP-03 (2026-12-22): BR-11, BR-12 and AC-04-29 name the enlarged QR view's name list; join by QR/link with a name of 1–30 characters, unique in the session ignoring case; one entry per device, returned to on reconnect; disconnected entrants stay (default) or are removed after 2 minutes offline; no withdraw or rename |
| CAP-05 | Draw Winners | Must Have | ✓ Implemented | CAP-03, CAP-04 | [spec](05-cap-draw-winners.md) — amended by CAP-07 (2026-12-26); amended by CAP-06 (2026-12-24): BR-11 and UC-03 cover a host removal; amended by CAP-03 (2026-12-22): Show Winner, the overlay and the pool-reset notice show only in the standard view (BR-05, BR-07, UC-01); one winner per draw, uniformly at random; previous winners skipped until everyone has won, then the pool resets with a notice first; 3-second suspense reveal, then the winner overlay; winners' phones keep "You are the winner!" |
| CAP-06 | Manage Entrants | Could Have | ✓ Implemented | CAP-03, CAP-04, CAP-05 | [spec](06-cap-manage-entrants.md) — amended by CAP-07 (2026-12-26); implemented 2026-12-24: a **Manage people** panel where the host finds a person and removes them, with or without a block for the session, and can unblock. Locking entries, connection status and voiding a win are out (CAP-06-DEC-12) |
| CAP-07 | Session Looks | Should Have | Partial | CAP-03, CAP-04, CAP-05, CAP-06 | [spec](07-cap-session-looks.md) — the host picks how the session looks when starting it; ten year-round looks, one for each season and two for holidays; phones follow; the home page shows the holiday look in season, or the season's |

New capabilities take the next unused number. A number is never reused, even when a capability is
dropped.

---

## Capability Dependencies

- CAP-01 (no dependencies; shelved)
- CAP-02 → CAP-01 (shelved)
- CAP-03 (no dependencies)
- CAP-04 → CAP-03
- CAP-05 → CAP-03, CAP-04
- CAP-06 → CAP-03, CAP-04, CAP-05
- CAP-07 → CAP-03, CAP-04, CAP-05, CAP-06

---

## Logical Information Model

| Entity | Owning Capability | Shared With | Description |
|--------|-------------------|-------------|-------------|
| RaffleSession | CAP-03 | CAP-04, CAP-05, CAP-06 | A live drawing: optional name, the keep-disconnected setting, its join link, its 6-digit joinCode, the host browser that controls it, qrEnlarged (which view every host tab shows) and look (CAP-07). Exists only while live |
| Entrant | CAP-04 | CAP-03, CAP-05, CAP-06 | A name entered into one session from one device: entrantId, name (1–30 characters, unique in the session ignoring case), deviceEntryKey (lets only that device return to the entry), state (Connected, Disconnected, Removed), disconnectedSince, joinedAt. Removed entrants are discarded at once |
| Win | CAP-05 | CAP-03, CAP-04, CAP-06 | One draw's result: winId, entrantId, roundNumber, drawNumber, drawnAt, revealLandsAt. Kept across rounds until the session ends; discarded when its entrant is removed. CAP-05 also adds currentRound, drawState (Ready, Revealing) and shownWin to RaffleSession |
| WrongCodeCount | CAP-04 | None | Recent wrong join codes from one internet connection, and until when it has to wait (CAP-04-BR-16). Belongs to no session; held in passing, never kept |
| BlockedDevice | CAP-06 | CAP-04 | A device the host has blocked from one session, with the name it had. Discarded when unblocked or when the session ends |

**Entity Relationships:**
```
RaffleSession has-many Entrant
RaffleSession has-many BlockedDevice
RaffleSession has-many Win
Entrant belongs-to RaffleSession
Entrant has-many Win
Win belongs-to Entrant
Win belongs-to RaffleSession
```

(The shelved CAP-01/CAP-02 entities UserAccount, Role and Permission are not part of the product.)

---

## Capability Interaction Map

| Flow ID | From | To | Trigger | Data Passed |
|---------|------|----|---------|-------------|
| CAP-03-IF-01 | CAP-03 | CAP-04 | Session created | RaffleSession (sessionId, name, keepDisconnectedEntrants, joinLink, joinCode) |
| CAP-03-IF-02 | CAP-03 | CAP-04, CAP-05, CAP-06 | Session ended (host, replaced, expired, restart) | RaffleSession (sessionId, endReason) |
| CAP-03-IF-03 | CAP-04, CAP-05 | CAP-03 | Entrant enters, disconnects, reconnects or is removed; a draw starts or lands; a shown winner is removed; the pool-reset notice appears or clears | Entrant (name, state), Win, reveal state, pool-reset notice |
| CAP-06-IF-01 | CAP-06 | CAP-03, CAP-04, CAP-05 | Host removes an entrant | Entrant (entrantId, sessionId), whether the device is blocked |
| CAP-06-IF-02 | CAP-06 | CAP-04 | Host unblocks a device | BlockedDevice (sessionId, deviceEntryKey) |
| CAP-06-IF-03 | CAP-04, CAP-05 | CAP-06 | Entrant enters or is removed; a reveal starts or lands | Entrant (entrantId, name), Win (entrantId, revealLandsAt), drawState |
| CAP-07-IF-01 | CAP-07 | CAP-03, CAP-04, CAP-05, CAP-06 | Session created | RaffleSession (sessionId, look) |
| CAP-04-IF-01 | CAP-04 | CAP-05 | Entrant enters or is removed | Entrant (entrantId, name, state); a removal discards the entrant's wins |
| CAP-05-IF-01 | CAP-05 | CAP-04 | A draw's reveal lands | Win (entrantId); the winner's phone shows "You are the winner!" for the rest of the session |

---

## System Context and External Boundaries

| Field | Description |
|-------|-------------|
| **External Systems** | None |
| **Organizational Constraints** | Free public site at picka.name, run at minimal cost by one person |
| **Regulatory / Compliance Boundaries** | [NOT YET SPECIFIED] |

---

## Glossary

| Term | Definition |
|------|------------|
| Capability | One coherent thing the system does for its users, specified in one file |
| Session | One live raffle, created by a host; ends when the host ends it, when the same browser replaces it with a new one, after 30 minutes with no host tab connected, or when the service restarts |
| Host screen | The creating browser's view, in one of two views every host tab shares: the enlarged QR view or the standard view |
| Enlarged QR view | The host screen while people join (and how a new session opens): a large QR code, the join code, the entrant count and the names as a list, newest first; no draw button (CAP-03-UC-05) |
| Standard view | The host screen for drawing: the QR panel at its standard size over the name starfield, with Show Winner |
| Entrant | A person entered in a session under a name, from one device |
| Draw | One press of the host's **Show Winner** button, picking one winner uniformly at random from the eligible entrants (CAP-05) |
| Eligible entrant | A current entrant, connected or disconnected, with no win in the current pool round |
| Current entrant | An entrant of a live session who has not been removed, whatever their connection state |
| Pool round | A numbered stretch of draws in which each entrant can win at most once; when every current entrant has won, the next draw starts a new round in which everyone is eligible again |
| Pool-reset notice | The host-screen message "Everyone has won once. The next draw includes everyone again." shown before the draw that starts a new round (CAP-05-WARN-01) |
| Reveal | The few seconds (default 3) after a draw in which names cycle in the starfield before the winner lands; Show Winner is disabled meanwhile |
| Look | How a session looks: one of ten year-round looks, or a season's or holiday's look while it is in season. Picked when the session is created and fixed after that (CAP-07) |
| Starfield | The names of the entrants on the standard view. Each look shows them its own way (CAP-07) |
| Winner overlay | The winner's name over the host screen, in the look's own display (CAP-07), from the moment a reveal lands until the next draw starts |
| Entry form | What a phone opening a join link or typing a join code sees before it has entered: the session name, a name field and Join Session |
| Join link | A session's full web address: what the QR code holds and **Copy link** copies |
| Join code | A live session's 6-digit code, shown on the host screen as "482 913" and typed on the home page to join; can be reused once the session ends (CAP-03-BR-15) |
| Wrong code | A 6-digit code typed on the home page that no live session has (CAP-04-BR-16) |
| Entered view | What an entered phone sees: the session name, "You've been entered with the name:", the name, and "You are the winner!" once it has won |
| Removed entrant | An entrant taken out by the host (CAP-06), or dropped after CAP-04-CFG-01 (default 2 minutes) disconnected in a session that doesn't keep disconnected entrants; their name, place and wins are freed, and their phone may enter again unless the host blocked it |
| Blocked device | A phone or browser the host has kept out of one session (CAP-06-BR-07), until unblocked or the session ends |
| Manage people panel | The list over the host screen where the host finds, removes and unblocks people (CAP-06-UC-01) |
| Host browser | The browser that created a session; any of its tabs shows the host screen at the session's join link, and its home page shows CAP-03-WARN-03 instead |
| Host absence | The time since the last host tab disconnected; at 30 minutes the session ends |
| Disconnected entrant | An entrant whose device is not currently connected; kept (the default) or removed after 2 minutes per the session's setting; a kept one stays eligible |
| Permission | The right to reach one function; granted to roles, never to a person directly |
| Role | A named set of permissions; a user holds one or more |

---

## Open Questions

None.

---

## Changelog

| Version | Date | Summary |
|---------|------|---------|
| 1.12.0 | 2026-12-27 | CAP-07: Classic becomes Warp speed, a flight through real stars that jumps to light speed on a draw, with names taking turns (CAP-07-BR-16, AC-07-15, AC-07-18, DEC-24 to DEC-26). CAP-03 and CAP-05 no longer name the trophy overlay. CAP-07 marked Partial until it is built |
| 1.11.0 | 2026-12-27 | CAP-07: a look for every season. Spring, Fall and Winter join Summer, and a holiday look goes ahead of the season it falls in (CAP-07-BR-01, BR-14, AC-07-30, AC-07-31, DEC-20 to DEC-23) |
| 1.10.1 | 2026-12-27 | CAP-07 marked Implemented: all thirteen looks are live |
| 1.10.0 | 2026-12-26 | CAP-07: nine more looks, three of them seasonal and showing by themselves in season (CAP-07-BR-14, BR-15, CFG-02, AC-07-24 to AC-07-29, DEC-14 to DEC-19). CAP-07 marked Partial until they are built |
| 1.9.2 | 2026-12-26 | CAP-07 Session Looks implemented and verified in production; CAP-03 to CAP-06 back to Implemented. While building: AC-07-12 reworded, BR-12 and CAP-07-DEC-13 (a full turn can take longer in a tab with **Manage people** open), AC-07-18 leaves out Classic's drifting names and winner |
| 1.9.1 | 2026-12-26 | CAP-07 review round 1: names keep taking turns around the winner (stakeholder, CAP-07-DEC-11, BR-12); the board holds still in a reveal (BR-07, DEC-12); when confetti falls and doesn't (BR-09); a page keeps its look when its session ends (BR-13); AC-07-20 to AC-07-23. CAP-03, CAP-04 and CAP-05 criteria that named the starfield or the trophies point to CAP-07 |
| 1.9.0 | 2026-12-26 | CAP-07 Session Looks specified: the host picks one of four looks when starting a session (CAP-07-UC-01, BR-01 to BR-11, AC-07-01 to AC-07-19, DEC-01 to DEC-10). CAP-03 to CAP-06 amended and marked Partial until it is built |
| 1.8.5 | 2026-12-24 | CAP-05-DEC-16 confirmed by the stakeholder: Show Winner stays disabled 2 seconds after each landing |
| 1.8.4 | 2026-12-24 | CAP-04 back to Implemented: the stakeholder confirmed the join code's wrong-code limit in production from two networks |
| 1.8.3 | 2026-12-24 | CAP-06 implemented and verified in production; CAP-03 and CAP-05 back to Implemented; CAP-04 waits on one production check of the join code |
| 1.8.2 | 2026-12-24 | CAP-06 pre-build review: Escape works wherever the focus is (AC-06-28); no focus move after **Show Winner**; AC-03-28 and AC-03-30 name **Manage people** |
| 1.8.1 | 2026-12-24 | CAP-06 review round 1: CAP-06-DEC-14 (stakeholder: **Show Winner** hides the panel in that tab); BR-11 adds **Close** and Escape; BR-08 covers a blocked phone when the session ends; AC-06-28 to AC-06-30 |
| 1.8.0 | 2026-12-24 | CAP-06 Manage Entrants specified: the host removes a person, with or without a block, from a **Manage people** panel that is hidden until opened, and can unblock (CAP-06-UC-01, UC-02, BR-01 to BR-11, AC-06-01 to AC-06-27). CAP-03, CAP-04 and CAP-05 amended; CAP-04-DEC-15 superseded; CAP-06-OQ-01 answered (CAP-06-DEC-01, DEC-12) |
| 1.7.2 | 2026-12-24 | Join code review round 2: CAP-04-CALC-02 names non-breaking spaces and dashes; CAP-03-UC-06 2.exc.1 and AC-03-40 say how CAP-03-WARN-07 closes; repeated code refusals are shown again (CAP-04 UI table) |
| 1.7.1 | 2026-12-24 | Join code review round 1: CAP-04 WrongCodeCount.connection defines an IPv6 connection by its network part; CAP-04-DEC-18 reworded; both specs link the join code plan |
| 1.7.0 | 2026-12-24 | CAP-03 and CAP-04 enhancement: join with a typed 6-digit code. CAP-03-BR-15 to BR-17, UC-06, AC-03-36 to AC-03-40, DEC-22 to DEC-25 (the code replaces the join link text on the host screen; **Copy link**); CAP-04-UC-04, BR-14 to BR-17, CALC-02, CFG-03 and CFG-04, AC-04-32 to AC-04-45, DEC-17 to DEC-21 (typed on the home page, joining first; 30 wrong codes a minute per connection). NF-SEC-11 note extended |
| 1.6.2 | 2026-12-22 | Enlarged QR view review round 2: BR-14 rewritten (session name on one line, QR never smaller than the standard one, list may drop to none on small screens; following the stakeholder's DEC-21); CAP-05-BR-06 refuses a draw while enlarged; AC-03-28, AC-03-30, UC-05 3.exc.1 and the RaffleSession example updated |
| 1.6.1 | 2026-12-22 | Enlarged QR view review round 1: CAP-03-DEC-20 (stakeholder: the QR code is as large as fits with everything on screen; twice the standard size required only at 1280×900 and up) and DEC-21 (stakeholder: the name list shrinks before the QR code), BR-14, AC-03-28 and AC-03-30 reworded; CAP-05-BR-05 and UC-01 precondition, CAP-04-BR-12 and AC-04-29 amended; CAP-03 Amendments section moved before Key Decisions; CAP-04 and CAP-05 overview rows marked amended |
| 1.6.0 | 2026-12-22 | CAP-03 enhancement: enlarged QR view (CAP-03-UC-05, BR-13, BR-14, AC-03-28 to AC-03-35, DEC-15 to DEC-19, RaffleSession.qrEnlarged). A new session opens with a big QR code and a name list; Show Winner only in the standard view; every host tab follows a switch. CAP-04-BR-11 and CAP-05-BR-07 amended to match |
| 1.5.3 | 2026-12-22 | CAP-04/CAP-05 plan review round 2: CAP-05-DEC-16 (default pending stakeholder confirmation: Show Winner stays disabled 2 seconds after each landing), CAP-05-CFG-02, CAP-05-BR-13, AC-05-29; AC-05-28 (removing an earlier winner leaves the overlay) with traceability fixed; CAP-04 records its amendments to CAP-03; cross-cutting NF-ACT override names CAP-04-DEC-13 and CAP-05-DEC-14 |
| 1.5.2 | 2026-12-22 | CAP-04/CAP-05 plan review round 1: CAP-04-DEC-16 (stakeholder: no human check or rate limit on Join Session; NF-SEC-11 exception extended in cross-cutting concerns); CAP-04-CALC-01 ignores invisible formatting characters and folds case fully (ß = ss); CAP-03-IF-03 trigger lists what CAP-04 and CAP-05 send; CAP-03 AE-02/AE-03 winCount counts landed wins |
| 1.5.1 | 2026-12-21 | CAP-04 and CAP-05 plan written: both specs link it; AC-05-03 uses 30,000 draws (9,500–10,500 each) so a fair draw doesn't fail it by chance; CAP-04 Entrant Connected/Disconnected counts every tab of the device showing the entered view |
| 1.5.0 | 2026-12-21 | CAP-04 Enter a Raffle and CAP-05 Draw Winners specified: names 1–30 characters unique ignoring case, one entry per device returned to on reconnect, 2-minute removal (CAP-04-CFG-01) when the session doesn't keep disconnected entrants, no withdraw or rename; one winner per draw with the old skip-until-everyone-won pool and a pool-reset notice, 3-second suspense reveal (CAP-05-CFG-01), winners keep their phone message all session. CAP-03 amended (host screen draw controls, CAP-03-IF-03). CAP-06 not in the first release. Information model, interaction map, glossary and scope exclusions updated |
| 1.4.0 | 2026-12-21 | CAP-03 review round 2: CAP-03-UC-01 5.alt.1 (Create while already hosting) with AC-03-26; names counted in user-perceived characters with AC-03-27; AC-03-24 reworded for replace; hostAbsentSince set at creation; reconnect-gave-up Reload with CAP-03-WARN-05; IF-02 trigger cites UC-01 2.alt.1.3; glossary "Session" lists every way a session ends |
| 1.3.0 | 2026-12-21 | CAP-03 plan and review round 1: stakeholder answers CAP-03-DEC-10 (no abuse protection on Create Session, NF-SEC-11 exception), DEC-11 (home shows CAP-03-WARN-03 to a hosting browser), DEC-12 (replace ends the old session only at Create), DEC-13 (no third-party analytics), DEC-14 (activity events success-only, NF-ACT-04/05/08 overrides); AC-03-25 added; cross-cutting rows that assume accounts or stored records removed; CAP-01 and CAP-02 spec files marked Shelved |
| 1.2.0 | 2026-12-21 | CAP-03 Host a Raffle Session specified; session size settled at 500 entrants; restarts end live sessions |
| 1.1.0 | 2026-12-21 | Discovery: product context, personas P-01 Host and P-02 Entrant, CAP-03 to CAP-06; CAP-01 and CAP-02 shelved (no accounts, no persistent data) |
| 1.0.0 | 2026-11-09 | Foundation capabilities from the project template |
