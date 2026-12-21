# Business Strategy (BIZ)

Owner: the product owner

Who the product is for, what it charges for, what it builds and what it buys. Most of this domain is
filled in during Discovery (Phase 1 of the requirements process), because it's specific to each
product. The principles after the profile apply to any product built from this template.

## Product Profile

Fill these in during Discovery. Each answer is a business fact the interview and the plans lean on.

| Question | Answer |
|----------|--------|
| Who is the customer (the one who pays)? | Nobody pays: a free public site. The cost is carried by the owner, so it must stay minimal |
| Who uses it day to day, if different? | Event hosts (P-01) and the attendees who enter (P-02) |
| What problem does it solve for them, in one sentence? | Running a fair, fun prize drawing at an in-person event without paper tickets |
| What does it replace (another product, a spreadsheet, paper)? | Paper raffle tickets and names drawn from a hat; also the earlier version of this site |
| What is the pricing unit (per account, per seat, per transaction)? | None (free) |
| Which market first (country, industry, size)? | Anyone running a small in-person event (meetups, office parties, conferences) |
| What must be true for the first customer to rely on it? | Joining takes seconds from a phone, nobody falls out of the drawing because their phone slept, and a page refresh doesn't lose the session |
| What will it deliberately not do? (copy to Scope Exclusions) | Accounts, stored history, payments, ads (see Scope Exclusions) |
| Hard constraints (regulation, existing systems, budget) | No database or other paid data store; near-zero monthly running cost |
| Current priorities, in order | Host a session, enter it, draw winners (CAP-03 to CAP-05); entrant management later (CAP-06) |

---

### PR-BIZ-01: Buy the commodity, build the difference

**Principle.** Identity, payments, messaging, email, maps, document reading and similar commodity
services are bought. What sets the product apart is built.

**Why.** Building a commodity costs the time the differentiator needed, and the bought version is
usually better at it. Payment card data in particular is a liability nobody should hold (NF-SEC-12).

**Applied here.** The plan's Architecture Calls say, for each outside capability a feature needs,
what's bought and why.

**Discharges.** NF-SEC-12.

---

### PR-BIZ-02: Every vendor is replaceable through one interface

**Principle.** Each vendor is reached through one interface in Core (PR-ARCH-11), so replacing it
means writing one new implementation. The rest of the system, including the queue, the worker, the
rules and the UI, doesn't know which vendor is behind it.

**Why.** Vendors change prices, terms and quality. In the app this template came from, a document
reader was picked because it scored each field it read, which made "only write what we're confident
of" a threshold; keeping it behind one interface means that choice can change without touching the
feature.

**Applied here.** No vendor SDK type appears in a Core service's public signature or in a component.

**Discharges.** None.

---

### PR-BIZ-03: Check a library's license before adopting it

**Principle.** Before adding a package, check that its license allows use in a revenue-generating
product without a fee, or that the fee is budgeted and recorded in the plan.

**Why.** Some popular libraries are free only for non-commercial use. In the app this template came
from, an image library's split license would have required a paid commercial license, and an
MIT-licensed alternative needing no extra system packages was chosen instead.

**Applied here.** The plan names any new package and its license.

**Discharges.** None.

---

### PR-BIZ-04: Treat cost as a design input, and know what drives the bill

**Principle.** A plan that adds cloud resources states what they cost per month at expected load, and
what would make that grow. Non-production spending has a budget alert.

**Why.** Costs hide in defaults. In the app this template came from, a serverless database that was
supposed to pause when idle never did, because the connection pool and the readiness health check
kept a session open around the clock, and it was most of the cloud bill until it moved to a small
fixed tier.

**Applied here.** Check the actual cost drivers in the Azure portal after a release that adds a
resource. Scale-to-zero is a cost choice with a webhook cost (PR-INT-07).

**Discharges.** None.
