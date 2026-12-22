# CAP-01: User Identity & Authentication

| Field | Value |
|-------|-------|
| Status | ⊘ Shelved — 2026-12-21 |
| Last Updated | 2026-11-09 |
| Implementation Plan | [Foundation](../plans/foundation-implementation.md), Phase 2 |

[← Back to Overview](00-specification-overview.md)

> **Shelved 2026-12-21.** Pick-a-Name has no accounts and keeps no persistent data (overview, Known
> Constraints and Scope Exclusions). This capability's code is gone: Phase 1 of the
> [CAP-03 plan](../plans/host-raffle-session-implementation.md) removed it. The text below is kept for reference only.

## Description

People prove who they are before they can use the system. A person signs in with their email
address and password and stays signed in until they sign out or the session expires. Programs
that act for a person, such as a mobile app or an AI agent, sign in with the same email and
password and receive a token instead of a browser session.

The capability protects accounts against guessing, never reveals which email addresses have an
account, and makes every later action traceable to the person who took it.

## Personas Involved

- **P-01 Administrator:** Initiator — signs in and out; is the first account in a new installation.
- **P-02 Member:** Initiator — signs in and out.

## Dependencies

- **Depends on:** None.
- **Required by:** CAP-02 (Permission-Based Authorization) — authorization decides what a signed-in person may do, so it needs to know who they are.

## Information Flows

**CAP-01-IF-01: Signed-in identity**
- **Direction:** Outbound to CAP-02
- **Trigger:** A person signs in, or presents a token.
- **Data Passed:** UserAccount (identifier, display name, roles)
- **Expected Behavior:** CAP-02 decides each request against the roles the identity carries.

## Use Cases

### CAP-01-UC-01: Sign In

**Triggering Persona:** P-01 Administrator or P-02 Member

**Preconditions:**
- The person has an account and is not signed in.

**Primary Flow:**
1. The person opens the sign-in page, directly or by trying to open a page that needs a signed-in person.
2. The person enters their email address and password and chooses Sign in.
3. System checks the pair (CAP-01-BR-01).
4. System starts a session and records a signed-in activity event.
5. System returns the person to the page they were trying to open, or to the home page (CAP-01-BR-06).

**Alternative Flows:**
- **2.alt.1 Email or password left empty:**
  - 2.alt.1.1 The Sign in action is unavailable until both are entered.

**Exception Flows:**
- **3.exc.1 The pair does not match an account:**
  - 3.exc.1.1 System shows "That email and password don't match an account." whether the email exists or not (CAP-01-BR-03), and counts the failure against the account if there is one (CAP-01-BR-04).
  - 3.exc.1.2 The person stays on the sign-in page and can try again.
- **3.exc.2 The account is locked:**
  - 3.exc.2.1 System shows "Too many attempts. This account is locked for 15 minutes." and does not sign the person in, even with the right password.

**Emits:** `CAP-01-AE-01 signed-in` (Authentication) — actorUserId, actorRole; `CAP-01-AE-02 sign-in-failed` and `CAP-01-AE-03 locked-out` (Authentication) — no actor

**Postconditions:**
- The person is signed in, and their display name shows in the top bar.

### CAP-01-UC-02: Sign Out

**Triggering Persona:** P-01 Administrator or P-02 Member

**Preconditions:**
- The person is signed in.

**Primary Flow:**
1. The person chooses Sign out.
2. System ends the session, records a signed-out activity event, and shows the sign-in page.

**Emits:** `CAP-01-AE-04 signed-out` (Authentication) — actorUserId, actorRole

**Postconditions:**
- Opening any page that needs a signed-in person goes to the sign-in page.

### CAP-01-UC-03: Sign In a Program

**Triggering Persona:** A program acting for P-01 or P-02 (a mobile app, an AI agent)

**Preconditions:**
- The person the program acts for has an account.

**Primary Flow:**
1. The program sends the person's email address and password.
2. System checks the pair under the same rules as UC-01 (CAP-01-BR-01, BR-03, BR-04).
3. System issues an access token, which expires (CAP-01-CFG-03), and a refresh token.
4. The program presents the access token on each request.
5. When the access token expires, the program exchanges the refresh token for a new pair without asking for the password.

**Exception Flows:**
- **2.exc.1 The pair does not match, or the account is locked:**
  - 2.exc.1.1 System refuses with the same messages as UC-01 and issues nothing.
