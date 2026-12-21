# CAP-03: Multi-Tenant Data Isolation

| Field | Value |
|-------|-------|
| Status | ✓ Implemented |
| Last Updated | 2026-11-09 |
| Implementation Plan | [Foundation](../plans/foundation-implementation.md), Phase 4 |

[← Back to Overview](00-specification-overview.md)

## Description

Several organizations use one installation of the system, and each one's data is visible only
to its own people. Each organization is a tenant. Every person belongs to exactly one tenant,
every record an organization owns belongs to exactly one tenant, and everything a person reads
or writes is confined to their tenant.

Isolation is the default, not something each feature remembers: a record that belongs to a
tenant is confined to it from the moment it exists, and anything that cannot tell which tenant
it acts for sees nothing.

## Personas Involved

- **P-01 Administrator:** Viewer — administers their own tenant and sees only its people and data.
- **P-02 Member:** Viewer — sees only their own tenant's data.

## Dependencies

- **Depends on:** CAP-01 (User Identity & Authentication) — the tenant comes from the signed-in person.
- **Depends on:** CAP-02 (Permission-Based Authorization) — permissions decide what a person may do inside their tenant.
- **Required by:** Every capability that stores an organization's data.

## Information Flows

**CAP-03-IF-01: Acting tenant**
- **Direction:** Inbound from CAP-01
- **Trigger:** Every request by a signed-in person or program.
- **Data Passed:** UserAccount (tenant)
- **Expected Behavior:** Every read and write in the request is confined to that tenant.

**CAP-03-IF-02: Tenant on the people list**
- **Direction:** Outbound to CAP-02
- **Trigger:** An administrator opens the user directory (CAP-02-UC-02).
- **Data Passed:** Tenant
- **Expected Behavior:** The directory lists only the tenant's people.

## Use Cases

### CAP-03-UC-01: Read and Write Within One's Tenant

**Triggering Persona:** P-01 Administrator or P-02 Member

**Preconditions:**
- The person is signed in.

**Primary Flow:**
1. The person opens any page or a program calls any interface.
2. System determines the tenant from the person's account (CAP-03-BR-02).
3. System shows only records belonging to that tenant (CAP-03-BR-04).
4. A record the person creates belongs to that tenant (CAP-03-BR-05).

**Exception Flows:**
- **2.exc.1 No tenant can be determined:**
  - 2.exc.1.1 System shows no tenant-owned records and refuses to create any (CAP-03-BR-04).
- **4.exc.1 A record names a different tenant than the one acting:**
  - 4.exc.1.1 System refuses the write (CAP-03-BR-05).

**Postconditions:**
- Nothing the person did read or changed another tenant's data.

## UI Behavior & Display States

None. This capability has no screens of its own; it changes what every other screen shows.

## Data Entities

### Tenant

| Attribute | Type | Required | Constraints | Description |
|-----------|------|----------|-------------|-------------|
| id | identifier | Yes | Unique | Stable identifier |
| name | text | Yes | Unique across the installation (CAP-03-BR-07); 1–200 characters | The organization's name |
| createdAt | date-time | Yes | — | When the tenant was created |

**Concrete Example:**
> id = 2, name = "Second Organization"

**Relationships:**
- Tenant has many UserAccounts (CAP-01); each UserAccount belongs to exactly one Tenant.
- Tenant has many tenant-owned records of every capability.

### UserAccount (owned by CAP-01)

| Attribute | Type | Required | Constraints | Description |
|-----------|------|----------|-------------|-------------|
| tenant | identifier | Yes | An existing Tenant | The one tenant this person belongs to |

## Business Rules

| Rule ID | Rule Statement | Type | Enforcement Point |
|---------|----------------|------|-------------------|
| CAP-03-BR-01 | Each organization using the installation MUST be its own tenant. | Constraint | When an organization is added |
| CAP-03-BR-02 | Every person MUST belong to exactly one tenant, and every request MUST act for the tenant of the person making it. | Constraint | CAP-03-UC-01 step 2 |
| CAP-03-BR-03 | Every record an organization owns MUST belong to exactly one tenant. | Constraint | When a record type is designed |
| CAP-03-BR-04 | A request MUST see only its tenant's records. IF no tenant can be determined THEN it MUST see none and create none. | Authorization | Every read and write |
| CAP-03-BR-05 | A new record MUST belong to the tenant that created it. IF it names another tenant THEN the system MUST refuse it. | Validation | Before any record is saved |
| CAP-03-BR-06 | Any list of people MUST include only the acting tenant's people. | Authorization | CAP-02-UC-02 step 2 |
| CAP-03-BR-07 | Two tenants MUST NOT share a name. | Constraint | When a tenant is created |
| CAP-03-BR-08 | Every activity event and log entry written for a request MUST carry its tenant. | Notification | Every request |

