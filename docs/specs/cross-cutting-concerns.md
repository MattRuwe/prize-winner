# Cross-Cutting Concerns

| Field | Value |
|-------|-------|
| Last Updated | 2026-12-24: NF-SEC-11 covers joining by typed code (CAP-04-DEC-18). 2026-12-22: NF-SEC-11 exception extended to Join Session (CAP-04-DEC-16). 2026-12-21: rows that assume accounts or stored records removed; NF-SEC-11 and NF-DR-01 exceptions (CAP-03 plan). Other rows are still template defaults |

[<- Back to Overview](00-specification-overview.md)

## Description

Non-functional requirements that apply across capabilities. Every capability must satisfy them, or
they constrain how capabilities handle failures, data, time and outside systems. They are organized
by concern area: Security, Performance, Audit, Data Management, Error Handling, Integration,
Timezone Management, Accessibility and Availability.

These rows are the template's defaults, carried over from a production system built this way. They
are written as requirements, so they stay technology-agnostic. The engineering principles in
[`../principles/`](../principles/README.md) say how each one is met, and each principle's
"Discharges" line cites the IDs below.

During Discovery, the stakeholder confirms each row, changes it, or removes it with a reason
recorded under Key Decisions in the overview. Values in `[ASSUMPTION: …]` markers are placeholders
until confirmed.

**Activity telemetry (`NF-ACT-01` to `NF-ACT-08`)** is inherited from the requirements-gathering
method (see *Inherited Cross-Cutting Requirements: Activity Telemetry* in
[`../process/requirements-gathering.md`](../process/requirements-gathering.md)). It is not restated
here.

**Project overrides (2026-12-21, CAP-03-DEC-14; CAP-04-DEC-13, CAP-05-DEC-14 and CAP-06-DEC-11):** NF-ACT-01 to 03, 06 and 07 apply to Pick-a-Name's anonymous actions as CAP-03 to CAP-06 specify them: their activity events (CAP-03-AE-01 to AE-03, CAP-04-AE-01, CAP-05-AE-01, CAP-06-AE-01) carry no actor identity and are emitted on success only; a refused or failed action emits no event, because with no actor it tells support nothing worth its cost. NF-ACT-04, NF-ACT-05 and NF-ACT-08 do not apply: there are no accounts, no sign-in and no admin-on-behalf actions (overview, Known Constraints).

**ID format:** `NF-{AREA}-{NN}`. IDs are permanent: a removed requirement keeps its row, marked
"Removed" with the reason.

---

## Security

