# Specification Overview

The format of this file and of every capability spec is defined in
[`../process/requirements-gathering.md`](../process/requirements-gathering.md). Product discovery
fills in the sections marked `[NOT YET SPECIFIED]`.

## Document Information

| Field | Value |
|-------|-------|
| Version | 1.0.0 |
| Last Updated | 2026-11-09 |
| Status | In Progress: the foundation capabilities are specified and implemented; product discovery has not run yet |

---

## Product Context

| Field | Description |
|-------|-------------|
| **Product Name** | Template App |
| **Purpose Statement** | [NOT YET SPECIFIED: the problem the product solves, and for whom] |
| **System Boundaries** | **In scope:** the foundation capabilities below. [NOT YET SPECIFIED: the product's own scope] |
| **Key Assumptions** | [NOT YET SPECIFIED] |
| **Known Constraints** | [NOT YET SPECIFIED] |

---

## Scope Exclusions

| Excluded Item | Reason | Disposition |
|---------------|--------|-------------|

---

## Personas

### P-01 Administrator

| Attribute | Description |
|-----------|-------------|
| **ID** | P-01 |
| **Role Name** | Runs the system for their organization: manages user accounts and what each role may do |
| **Goals** | Invite and manage users; grant and revoke access; keep the organization's data safe |
| **Constraints** | [NOT YET SPECIFIED: discovery decides what else this persona manages] |
| **Frequency of Use** | Daily |
| **Relationship to Other Personas** | Manages P-02 Members |

### P-02 Member

| Attribute | Description |
|-----------|-------------|
| **ID** | P-02 |
| **Role Name** | Anyone who signs in to do their own work in the system |
| **Goals** | Sign in; do the work their role allows; manage their own profile and password |
| **Constraints** | Reaches only what their role's permissions grant |
| **Frequency of Use** | [NOT YET SPECIFIED] |
| **Relationship to Other Personas** | Managed by P-01 |

Discovery renames, splits or adds personas for the product. The foundation specs refer to these two
by ID, so keep the IDs when renaming.

---

## Capabilities Overview

| ID | Capability | Priority | Status | Dependencies | Spec |
|----|-----------|----------|--------|--------------|------|
| CAP-01 | User Identity & Authentication | Must Have | ✓ Implemented | None | [spec](01-cap-user-identity-authentication.md) |
| CAP-02 | Permission-Based Authorization | Must Have | ✓ Implemented | CAP-01 | [spec](02-cap-permission-based-authorization.md) |
<!-- [opt:multitenancy] -->
| CAP-03 | Multi-Tenant Data Isolation | Must Have | ✓ Implemented | CAP-01, CAP-02 | [spec](03-cap-multi-tenant-data-isolation.md) |
<!-- [/opt:multitenancy] -->

New capabilities take the next unused number. A number is never reused, even when a capability is
dropped.

---

## Capability Dependencies

- CAP-01 (no dependencies)
- CAP-02 → CAP-01
<!-- [opt:multitenancy] -->
- CAP-03 → CAP-01, CAP-02
<!-- [/opt:multitenancy] -->

---

## Logical Information Model

| Entity | Owning Capability | Shared With | Description |
|--------|-------------------|-------------|-------------|
| UserAccount | CAP-01 | CAP-02 | A person who can sign in |
| Role | CAP-02 | CAP-01 | A named set of permissions given to users |
| Permission | CAP-02 | All capabilities | One function only some personas may reach |
<!-- [opt:multitenancy] -->
| Tenant | CAP-03 | All capabilities | One organization using the system; owns its data |
<!-- [/opt:multitenancy] -->

**Entity Relationships:**
```
UserAccount has-many Role
Role has-many Permission
```
<!-- [opt:multitenancy] -->
```
Tenant has-many UserAccount
Every tenant-owned entity belongs-to Tenant
```
<!-- [/opt:multitenancy] -->

---

## Capability Interaction Map

| Flow ID | From | To | Trigger | Data Passed |
|---------|------|----|---------|-------------|

---

## System Context and External Boundaries

| Field | Description |
|-------|-------------|
| **External Systems** | An email delivery service (account invitations and password resets). [NOT YET SPECIFIED: others] |
| **Organizational Constraints** | [NOT YET SPECIFIED] |
| **Regulatory / Compliance Boundaries** | [NOT YET SPECIFIED] |

---

## Glossary

| Term | Definition |
|------|------------|
| Capability | One coherent thing the system does for its users, specified in one file |
| Permission | The right to reach one function; granted to roles, never to a person directly |
| Role | A named set of permissions; a user holds one or more |
<!-- [opt:multitenancy] -->
| Tenant | One organization using the system, whose data no other organization can see |
<!-- [/opt:multitenancy] -->

---

## Open Questions

| ID | Question | Raised | Blocks |
|----|----------|--------|--------|

---

## Changelog

| Version | Date | Summary |
|---------|------|---------|
| 1.0.0 | 2026-11-09 | Foundation capabilities from the project template |