- **5.exc.1 The refresh token is expired, or the password changed after it was issued:**
  - 5.exc.1.1 System refuses; the program must sign in again (CAP-01-BR-07).

**Emits:** `CAP-01-AE-05 token-issued` (Authentication) — actorUserId, actorRole

**Postconditions:**
- The program can act for the person until its tokens expire.

## UI Behavior & Display States

| View | Empty State | Loading State | Default Sort | Pagination | Key Interactions |
|------|-------------|---------------|--------------|------------|------------------|
| Sign-in page | Empty email and password fields; Sign in unavailable | Sign in unavailable while the request is in flight | — | — | One error message area above the fields |
| Top bar (signed in) | — | — | — | — | Shows the display name (CAP-01-BR-08) and a Sign out action |

## Data Entities

### UserAccount

| Attribute | Type | Required | Constraints | Description |
|-----------|------|----------|-------------|-------------|
| id | identifier | Yes | Unique | Stable identifier; activity events cite it |
| email | text | Yes | Unique across all accounts (CAP-01-BR-02); a valid email address | What the person signs in with |
| displayName | text | Yes | 1–200 characters | The name other people see |
| failedSignIns | number | Yes | 0 or more | Consecutive failed attempts since the last success |
| lockedUntil | date-time | No | — | Set when the account locks (CAP-01-BR-04) |
| createdAt | date-time | Yes | — | When the account was created |

**Concrete Example:**
> id = "6f1c…", email = "member@example.com", displayName = "Dev Member", failedSignIns = 0, lockedUntil = none

**Relationships:**
- UserAccount holds zero or more Roles (CAP-02).

**State Transitions:**

| From State | To State | Trigger | Conditions |
|------------|----------|---------|------------|
| Active | Locked | A failed sign-in | It is the fifth consecutive failure (CAP-01-CFG-01) |
| Locked | Active | Time passes | The lockout duration has passed (CAP-01-CFG-02) |

## Business Rules

| Rule ID | Rule Statement | Type | Enforcement Point |
|---------|----------------|------|-------------------|
| CAP-01-BR-01 | IF the email and password match an active account THEN the system MUST sign the person in; otherwise it MUST NOT. | Validation | CAP-01-UC-01 step 3, UC-03 step 2 |
| CAP-01-BR-02 | Two accounts MUST NOT share an email address. | Constraint | When an account is created |
| CAP-01-BR-03 | IF a sign-in fails for any reason other than a locked account THEN the system MUST give the same answer whether or not the email has an account. | Validation | CAP-01-UC-01 3.exc.1, UC-03 2.exc.1 |
| CAP-01-BR-04 | IF an account reaches the failed-attempt limit THEN the system MUST lock it for the lockout duration and MUST refuse every sign-in to it, right password included, until then. | Constraint | CAP-01-UC-01 step 3 |
| CAP-01-BR-05 | A successful sign-in MUST reset the failed-attempt count. | Constraint | CAP-01-UC-01 step 4 |
| CAP-01-BR-06 | IF a sign-in names a page to return to THEN the system MUST return there only when it is a page of this system; otherwise it MUST go to the home page. | Validation | CAP-01-UC-01 step 5 |
| CAP-01-BR-07 | IF a person's password changes THEN every existing session and refresh token of theirs MUST stop working on its next use. | Constraint | Every request; CAP-01-UC-03 step 5 |
| CAP-01-BR-08 | The system MUST show people by display name, never by email address. | Constraint | Everywhere a person is shown |
| CAP-01-BR-09 | Every sign-in, failed sign-in, lockout, sign-out and token issue MUST be recorded as an activity event. | Notification | CAP-01-UC-01 to UC-03 |
| CAP-01-BR-10 | IF the installation has no administrator THEN the system MAY create the first one from deployment configuration, once; it MUST NOT recreate one after that. | Sequencing | At startup |

## Configuration Points

| Config ID | Name | Default Value | Valid Range | Configured By | Description |
|-----------|------|---------------|-------------|---------------|-------------|
| CAP-01-CFG-01 | Failed-attempt limit | 5 | 3–20 | Deployment | Consecutive failures that lock an account |
| CAP-01-CFG-02 | Lockout duration | 15 minutes | 1–1440 minutes | Deployment | How long a locked account stays locked |
| CAP-01-CFG-03 | Access token lifetime | 1 hour | 5 minutes–24 hours | Deployment | How long a program's access token is valid |
| CAP-01-CFG-04 | Session lifetime | 8 hours, sliding | 1–24 hours | Deployment | How long an idle browser session lasts |
| CAP-01-CFG-05 | First administrator | Not set | An email and password | Deployment | CAP-01-BR-10 |