| Req ID | Requirement | Priority | Affected Capabilities | Acceptance Criterion |
|--------|-------------|----------|-----------------------|----------------------|
| NF-SEC-01 | **Removed 2026-12-21 (no accounts; overview Known Constraints).** The system MUST require authentication before any action other than viewing a page explicitly designated public | Must Have | All | GIVEN an unauthenticated visitor, WHEN they request any page or action not designated public, THEN the system sends them to the sign-in page and processes nothing |
| NF-SEC-02 | **Removed 2026-12-21 (no accounts; overview Known Constraints).** Every function that only some users may perform MUST be guarded by its own named permission, granted to people through roles; a person without the permission MUST be refused | Must Have | All | GIVEN a signed-in user whose roles do not grant permission P, WHEN they open a page or perform an action guarded by P, THEN the system shows the access-denied page and exposes no data the page would have shown |
| NF-SEC-03 | **Removed 2026-12-21 (no accounts; overview Known Constraints).** A user MUST be able to read and change only the records they own or are related to, unless a permission grants broader access | Must Have | All | GIVEN a signed-in user without a broader permission, WHEN they request a record that belongs to another user, THEN the system responds as though the record does not exist |
| NF-SEC-04 | Every authorization decision and every validation of submitted data MUST be made by the system itself, never only by the user's device | Must Have | All | GIVEN a submission crafted to bypass the user interface, WHEN it reaches the system, THEN it is validated and authorized exactly as a submission from the interface would be |
| NF-SEC-05 | Credentials and secrets MUST NOT be stored in source control, in shipped configuration files, or in logs and telemetry | Must Have | All | GIVEN the full source history and every log and telemetry record, WHEN they are searched for any production credential, THEN none is found |
| NF-SEC-06 | A password or security token MUST NOT appear in any web address | Must Have | All | GIVEN any flow that carries a password or token, WHEN its requests are inspected, THEN the value is in a request body or message body only, never in a URL or query string |
| NF-SEC-07 | **Removed 2026-12-21 (no accounts; overview Known Constraints).** Single-purpose security tokens (invitations, password resets, access links) MUST carry at least 256 bits of cryptographically secure randomness, MUST be single-use, and MUST expire after a configurable period | Must Have | Authentication capabilities | GIVEN a token that has been redeemed, has expired, or was superseded by a newer one, WHEN it is presented, THEN the system refuses it with the same response as an unknown token |
| NF-SEC-08 | **Removed 2026-12-21 (no accounts; overview Known Constraints).** Sign-in refusals MUST be indistinguishable: an unknown email, a wrong password, a deactivated account and a locked account MUST produce the same message and leave no session behind | Must Have | Authentication capabilities | GIVEN each of those four cases, WHEN the person attempts to sign in, THEN the visible response is identical and no session is created |
| NF-SEC-09 | **Removed 2026-12-21 (no accounts; overview Known Constraints).** An account MUST be locked for a configurable period after a configurable number of consecutive failed sign-in attempts [ASSUMPTION: 5 attempts, 15 minutes — confirm with stakeholder] | Must Have | Authentication capabilities | GIVEN an account with the configured number of consecutive failures, WHEN the correct password is entered within the lockout period, THEN sign-in is refused with the standard refusal |
| NF-SEC-10 | Text that a person typed MUST be displayed as text, never interpreted as markup or script, on every screen including administrators' | Must Have | All | GIVEN a stored value containing markup or script, WHEN any screen displays it, THEN the characters appear literally and nothing executes |
| NF-SEC-11 | **Exception 2026-12-21, extended 2026-12-22:** Create Session (CAP-03-UC-01) and Join Session (CAP-04-UC-01) have no human check and no rate limit (CAP-03-DEC-10, CAP-04-DEC-16). **Added 2026-12-24:** joining by typed code (CAP-04-UC-04) has no human check, and its rate limit counts wrong codes only (CAP-04-BR-16, CAP-04-DEC-18). Every public (unauthenticated) submission MUST pass a human-verification check and MUST be rate-limited per source; a failed check or exceeded limit MUST create no record | Must Have | Public-facing capabilities | GIVEN a public submission with no valid verification or over the rate limit, WHEN it arrives, THEN the system rejects it and creates no record |
| NF-SEC-12 | If the system takes payments, payment card data MUST be handled only by the external payment processor; the system MUST store only the processor's reference | Must Have | Payment capabilities | GIVEN a person paying by card, WHEN the payment is submitted, THEN the card number never reaches the system and only a processor reference is stored |

---

## Performance

| Req ID | Requirement | Priority | Affected Capabilities | Acceptance Criterion |
|--------|-------------|----------|-----------------------|----------------------|
| NF-PERF-01 | Interactive pages MUST be usable within a target time at expected load [ASSUMPTION: 2 seconds at 50 concurrent users — confirm with stakeholder] | Must Have | All user-facing capabilities | GIVEN the expected load, WHEN a signed-in user opens any page, THEN its content is visible and interactive within the target time |
| NF-PERF-02 | Work that takes more than a few seconds, or that processes files or many records, MUST NOT run inside a person's interactive session; the person MUST be able to keep working while it runs | Must Have | All | GIVEN a person who starts such work, WHEN it is running, THEN the screen stays responsive and other requests served by the system are not slowed by it |
| NF-PERF-03 | Lists that can grow without bound MUST be paged or capped | Must Have | All | GIVEN a list with more rows than one page holds, WHEN it is displayed, THEN only one page is loaded and the person can move between pages |
| NF-PERF-04 | Results of billed or slow external calls SHOULD be reused rather than requested again for the same inputs | Should Have | Integrating capabilities | GIVEN an external result already obtained for the same inputs within its validity window, WHEN the system needs it again, THEN it uses the stored result and makes no new external call |

---

## Audit

| Req ID | Requirement | Priority | Affected Capabilities | Acceptance Criterion |
|--------|-------------|----------|-----------------------|----------------------|
| NF-AUD-01 | **Removed 2026-12-21 (no persistent data; overview Known Constraints).** Changes to records with financial, legal or compliance significance MUST be recorded with who changed them, when, and the old and new values | Must Have | [NOT YET SPECIFIED: which capabilities hold such records] | GIVEN such a record, WHEN it is changed, THEN an audit entry holds the actor, the time and each changed field's old and new value |
| NF-AUD-02 | **Removed 2026-12-21 (no accounts / no persistent data; overview Known Constraints).** Every change to who may do what (a role, a permission grant, a role assignment) MUST be recorded with who made it and when | Must Have | Authorization capabilities | GIVEN an administrator who changes a role's permissions or a person's roles, WHEN the change is saved, THEN an audit entry records the actor, the time and the change |
| NF-AUD-03 | **Removed 2026-12-21 (no persistent data; overview Known Constraints).** Audit entries MUST be append-only | Must Have | All audited capabilities | GIVEN an audit entry, WHEN any person or process attempts to change or delete it, THEN the system refuses |

