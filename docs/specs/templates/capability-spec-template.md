<!-- TEMPLATE: Capability spec template.

  Every new capability spec starts as a copy of this file:

      cp docs/specs/templates/capability-spec-template.md docs/specs/{NN}-cap-{kebab-name}.md

  Don't start from a blank file or from another capability's spec. This file sets the section
  names, their order and the ID formats. What goes in each section, and how much detail, is in
  docs/process/requirements-gathering.md under "Capability Files".

  Before the stakeholder confirms the spec:
    - Replace every {{placeholder}} and delete every TEMPLATE comment, this one included.
    - Keep every section marked Required. If one has nothing in it, write "None." and say why
      in one sentence ("None. This capability has no screens.").
    - Delete each Optional section that doesn't apply, heading and all.
    - Don't add sections of your own. Implementation detail (classes, tables, endpoints,
      packages) goes in the plan in docs/plans/, not here.
    - Check: grep -nE '\{\{|<!--' docs/specs/{NN}-cap-{kebab-name}.md prints nothing.

  IDs: CAP-{{NN}}-{KIND}-{YY} with a two-digit YY (acceptance criteria are AC-{{NN}}-{YY}).
  Number them in the order you write them. Never reuse or renumber an ID, even after deleting
  the item: leave the row in place and mark it "Retired {{YYYY-MM-DD}}: {{why}}". Tests and
  other specs cite these IDs, so a reused number points them at the wrong thing.

  Write in plain American English (see "Writing Style" in CLAUDE.md). Persona IDs and names
  come from the Personas section of 00-specification-overview.md, e.g. "P-01 Administrator".
-->

# CAP-{{NN}}: {{Capability Name}}

<!-- TEMPLATE: Status is one line and must match this capability's row in the overview's
  Capabilities Overview table. Use one of: ◐ Partial (being specified, or partly built),
  ✓ Specified, ✓ Implemented, ⊘ Shelved. History doesn't go here: put it in the overview
  Changelog and in the plan's status header. -->

| Field | Value |
|-------|-------|
| Status | {{◐ Partial — being specified}} |
| Last Updated | {{YYYY-MM-DD}} |
| Implementation Plan | {{Not written yet, or a link to its plan in ../plans/}} |

[← Back to Overview](00-specification-overview.md)

## Description

<!-- TEMPLATE: Required. One or two paragraphs: what it does, who it serves, and why the business
  needs it. No implementation detail. -->

{{What this capability does, for whom, and why.}}

## Personas Involved

<!-- TEMPLATE: Required. Roles: Initiator, Approver, Viewer, Recipient, Administrator. -->

- **{{P-01 Administrator}}:** {{Initiator}} — {{what they do here}}

## Dependencies

<!-- TEMPLATE: Required. Every "depends on" here needs at least one information flow below. -->

- **Depends on:** {{CAP-YY (Name) — why}}
- **Required by:** {{CAP-ZZ (Name) — why, or "None"}}

## Information Flows

<!-- TEMPLATE: Required. One block per flow, at least one per dependency. -->

**CAP-{{NN}}-IF-01: {{Flow Name}}**
- **Direction:** {{Inbound from CAP-YY / Outbound to CAP-ZZ}}
- **Trigger:** {{What event causes this flow}}
- **Data Passed:** {{Entities by name}}
- **Expected Behavior:** {{What the receiving capability does with it}}

## Use Cases