## Acceptance Criteria

| ID | Criterion |
|----|-----------|
| AC-01-01 | GIVEN an account for member@example.com, WHEN the person signs in with the right password, THEN the home page shows and the top bar shows their display name |
| AC-01-02 | GIVEN the sign-in page, WHEN either field is empty, THEN Sign in is unavailable |
| AC-01-03 | GIVEN one email with an account and one without, WHEN each is tried with a wrong password, THEN both get "That email and password don't match an account." |
| AC-01-04 | GIVEN an account, WHEN a program signs in with the right password, THEN it receives an access token and a refresh token |
| AC-01-05 | GIVEN an account with four consecutive failures, WHEN a fifth wrong password is tried, THEN the account is locked and the right password is refused with "Too many attempts. This account is locked for 15 minutes." |
| AC-01-06 | GIVEN a signed-out person who opened a page that needs sign-in, WHEN they sign in, THEN they land on that page |
| AC-01-07 | GIVEN a return address on another site (https://evil.example.com/, //evil.example.com/), WHEN the person signs in, THEN they land on the home page |
| AC-01-08 | GIVEN an account for same@example.com, WHEN a second account with that email is created, THEN it is refused |
| AC-01-09 | GIVEN a signed-in person, WHEN they sign out and then open the home page, THEN they are sent to the sign-in page |
| AC-01-10 | GIVEN a refresh token issued before a password change, WHEN it is presented, THEN it is refused |

## Traceability

**Business Rule → Acceptance Criteria:**

| Rule ID | Acceptance Criteria |
|---------|---------------------|
| CAP-01-BR-01 | AC-01-01, AC-01-04 |
| CAP-01-BR-02 | AC-01-08 |
| CAP-01-BR-03 | AC-01-03 |
| CAP-01-BR-04 | AC-01-05 |
| CAP-01-BR-05 | AC-01-01 |
| CAP-01-BR-06 | AC-01-06, AC-01-07 |
| CAP-01-BR-07 | AC-01-10 |
| CAP-01-BR-08 | AC-01-01 |
| CAP-01-BR-09 | Verified by inspection of the activity log; no automated criterion |
| CAP-01-BR-10 | Verified at first deployment; no automated criterion |

**Use Case Flow → Acceptance Criteria:**

| Use Case | Flow | Acceptance Criteria |
|----------|------|---------------------|
| CAP-01-UC-01 | Primary Flow | AC-01-01, AC-01-06 |
| CAP-01-UC-01 | 2.alt.1 | AC-01-02 |
| CAP-01-UC-01 | 3.exc.1 | AC-01-03 |
| CAP-01-UC-01 | 3.exc.2 | AC-01-05 |
| CAP-01-UC-02 | Primary Flow | AC-01-09 |
| CAP-01-UC-03 | Primary Flow | AC-01-04 |
| CAP-01-UC-03 | 2.exc.1 | AC-01-03, AC-01-05 |
| CAP-01-UC-03 | 5.exc.1 | AC-01-10 |

## Key Decisions

| Decision ID | Decision | Rationale | Alternatives Considered |
|-------------|----------|-----------|-------------------------|
| CAP-01-DEC-01 | One sign-in, by email and password, for people and for programs. | One set of rules to secure and test; a program holds exactly the rights of the person it acts for. | Separate API keys per program: a second credential to issue, rotate and revoke. |
| CAP-01-DEC-02 | A locked account says it is locked. | Telling the person why they can't get in beats a silent refusal; it reveals only that an account exists after five failures. | The generic message for lockouts too: hides more, strands real people. |
| CAP-01-DEC-03 | Self-service registration and password reset are out of scope for the foundation. | Each new project decides who may create accounts; an administrator creates them until then. | Building both now: commits every project to an open sign-up it may not want. |

## Open Questions

| ID | Question | Raised | Blocks | Status |
|----|----------|--------|--------|--------|
| CAP-01-OQ-01 | How do people who forget their password get back in? | 2026-11-09, foundation | Nothing until the first non-administrator accounts exist | Deferred — decided per project; see CAP-01-DEC-03 |
