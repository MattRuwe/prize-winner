# CAP-02: Permission-Based Authorization

| Field | Value |
|-------|-------|
| Status | ✓ Implemented |
| Last Updated | 2026-11-09 |
| Implementation Plan | [Foundation](../plans/foundation-implementation.md), Phase 3 |

[← Back to Overview](00-specification-overview.md)

## Description

Decides what a signed-in person may do. Every function that only some people may reach is a
named permission. A role is a named set of permissions, and a person holds one or more roles.
What someone may do is everything any of their roles grants.

Because decisions name permissions and never roles, adding a role or changing what a role grants
never changes a page or an endpoint. The capability also owns the permission catalog that every
other capability adds its permissions to, and the user directory where administrators see who
has which role.

## Personas Involved

- **P-01 Administrator:** Initiator, Viewer — holds every permission; views the user directory.
- **P-02 Member:** Initiator — holds the permissions the Member role grants; is refused the rest.

## Dependencies

- **Depends on:** CAP-01 (User Identity & Authentication) — authorization needs a signed-in identity and its roles.
- **Required by:** Every capability with a gated function — each adds its permissions to the catalog here.

## Information Flows

**CAP-02-IF-01: Signed-in identity**
- **Direction:** Inbound from CAP-01
- **Trigger:** Every request by a signed-in person or program.
- **Data Passed:** UserAccount (identifier, roles)
- **Expected Behavior:** The roles decide which permissions the request holds.

## Use Cases

### CAP-02-UC-01: Open a Gated Page

**Triggering Persona:** Any visitor

**Preconditions:**
- The page names the permission it needs, or says it is public (CAP-02-BR-06).

**Primary Flow:**
1. The visitor opens the page.
2. System finds the person's permissions from their roles (CAP-02-BR-03).
3. The person holds the page's permission; System shows the page.

**Alternative Flows:**
- **1.alt.1 The page is public:**
  - 1.alt.1.1 System shows it to anyone, signed in or not.

**Exception Flows:**
- **2.exc.1 The visitor is not signed in:**
  - 2.exc.1.1 System sends them to sign in, and back to this page afterward (CAP-02-BR-07, CAP-01-BR-06).
- **3.exc.1 The person does not hold the permission:**
  - 3.exc.1.1 System shows "You don't have access to this page" with a way home, and none of the page's content (CAP-02-BR-08). The address stays the same.
- **2.exc.2 A program without a valid token calls an interface:**
  - 2.exc.2.1 System answers "not authorized" with no page and no redirect (CAP-02-BR-10).

**Emits:** `CAP-02-AE-01 access-denied` (Authorization) — actorUserId, actorRole

**Postconditions:**
- The person sees the page only if they hold its permission.

### CAP-02-UC-02: View the User Directory

**Triggering Persona:** P-01 Administrator

**Preconditions:**
- The person holds `users.view`.

**Primary Flow:**
1. The administrator opens Users.
2. System lists every account by display name, with its email, its roles, and whether it is locked.

**Exception Flows:**
- **2.exc.1 The list cannot be loaded:**
  - 2.exc.1.1 System shows "The user list couldn't be loaded. Try again in a moment." in place of the list.

**Postconditions:**
- Nothing changes; this use case only reads.

## UI Behavior & Display States

| View | Empty State | Loading State | Default Sort | Pagination | Key Interactions |
|------|-------------|---------------|--------------|------------|------------------|
| Users | "No one has an account yet." | A progress bar | Display name, A to Z | None | Read only |
| Access denied | — | — | — | — | "Go home" |
| Top bar | — | — | — | — | Shows a link only to pages the person may open |

## Data Entities

### Role

| Attribute | Type | Required | Constraints | Description |
|-----------|------|----------|-------------|-------------|
| name | text | Yes | Unique | The role's name, shown to administrators |
| permissions | set of Permission | Yes | Built-in roles: fixed by CAP-02-BR-03 | What the role grants |

**Concrete Example:**
> name = "Member", permissions = { dashboard }

### Permission

| Attribute | Type | Required | Constraints | Description |
|-----------|------|----------|-------------|-------------|
| key | text | Yes | Unique; lowercase words joined by dots; permanent once in use (CAP-02-BR-05) | What decisions name |
| description | text | Yes | — | What holding it lets someone do, in business terms |

### Permission `dashboard` (catalog entry, owned by CAP-02)

| key | area | description | Built-in roles granted |
|-----|------|-------------|------------------------|
| `dashboard` | General | The signed-in home page | Administrator, Member |
| `users.view` | People | Seeing who has an account, and their roles | Administrator |
| `users.manage` | People | Changing accounts and the roles they hold | Administrator |
<!-- [opt:mcp] -->
| `agents` | Agents | Connecting an AI agent that acts as this person | Administrator |
<!-- [/opt:mcp] -->

## Business Rules