---

## Data Management

| Req ID | Requirement | Priority | Affected Capabilities | Acceptance Criterion |
|--------|-------------|----------|-----------------------|----------------------|
| NF-DATA-01 | **Removed 2026-12-21 (no persistent data; overview Known Constraints).** Every record MUST carry the time it was created and the time it was last changed, set by the system | Must Have | All | GIVEN any record, WHEN it is created or changed, THEN its created or changed time is set without the person or calling code supplying it |
| NF-DATA-02 | **Removed 2026-12-21 (no persistent data; overview Known Constraints).** A record that history refers to MUST be deactivated rather than deleted, and history MUST stay readable | Must Have | All | GIVEN a record referenced by past activity, WHEN an administrator removes it, THEN it disappears from active lists and every past reference to it still displays |
| NF-DATA-03 | Personal data about a third party who is not a system user MUST be erased when the purpose for holding it ends | Must Have | [NOT YET SPECIFIED] | GIVEN third-party personal data whose purpose has ended, WHEN the ending event occurs, THEN the data is erased and restoring the parent record does not bring it back |
| NF-DATA-04 | Email addresses MUST be compared with surrounding spaces removed and without regard to letter case, everywhere; passwords MUST be used exactly as typed | Must Have | All | GIVEN an account for `pat@example.com`, WHEN someone signs in or registers as ` Pat@Example.com `, THEN the system treats it as the same address |
| NF-DATA-05 | Money MUST be stored exactly, and every rounding MUST follow one stated rule [ASSUMPTION: to the cent, half away from zero — confirm with stakeholder] | Must Have | Capabilities that handle money | GIVEN an amount of 10.005, WHEN it is rounded for display or charge, THEN the result is 10.01 |
| NF-DATA-06 | Quantities MUST be stored at the precision the business needs, with no silent rounding | Must Have | All | GIVEN a value entered at the stated precision, WHEN it is saved and read back, THEN the same value returns |
| NF-DATA-07 | **Removed 2026-12-21 (no persistent data; overview Known Constraints).** Each category of record MUST have a stated retention period [NOT YET SPECIFIED: retention by category] | Should Have | All | GIVEN a record older than its category's retention period, WHEN the retention process runs, THEN it is handled as the period states, and no record is removed earlier |
| NF-DATA-08 | **Removed 2026-12-21 (no persistent data; overview Known Constraints).** Production data MUST be restorable to any point within a stated window [ASSUMPTION: 7 days — confirm with stakeholder] | Must Have | All | GIVEN a moment within the window, WHEN a restore to that moment is requested, THEN the data as of that moment can be recovered |

---

## Error Handling

| Req ID | Requirement | Priority | Affected Capabilities | Acceptance Criterion |
|--------|-------------|----------|-----------------------|----------------------|
| NF-ERR-01 | A failure of an external service MUST NOT lose the data of the operation that called it | Must Have | Integrating capabilities | GIVEN an external service that is down, WHEN a person performs an operation that calls it, THEN the operation's own data is saved and the external failure is recorded for retry or follow-up |
| NF-ERR-02 | Every error a person sees MUST show a correlation identifier that is identical to the one on the system's own logs for that operation | Must Have | All | GIVEN an error shown to a person, WHEN an administrator searches the logs for the identifier displayed, THEN the log entries for that operation are returned |
| NF-ERR-03 | Validation errors MUST appear next to the field that failed, without clearing the person's other input | Must Have | All user-input capabilities | GIVEN a form submitted with one invalid field, WHEN validation fails, THEN the message appears beside that field and every other field keeps its value |
| NF-ERR-04 | The system MUST NOT report success for an operation whose effect was not saved | Must Have | All | GIVEN any operation that reports success, WHEN its record is read back from storage, THEN the change is there |
| NF-ERR-05 | Every failure message MUST tell the person what they can do next | Must Have | All | GIVEN any failure shown to a person, WHEN they read it, THEN it names an action they can take (retry, change an input, contact someone) rather than only stating that it failed |
| NF-ERR-06 | A refusal or result MUST be shown where the person is looking, beside the control that caused it | Must Have | All user-facing capabilities | GIVEN a phone-width screen scrolled to a control, WHEN the person uses it and the system refuses, THEN the refusal is visible without scrolling |

