# Product (PROD)

Owner: the product owner

Capability boundaries, personas, gap marking, scope exclusions, and the house defaults for how a
feature behaves. These matter most during the interview, before a spec exists: they say which way to
lean and what to recommend when offering options. A capability's spec can decide differently, and
then the spec wins for that capability.

The method itself is in [`../process/requirements-gathering.md`](../process/requirements-gathering.md).

---

### PR-PROD-01: The spec is the source of truth for what the system does

**Principle.** `docs/specs/` defines what the system does. When the code and the spec disagree, one
of them is fixed in the same change, with a changelog row in the overview. Neither drifts silently.

**Why.** Agents forget between sessions, guess when there's a gap, and aim for green tests. A spec
defines "right" before the code exists, and it's the only record of what was decided once the chat
is gone.

**Applied here.** When code and spec disagree, there are four answers, and each has happened: the
spec was silent (add a use case or rule), the code is wrong (fix the code), the spec was behind
(update its status), or the spec is wrong (amend the rule). A question only the stakeholder can
settle goes back to the interview.

**Discharges.** None.

---

### PR-PROD-02: A spec says what and why, never how

**Principle.** A capability spec never names a framework, database, table, endpoint, protocol,
library or vendor product, unless that technology is itself a business constraint (and then it's a
constraint in Product Context). Implementation detail goes in the principles or the plan.

**Why.** A spec that prescribes implementation turns the interview into a design review the
stakeholder can't answer, makes reviewers argue design instead of behavior, and dies with the
implementation. In the app this template came from, an agent once wrote a 555-line "spec" for a
mobile app full of framework, token and API detail; it was relabeled a prototype, and the real spec
came out of an interview later.

**Applied here.** An exploratory draft that isn't approved requirements goes in
`docs/plans/<name>-prototype.md` with a header saying so. Only a real spec reserves a capability
number. When someone asks for a "spec" for work that hasn't been through the interview, find out
whether they want behavior (a spec) or implementation (a plan).

**Discharges.** None.

---

### PR-PROD-03: Mark every gap; never invent an answer

**Principle.** Anything the stakeholder hasn't answered is marked in the text:
`[NOT YET SPECIFIED: …]`, `[ASSUMPTION: … — confirm with stakeholder]`, `[AMBIGUITY: …]` or
`[SOURCE CONFLICT: …]`. "I don't know" is a fine answer and gets a marker.

**Why.** An agent with a gap produces a confident answer to a question nobody asked. A marker keeps
the gap visible and searchable until someone answers it.

**Applied here.** `grep -rn 'NOT YET SPECIFIED' docs/specs/` lists every open gap. A capability isn't
implementation-ready while it has a `NOT YET SPECIFIED` or `AMBIGUITY` marker.

**Discharges.** None.

---

### PR-PROD-04: Every rule, criterion and decision has an ID, and decisions record what was turned down

**Principle.** Use cases, business rules, calculations, acceptance criteria, configuration points,
decisions and open questions each get an ID (`CAP-12-BR-04`, `AC-12-03`, `CAP-12-DEC-02`). Every key
decision lists the options turned down and why.

**Why.** Tests and code comments cite the IDs, so a red test names a promise. Recording the rejected
options keeps a later session from re-arguing a settled question.

**Applied here.** The capability template in `docs/specs/templates/` sets the sections and ID
formats. Copy it; never start a spec from a blank file or another spec.

**Discharges.** None.

---

### PR-PROD-05: Write scope exclusions down, with the reason

**Principle.** What the product deliberately won't do is listed in the overview's Scope Exclusions,
each with the reason and who decided.

**Why.** An unwritten exclusion gets re-proposed every few sessions, and a reviewer can't tell an
exclusion from an oversight.

**Applied here.** `docs/specs/00-specification-overview.md`, "Scope Exclusions".

**Discharges.** None.

---

### PR-PROD-06: Guardrails on actions warn and confirm; they don't block

**Principle.** When a person does something unusual, the system names the consequence and lets them
confirm and go ahead. It records nothing about the warning, asks for no typed reason when someone
corrects their own mistake, and prefers an on/off setting to a numeric threshold. Where neither
default suits everyone, it asks in the moment.

**Why.** A block strands someone with no remedy, and the real failure is bigger than a mis-tap: a
person who's blocked once stops using the system honestly and routes around it. A warning flag nobody
reviews is cost with no benefit, and one that somebody does review turns a nudge into an accusation
against legitimate work. A keyboard in the field for a two-second fix earns "mistake" typed every
time.