## Configuration Points

| Config ID | Name | Default Value | Valid Range | Configured By | Description |
|-----------|------|---------------|-------------|---------------|-------------|
| CAP-03-CFG-01 | First tenant's name | "Default Organization" | 1–200 characters | Deployment | The tenant created with the installation's first administrator |

## Acceptance Criteria

| ID | Criterion |
|----|-----------|
| AC-03-01 | GIVEN the built system, WHEN its record types are listed, THEN every one that carries a tenant is confined to it, or is listed as an exception with a reason |
| AC-03-02 | GIVEN the built system, WHEN its tenant-confined record types are listed, THEN every one is filtered to the acting tenant |
| AC-03-03 | GIVEN one record in tenant A and one in tenant B, WHEN a person in A reads, THEN they see only A's |
| AC-03-04 | GIVEN records in two tenants, WHEN a request with no tenant reads, THEN it sees none |
| AC-03-05 | GIVEN a person in tenant B, WHEN they create a record without naming a tenant, THEN it belongs to B |
| AC-03-06 | GIVEN a person in tenant A, WHEN they create a record naming tenant B, THEN it is refused |
| AC-03-07 | GIVEN a request with no tenant, WHEN it creates a record without naming one, THEN it is refused |
| AC-03-08 | GIVEN people in two tenants, WHEN an administrator in one opens the user directory, THEN it lists only their tenant's people |
| AC-03-09 | GIVEN people in a tenant, WHEN the user directory is listed with no tenant, THEN it lists nobody |

## Traceability

**Business Rule → Acceptance Criteria:**

| Rule ID | Acceptance Criteria |
|---------|---------------------|
| CAP-03-BR-01 | Verified when an organization is added; no automated criterion |
| CAP-03-BR-02 | AC-03-08 |
| CAP-03-BR-03 | AC-03-01 |
| CAP-03-BR-04 | AC-03-02, AC-03-03, AC-03-04, AC-03-07 |
| CAP-03-BR-05 | AC-03-05, AC-03-06 |
| CAP-03-BR-06 | AC-03-08, AC-03-09 |
| CAP-03-BR-07 | Enforced by a unique constraint; no separate criterion |
| CAP-03-BR-08 | Verified by inspection of the activity log; no automated criterion |

**Use Case Flow → Acceptance Criteria:**

| Use Case | Flow | Acceptance Criteria |
|----------|------|---------------------|
| CAP-03-UC-01 | Primary Flow | AC-03-03, AC-03-05 |
| CAP-03-UC-01 | 2.exc.1 | AC-03-04, AC-03-07, AC-03-09 |
| CAP-03-UC-01 | 4.exc.1 | AC-03-06 |

## Key Decisions

| Decision ID | Decision | Rationale | Alternatives Considered |
|-------------|----------|-----------|-------------------------|
| CAP-03-DEC-01 | One shared database, with every tenant-owned record marked with its tenant and filtered by default. | One schema to migrate and one system to run; the default filter makes isolation something a feature has to opt out of, not into. | A database per tenant: strongest isolation, but every migration and every report multiplies by the tenant count. |
| CAP-03-DEC-02 | A request with no tenant sees nothing. | Failing closed is the only safe default at an isolation boundary. | Seeing everything: one missing tenant would expose every organization. |
| CAP-03-DEC-03 | An email address identifies one person across the whole installation, in one tenant. | One login per person keeps sign-in simple; the tenant comes from the account, not from the address the person types. | The same email in several tenants, with a tenant chosen at sign-in. |

## Open Questions

| ID | Question | Raised | Blocks | Status |
|----|----------|--------|--------|--------|
| CAP-03-OQ-01 | Who creates new tenants, and how? | 2026-11-09, foundation | Adding a second real organization | Deferred — decided per project; the foundation seeds them |
