# Specification Overview

The format of this file and of every capability spec is defined in
[`../process/requirements-gathering.md`](../process/requirements-gathering.md). Product discovery
fills in the sections marked `[NOT YET SPECIFIED]`.

## Document Information

| Field | Value |
|-------|-------|
| Version | 1.4.0 |
| Last Updated | 2026-12-21 |
| Status | In Progress: CAP-03 specified; CAP-04 to CAP-06 not started |

---

## Product Context

| Field | Description |
|-------|-------------|
| **Product Name** | Pick-a-Name |
| **Purpose Statement** | Lets someone running an in-person event hold a live prize drawing: attendees enter by scanning a QR code and typing their name, and the host draws winners on a shared screen. It replaces paper tickets and hand-drawn names. |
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
| **Relationship to Other Personas** | Invites P-02 Entrants by showing the QR code; draws winners from them |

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
| CAP-03 | Host a Raffle Session | Must Have | ✓ Specified | None | [spec](03-cap-host-raffle-session.md) |
| CAP-04 | Enter a Raffle | Must Have | ○ Not Started | CAP-03 | Join by QR/link with a name unique in the session; one entry per device, reclaimed on reconnect; disconnected entrants stay or drop per the session's setting; entrant sees their name and whether they won |
| CAP-05 | Draw Winners | Must Have | ○ Not Started | CAP-03, CAP-04 | One winner per draw, previous winners skipped until everyone has won, then the pool resets; starfield-of-names reveal with trophy overlay; winner's phone says they won |
| CAP-06 | Manage Entrants | Could Have | ○ Not Started | CAP-03, CAP-04, CAP-05 | Candidates, none chosen yet: remove an entrant, entrant list with connection/winner status, lock entries, void last winner and redraw [NOT YET SPECIFIED: which are wanted] |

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

---

## Logical Information Model

| Entity | Owning Capability | Shared With | Description |
|--------|-------------------|-------------|-------------|
| RaffleSession | CAP-03 | CAP-04, CAP-05, CAP-06 | A live drawing: optional name, the keep-disconnected setting, its join link, and the host browser that controls it. Exists only while live |
| Entrant | CAP-04 | CAP-05, CAP-06 | A name entered into one session from one device, with its connected/disconnected state |
| Win | CAP-05 | CAP-04, CAP-06 | An entrant drawn as a winner in the current pool round |

**Entity Relationships:**
```
RaffleSession has-many Entrant
RaffleSession has-many Win
Win belongs-to Entrant
```

(The shelved CAP-01/CAP-02 entities UserAccount, Role and Permission are not part of the product.)

---

## Capability Interaction Map

| Flow ID | From | To | Trigger | Data Passed |
|---------|------|----|---------|-------------|
| CAP-03-IF-01 | CAP-03 | CAP-04 | Session created | RaffleSession (sessionId, name, keepDisconnectedEntrants, joinLink) |
| CAP-03-IF-02 | CAP-03 | CAP-04, CAP-05, CAP-06 | Session ended (host, replaced, expired, restart) | RaffleSession (sessionId, endReason) |
| CAP-03-IF-03 | CAP-04, CAP-05 | CAP-03 | Entrant joins/leaves/reconnects; winner drawn | Entrant, Win |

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
| Host screen | The creating browser's view: QR code, join link, draw button and the name starfield |
| Entrant | A person entered in a session under a name, from one device |
| Draw | One press of the host's draw button, picking one winner from the eligible entrants |
| Pool round | The entrants still eligible to win; previous winners leave it until everyone has won, then it resets |
| Host browser | The browser that created a session; any of its tabs shows the host screen at the session's join link, and its home page shows CAP-03-WARN-03 instead |
| Host absence | The time since the last host tab disconnected; at 30 minutes the session ends |
| Disconnected entrant | An entrant whose device is not currently connected; kept or dropped per the session's setting |
| Permission | The right to reach one function; granted to roles, never to a person directly |
| Role | A named set of permissions; a user holds one or more |

---

## Open Questions

| ID | Question | Raised | Blocks |
|----|----------|--------|--------|
| CAP-06-OQ-01 | Which host entrant controls are wanted (remove, list, lock, void/redraw)? | 2026-12-21, discovery | CAP-06 spec |

---

## Changelog

| Version | Date | Summary |
|---------|------|---------|
| 1.4.0 | 2026-12-21 | CAP-03 review round 2: CAP-03-UC-01 5.alt.1 (Create while already hosting) with AC-03-26; names counted in user-perceived characters with AC-03-27; AC-03-24 reworded for replace; hostAbsentSince set at creation; reconnect-gave-up Reload with CAP-03-WARN-05; IF-02 trigger cites UC-01 2.alt.1.3; glossary "Session" lists every way a session ends |
| 1.3.0 | 2026-12-21 | CAP-03 plan and review round 1: stakeholder answers CAP-03-DEC-10 (no abuse protection on Create Session, NF-SEC-11 exception), DEC-11 (home shows CAP-03-WARN-03 to a hosting browser), DEC-12 (replace ends the old session only at Create), DEC-13 (no third-party analytics), DEC-14 (activity events success-only, NF-ACT-04/05/08 overrides); AC-03-25 added; cross-cutting rows that assume accounts or stored records removed; CAP-01 and CAP-02 spec files marked Shelved |
| 1.2.0 | 2026-12-21 | CAP-03 Host a Raffle Session specified; session size settled at 500 entrants; restarts end live sessions |
| 1.1.0 | 2026-12-21 | Discovery: product context, personas P-01 Host and P-02 Entrant, CAP-03 to CAP-06; CAP-01 and CAP-02 shelved (no accounts, no persistent data) |
| 1.0.0 | 2026-11-09 | Foundation capabilities from the project template |