<!-- TEMPLATE: Required. One subsection per use case. Steps start with "System" or the persona.
  Alternative and exception flows are numbered from the primary-flow step they branch at
  (3.alt.1, 5.exc.1). Run the exception checklist in Phase 2, step 4 of the instructions.
  **Emits:** only on use cases that record a user action (see "User-Activity Emission
  Annotations"); leave the line out entirely on read-only use cases. -->

### CAP-{{NN}}-UC-01: {{Use Case Name}}

**Triggering Persona:** {{P-01 Administrator}}

**Preconditions:**
- {{What must be true first}}

**Primary Flow:**
1. {{Persona or System does something}}
2. {{...}}

**Alternative Flows:**
- **{{N}}.alt.1 {{Condition}}:**
  - {{N}}.alt.1.1 {{Branch step}}
  - {{N}}.alt.1.2 {{Where it rejoins the primary flow}}

**Exception Flows:**
- **{{N}}.exc.1 {{Error condition}}:**
  - {{N}}.exc.1.1 {{How the system handles it, with the exact message the user sees}}
  - {{N}}.exc.1.2 {{Recovery or end}}

**Emits:** `CAP-{{NN}}-AE-01 {{ActionType}}` ({{Category}}) — {{prop1, prop2}}

**Postconditions:**
- {{State of the system after success}}

## UI Behavior & Display States

<!-- TEMPLATE: Required. One row per screen or view. "None." if the capability has no screens.
  What the user experiences, not the visual design. -->

| View | Empty State | Loading State | Default Sort | Pagination | Key Interactions |
|------|-------------|---------------|--------------|------------|------------------|
| {{View name}} | {{Exact empty-state text}} | {{...}} | {{...}} | {{...}} | {{Confirmations, filters, inline edits}} |

## Calculation Logic

<!-- TEMPLATE: Optional. Include when the capability derives values (totals, rates, windows,
  scores, rounding). One block per calculation, written as a formula or numbered steps, with at
  least one worked example using real dates and numbers. Business rules and acceptance criteria
  cite these IDs. -->

**CAP-{{NN}}-CALC-01: {{Calculation Name}}.**
- {{Formula or steps, including rounding, precision and ties}}
- {{Worked example: on 2026-10-04, ... gives ...}}

## Data Entities

<!-- TEMPLATE: Required. One subsection per entity this capability creates or changes. Types come
  from the abstract type vocabulary: text, number, boolean, date-time, date, enum, identifier.
  An entity another capability owns is marked "(owned by CAP-YY)" and lists only the
  attributes this capability adds or relies on. Every entity with a status gets a State
  Transitions table that names every status value at least once. -->

### {{EntityName}}

| Attribute | Type | Required | Constraints | Description |
|-----------|------|----------|-------------|-------------|
| {{attributeName}} | {{identifier}} | {{Yes}} | {{Uniqueness scope, length, range, valid values}} | {{What it holds}} |

**Concrete Example:**
> {{attributeName = "realistic value", ...}}

**Relationships:**
- {{EntityName belongs-to OtherEntity}}

**State Transitions:**

| From State | To State | Trigger | Conditions |
|------------|----------|---------|------------|
| {{Draft}} | {{Submitted}} | {{What causes it}} | {{What must be true}} |

<!-- TEMPLATE: A new gated function gets its own permission (CAP-02). List each one here as a
  catalog entry; delete this block if the capability adds none. -->

### Permission `{{permission-key}}` (catalog entry, owned by CAP-02)

| key | area | description | Built-in roles granted |
|-----|------|-------------|------------------------|
| `{{permission-key}}` | {{Area}} | {{What holding it lets someone do}} | {{Administrator}} |

## Business Rules

<!-- TEMPLATE: Required. IF/THEN with MUST, MUST NOT or MAY. Type is one of Validation,
  Authorization, Calculation, Sequencing, Constraint, Notification. The enforcement point names
  the use case step or state change, not a button. -->

| Rule ID | Rule Statement | Type | Enforcement Point |
|---------|----------------|------|-------------------|
| CAP-{{NN}}-BR-01 | {{IF condition THEN the system MUST ...}} | {{Validation}} | {{Before X is saved — CAP-NN-UC-01 step 5}} |

## Configuration Points

<!-- TEMPLATE: Required. Thresholds, limits, durations and defaults that should not be hardcoded.
  "None." if there are none. -->

| Config ID | Name | Default Value | Valid Range | Configured By | Description |
|-----------|------|---------------|-------------|---------------|-------------|
| CAP-{{NN}}-CFG-01 | {{Name}} | {{Default}} | {{Range}} | {{Administrator / Deployment}} | {{What it controls}} |

## Acceptance Criteria

<!-- TEMPLATE: Required. GIVEN/WHEN/THEN, one behavior each, with boundary cases and every
  exception flow covered. -->

| ID | Criterion |
|----|-----------|
| AC-{{NN}}-01 | GIVEN {{precondition}}, WHEN {{action}}, THEN {{expected result}} |

## Traceability

<!-- TEMPLATE: Required. Every business rule and every flow (primary, alternative, exception)
  maps to at least one acceptance criterion. -->

**Business Rule → Acceptance Criteria:**

| Rule ID | Acceptance Criteria |
|---------|---------------------|
| CAP-{{NN}}-BR-01 | AC-{{NN}}-01 |

**Use Case Flow → Acceptance Criteria:**

| Use Case | Flow | Acceptance Criteria |
|----------|------|---------------------|
| CAP-{{NN}}-UC-01 | Primary Flow | AC-{{NN}}-01 |

## Output Format Specifications

<!-- TEMPLATE: Optional. Include when the capability produces an export, report, PDF or file. -->

**{{Export or Report Name}}:**
- **Format:** {{CSV, PDF, ...}}
- **Columns/Fields (in order):** {{Exact header names}}
- **Formatting Rules:** {{Number precision, date format, name format, quoting}}
- **Example Row:** {{One realistic row}}
- **Edge Cases:** {{Empty values, zero, special characters}}

## Current vs. New Behavior

<!-- TEMPLATE: Optional. Include when the capability changes something that already works today. -->

| Aspect | Current Behavior | New Behavior | Migration Notes |
|--------|------------------|--------------|-----------------|
| {{Area}} | {{What happens today}} | {{What changes}} | {{Existing data and how it carries over}} |

## Amendments to Other Capabilities

<!-- TEMPLATE: Optional. Include when this capability changes another capability's behavior.
  Each change listed here must also be written into that capability's own spec, and its row in
  the overview marked as amended. -->

| Capability | Change |
|------------|--------|
| {{CAP-YY Name}} | {{What changes there, citing its IDs}} |

## Key Decisions

<!-- TEMPLATE: Required. Every stakeholder answer that shaped the spec, so nobody asks it again.
  An answered open question becomes a decision here. -->

| Decision ID | Decision | Rationale | Alternatives Considered |
|-------------|----------|-----------|-------------------------|
| CAP-{{NN}}-DEC-01 | {{What was decided}} | {{Why}} | {{What was turned down, and why}} |

## Warnings & Notifications

<!-- TEMPLATE: Optional. Include when the capability shows warnings or sends texts, emails or
  push notifications. The Message column holds the exact wording, merge fields included. -->

| Warning/Notification ID | Trigger Condition | Severity | Message | Target Persona | Action |
|-------------------------|-------------------|----------|---------|----------------|--------|
| CAP-{{NN}}-WARN-01 | {{When it fires}} | {{Info / Warning / Error}} | {{Exact text}} | {{Who sees it}} | {{What they can do}} |

## Open Questions

<!-- TEMPLATE: Required. Write "None." when there are none. Questions are never deleted or struck
  through; the Status column says where each one stands:
    Open
    Deferred — {{why, and what would bring it back}}
    Answered {{YYYY-MM-DD}} — {{CAP-NN-DEC-YY}}
  Every Open or Deferred question also gets a row, with the same ID, in the Open Questions
  register of 00-specification-overview.md. Take the overview row out when it's answered. -->

| ID | Question | Raised | Blocks | Status |
|----|----------|--------|--------|--------|
| CAP-{{NN}}-OQ-01 | {{The question}} | {{YYYY-MM-DD, during what}} | {{What can't proceed without the answer, or "Nothing"}} | {{Open}} |