---

## Integration

| Req ID | Requirement | Priority | Affected Capabilities | Acceptance Criterion |
|--------|-------------|----------|-----------------------|----------------------|
| NF-INT-01 | An operation sent to an external service that moves money or sends a message MUST have its effect at most once, however many times it is retried or redelivered | Must Have | Integrating capabilities | GIVEN a charge or message request that is retried after a timeout, WHEN both attempts reach the external service, THEN one charge or one message results |
| NF-INT-02 | A notification received from an external service MUST be verified as genuine before the system acts on it | Must Have | Integrating capabilities | GIVEN an inbound notification whose signature does not verify, WHEN it arrives, THEN the system acts on nothing and records the refusal |
| NF-INT-03 | The system MUST emit structured logs and traces, each carrying the operation's correlation identifier, to an external log service that can be queried by time, severity, text, actor and correlation identifier | Must Have | All | GIVEN a request that fails, WHEN an administrator queries the log service by its correlation identifier, THEN every log entry for that request is returned |
| NF-INT-04 | If the system sends messages to people, it MUST honor each recipient's opt-out before every send, with no override | Must Have | Messaging capabilities | GIVEN a recipient who has opted out of a channel, WHEN any process attempts to send them a message on it, THEN the send is suppressed and recorded as skipped |
| NF-INT-05 | Non-production environments MUST NOT deliver real messages, move real money, or call a production service | Must Have | All | GIVEN any non-production environment, WHEN an operation would send a message, charge a card or call a provider, THEN it is handled by a stand-in that records what would have happened |

---

## Timezone Management

| Req ID | Requirement | Priority | Affected Capabilities | Acceptance Criterion |
|--------|-------------|----------|-----------------------|----------------------|
| NF-TZ-01 | Moments in time MUST be stored in UTC | Must Have | All | GIVEN any recorded moment, WHEN it is stored, THEN the stored value is UTC regardless of the person's or server's time zone |
| NF-TZ-02 | Moments MUST be displayed in the business time zone [ASSUMPTION: one time zone per business — confirm with stakeholder] | Must Have | All | GIVEN a stored UTC moment, WHEN it is displayed, THEN it shows in the business time zone |
| NF-TZ-03 | "Today", "this week" and every date boundary MUST be computed in the business time zone, including days with 23 or 25 hours | Must Have | All | GIVEN the business time zone America/Chicago, WHEN the system computes the day of 2026-03-08, THEN that day is 23 hours long, and 2026-11-01 is 25 |
| NF-TZ-04 | Date-only values (a due date, a holiday) MUST be stored and compared as dates, never as moments | Must Have | All | GIVEN a due date of a given day, WHEN it is compared with business-local today at 11 PM local, THEN it is not yet overdue |

---

## Accessibility

| Req ID | Requirement | Priority | Affected Capabilities | Acceptance Criterion |
|--------|-------------|----------|-----------------------|----------------------|
| NF-ACC-01 | Every page MUST be fully usable on a phone (375 pixels wide) as well as on a desktop | Must Have | All user-facing capabilities | GIVEN any page at 375, 768, 1024, 1280 and 1920 pixels wide, WHEN a person uses it, THEN every control is visible and reachable with no horizontal scrolling of the page |
| NF-ACC-02 | Every page MUST meet a stated accessibility level [ASSUMPTION: WCAG 2.2 AA — confirm with stakeholder] | Must Have | All user-facing capabilities | GIVEN any page, WHEN it is checked against the stated level, THEN it passes: every input is labeled, every control is reachable by keyboard, and text meets the contrast ratio |

---

## Availability

| Req ID | Requirement | Priority | Affected Capabilities | Acceptance Criterion |
|--------|-------------|----------|-----------------------|----------------------|
| NF-DR-01 | **Exception 2026-12-21:** a release ends every live raffle session (CAP-03-DEC-09); the rest of this row still applies. Releasing a new version MUST NOT interrupt service, and a version that fails to start MUST leave the previous version serving | Must Have | All | GIVEN a new version that fails during startup, WHEN it is released, THEN people keep using the previous version without interruption and the release reports failure |
| NF-DR-02 | A release MUST be confirmed as actually serving before it is reported complete | Must Have | All | GIVEN a completed release, WHEN the running system is asked which version it is, THEN it reports the version that was released |