| Rule ID | Rule Statement | Type | Enforcement Point |
|---------|----------------|------|-------------------|
| CAP-02-BR-01 | Every authorization decision MUST name a permission. It MUST NOT name a role. | Authorization | Every gated page, interface and tool |
| CAP-02-BR-02 | Every permission in the catalog MUST be usable in a decision, and a decision MUST NOT name a permission outside the catalog. | Constraint | When the system is built |
| CAP-02-BR-03 | A person MUST hold exactly the union of the permissions their roles grant. Administrator grants every permission; Member grants `dashboard`. | Calculation | CAP-02-UC-01 step 2 |
| CAP-02-BR-04 | A role the catalog does not know MUST grant nothing, and a person who is not signed in MUST hold nothing. | Authorization | CAP-02-UC-01 step 2 |
| CAP-02-BR-05 | A permission key MUST NOT be renamed or removed while anything uses it. | Constraint | When the catalog changes |
| CAP-02-BR-06 | Every page MUST either name the permission it needs or be marked public. | Constraint | When the system is built |
| CAP-02-BR-07 | IF a visitor who is not signed in opens a gated page THEN the system MUST send them to sign in, and MUST return them to it afterward. | Sequencing | CAP-02-UC-01 2.exc.1 |
| CAP-02-BR-08 | IF a signed-in person opens a page they may not THEN the system MUST show the access-denied view and MUST NOT show any of the page's content. | Authorization | CAP-02-UC-01 3.exc.1 |
| CAP-02-BR-09 | A program acting for a person MUST hold that person's permissions and no more. | Authorization | Every program request |
| CAP-02-BR-10 | IF a program's request is not authorized THEN the system MUST answer with a status, never a page or a redirect. | Validation | CAP-02-UC-01 2.exc.2 |
<!-- [opt:mcp] -->
| CAP-02-BR-11 | Connecting an AI agent MUST also require the `agents` permission. | Authorization | Every agent request |
<!-- [/opt:mcp] -->

## Configuration Points

None. The built-in roles and their permissions are fixed by CAP-02-BR-03; a project changes them in its own spec.

## Acceptance Criteria

| ID | Criterion |
|----|-----------|
| AC-02-01 | GIVEN the Administrator role, WHEN its permissions are listed, THEN it holds every permission in the catalog |
| AC-02-02 | GIVEN the Member role, WHEN its permissions are listed, THEN it holds `dashboard` and nothing else |
| AC-02-03 | GIVEN a person holding Member and Administrator, WHEN their permissions are found, THEN they hold every permission either grants |
| AC-02-04 | GIVEN a role the catalog does not know, WHEN its permissions are found, THEN it grants nothing |
| AC-02-05 | GIVEN a visitor who is not signed in but presents role claims, WHEN a permission is checked, THEN it is refused |
| AC-02-06 | GIVEN a signed-in Member, WHEN they open Users, THEN they see the access-denied view, no user list, and no Users link |
| AC-02-07 | GIVEN the built system, WHEN its pages are listed, THEN every one names a permission or is public |
| AC-02-08 | GIVEN any change to who can open which page, WHEN the system is built, THEN the change shows in the reviewed list of page access |
| AC-02-09 | GIVEN a program with no token, WHEN it calls an interface, THEN it gets "not authorized" and no redirect |
| AC-02-10 | GIVEN a visitor who is not signed in, WHEN they open Users, THEN they are sent to sign in with Users as the return page |
<!-- [opt:mcp] -->
| AC-02-11 | GIVEN a Member's token, WHEN an AI agent connects with it, THEN it is refused; with an Administrator's token it connects |
<!-- [/opt:mcp] -->

## Traceability

**Business Rule → Acceptance Criteria:**

| Rule ID | Acceptance Criteria |
|---------|---------------------|
| CAP-02-BR-01 | AC-02-07 |
| CAP-02-BR-02 | AC-02-07 |
| CAP-02-BR-03 | AC-02-01, AC-02-02, AC-02-03 |
| CAP-02-BR-04 | AC-02-04, AC-02-05 |
| CAP-02-BR-05 | AC-02-08 |
| CAP-02-BR-06 | AC-02-07 |
| CAP-02-BR-07 | AC-02-10 |
| CAP-02-BR-08 | AC-02-06 |
| CAP-02-BR-09 | AC-02-06 (the same check decides for programs and tools) |
| CAP-02-BR-10 | AC-02-09 |
<!-- [opt:mcp] -->
| CAP-02-BR-11 | AC-02-11 |
<!-- [/opt:mcp] -->

**Use Case Flow → Acceptance Criteria:**

| Use Case | Flow | Acceptance Criteria |
|----------|------|---------------------|
| CAP-02-UC-01 | Primary Flow | AC-02-01, AC-02-03 |
| CAP-02-UC-01 | 1.alt.1 | AC-02-07 |
| CAP-02-UC-01 | 2.exc.1 | AC-02-10 |
| CAP-02-UC-01 | 3.exc.1 | AC-02-06 |
| CAP-02-UC-01 | 2.exc.2 | AC-02-09 |
| CAP-02-UC-02 | Primary Flow | AC-02-06 (refused), the administrator's view in its E2E test |

## Key Decisions

| Decision ID | Decision | Rationale | Alternatives Considered |
|-------------|----------|-----------|-------------------------|
| CAP-02-DEC-01 | Decisions name permissions, never roles. | A new role, or a change to one, then costs nothing anywhere in the system. | Role checks at each page: every role change edits every page it touches. |
| CAP-02-DEC-02 | Start permissions coarse. | Splitting one later is safe (holders get both halves); merging two is an escalation for anyone who held only one. | One permission per screen from the start. |
| CAP-02-DEC-03 | The built-in roles are fixed; administrators cannot define roles yet. | Two roles cover the foundation; a role editor is a feature a project specifies when it needs one. | A role editor now. |

## Open Questions

None.