**Applied here.** When offering options for a guardrail, lead with the advisory confirm and the
simplest setting that works, and don't recommend a blocking variant. An exception (a block with an
explicit override) is for a rule that carries someone else's stated wish, and it's recorded as a key
decision.

**Discharges.** None.

---

### PR-PROD-07: Facts the system builds on are refused when impossible, and accepted on retype

**Principle.** When a person enters a fact the system will build on (a meter reading, a count, a
measurement), a value that can't be right is refused, and the same value typed again is accepted and
marked as forced where an administrator would look.

**Why.** A retype is the cheapest override that can't be done absent-mindedly. A typed reason or a
flag costs more and records less. So: warn and confirm for an action someone took, refuse and retype
for data someone entered.

**Applied here.** A limit here is a number, not a switch, because it's a fact about the business
(the most a vehicle can plausibly travel between readings), not a preference.

**Discharges.** NF-DATA-06.

---

### PR-PROD-08: An advanced feature has no switch; absence of data means absence of behavior

**Principle.** A feature most customers won't use gets no enable setting. It's inert until someone
uses it: no records means no restriction, no requirement, no change. Where a record must exist for
everyone, it's seeded so the unused case behaves exactly as before.

**Why.** A switch is a second code path kept forever, and the two drift the first time one changes.
It also hides the feature until somebody finds the setting. Inert-by-data also means introducing the
feature writes nothing across existing data, so there's no backfill.

**Applied here.** The spec's Configuration Points section says "None, deliberately" and names the
pieces that unavoidably reach everyone, showing why they change nothing. The UI is an empty section
with one add action, not a wizard.

**Discharges.** None.

---

### PR-PROD-09: Plain words in anything a customer reads

**Principle.** User-facing copy uses the words the people using it would use. Vendor and industry
jargon stays out, and a term the stakeholder may not know is defined the first time it comes up in a
question.

**Why.** An industry word that sounds like an everyday word gets read wrong. In the app this template
came from, carrier registration terms like "campaign" and "brand" sounded like marketing and meant
something else, and an undefined term got a wrong answer to an interview question.

**Applied here.** In questions to the stakeholder, describe the thing ("texting registration")
rather than the vendor's name for it.

**Discharges.** NF-ERR-05.

---

### PR-PROD-10: Recommend the next capability from the overview

**Principle.** "What's next?" is answered by reading the overview's Capabilities table and
`docs/INDEX.md`, and recommending the highest-priority capability that isn't started and whose
dependencies are all implemented, with its ID, spec link, dependency status and a short summary.

**Why.** The dependency graph in the overview exists so the order isn't a matter of memory.

**Applied here.** `docs/specs/00-specification-overview.md` and `docs/INDEX.md`.

**Discharges.** None.

---

### PR-PROD-11: Decompose capabilities by what changes together

**Principle.** Things that change together go in one capability; things that change for different
reasons, or are decided by different people, are separate capabilities.

**Why.** A capability that mixes two volatilities gets reopened for every change to either, and its
tests churn for reasons unrelated to most of it.

**Applied here.** Phase 1, Step 5 of the requirements process has the probing techniques. Use them
only when the boundary is genuinely unclear.

**Discharges.** None.

<!-- [opt:multitenancy] -->
---

### PR-PROD-12: The first customer is an ordinary tenant

**Principle.** Platform decisions treat the founding customer as one tenant among many. Nothing the
platform owns (its accounts with outside services, its legal pages, its billing) is assumed to be
that customer's.

**Why.** A shortcut that works only for the founding tenant breaks for every other company, usually
in front of the second customer.

**Applied here.** Seeded tenants are named generically, and every feature is tested with a second
tenant present.

**Discharges.** NF-SEC-13.
<!-- [/opt:multitenancy] -->

---

### PR-PROD-13: A spec says what a static page is for, not what it says

**Principle.** Static content is the words, headings, lists and pictures on a page that are the same for everyone and change only
when we edit the page. A spec never holds it. The spec says what the page is for, why we have it, and how it behaves; the
content lives in the page.

**Why.** Learned on a project built from this template (2026-12-16): a page's copy was kept word for word in its spec and again in
the code, with a test holding the two together. Adding three names to the page then meant changing a spec, the overview, a plan
and four test classes, and the spec couldn't land without the code.

**Applied here.** What a page does is still specified: who can open it, what changes by visitor or by the state of a record, where
its links lead, and any limit on what it may say ("doesn't name the venue yet"). A message a rule triggers (a refusal, an email)
isn't static content. Changing only static content is a `change` in the flow: no interview, spec edit or plan. The stakeholder
approves the words by looking at the page.

**Discharges.** None.
