# Data Architecture (DATA)

Owner: the product owner

Time, and how data is kept. Pick-a-Name stores nothing: live sessions are held in the web app's
memory and end when it restarts (CAP-03-DEC-09). So every rule about database contexts, queries,
migrations and deletion is retired below (CAP-03 plan A20); PR-DATA-07 still applies.

---

### PR-DATA-01: A service opens its own database context for each public operation (Retired)

**Retired 2026-12-21.** No database or accounts (overview, Known Constraints; CAP-03 plan A20).
The full rule and its incident are in git history; bring it back, with its guard test, if the
project ever stores data or adds sign-in.

---

### PR-DATA-02: One context per operation, not per method (Retired)

**Retired 2026-12-21.** No database or accounts (overview, Known Constraints; CAP-03 plan A20).
The full rule and its incident are in git history; bring it back, with its guard test, if the
project ever stores data or adds sign-in.

---

### PR-DATA-03: A method that writes to an entity it didn't load takes the caller's context (Retired)

**Retired 2026-12-21.** No database or accounts (overview, Known Constraints; CAP-03 plan A20).
The full rule and its incident are in git history; bring it back, with its guard test, if the
project ever stores data or adds sign-in.

---

### PR-DATA-04: Use the execution strategy for transactions (Retired)

**Retired 2026-12-21.** No database or accounts (overview, Known Constraints; CAP-03 plan A20).
The full rule and its incident are in git history; bring it back, with its guard test, if the
project ever stores data or adds sign-in.

---

### PR-DATA-05: Filter and order on the entity, then project (Retired)

**Retired 2026-12-21.** No database or accounts (overview, Known Constraints; CAP-03 plan A20).
The full rule and its incident are in git history; bring it back, with its guard test, if the
project ever stores data or adds sign-in.

---

### PR-DATA-06: Give every decimal an explicit precision (Retired)

**Retired 2026-12-21.** No database or accounts (overview, Known Constraints; CAP-03 plan A20).
The full rule and its incident are in git history; bring it back, with its guard test, if the
project ever stores data or adds sign-in.

---

### PR-DATA-07: Store UTC, compute "today" in business time, keep dates as dates

**Principle.** Moments are stored in UTC. "Today" and every period boundary are computed in the
business time zone, then converted to UTC for the query. Date-only values are `DateOnly` (or a date
at local midnight, consistently) and compared with business-local today. Nothing on the server calls
`DateTime.Today`, `DateTime.Now` or `ToLocalTime()`.

**Why.** The server runs in UTC, so `DateTime.Today` and `ToLocalTime()` silently give UTC. In the
app this template came from, things flipped to Overdue five to six hours early, and a payment
dialog defaulted to tomorrow after 7 PM Central, which the server then refused.

**Applied here.** Services take `TimeProvider` rather than reading the clock, so tests can fix the
time. The first capability that needs a business-local date adds one Core service that owns the
conversion (`GetBusinessTodayAsync()`, `ConvertFromUtc`, `ConvertToUtc`), and every later caller uses
it rather than calling `TimeZoneInfo` inline. Razor components too: a dialog's default date comes from the service. A time a person
types is converted to UTC on write. Tests cover the DST days (America/Chicago 2026-03-08 is 23 hours,
2026-11-01 is 25).

**Discharges.** NF-TZ-01, NF-TZ-02, NF-TZ-03, NF-TZ-04.

---

### PR-DATA-08: Migrations live in Core and apply at startup; seeding is idempotent and guards on the real index (Retired)

**Retired 2026-12-21.** No database or accounts (overview, Known Constraints; CAP-03 plan A20).
The full rule and its incident are in git history; bring it back, with its guard test, if the
project ever stores data or adds sign-in.

---

### PR-DATA-09: Change the schema in a way the running version survives (Retired)

**Retired 2026-12-21.** No database or accounts (overview, Known Constraints; CAP-03 plan A20).
The full rule and its incident are in git history; bring it back, with its guard test, if the
project ever stores data or adds sign-in.

---

### PR-DATA-10: De-duplicate before a rename, never after (Retired)

**Retired 2026-12-21.** No database or accounts (overview, Known Constraints; CAP-03 plan A20).
The full rule and its incident are in git history; bring it back, with its guard test, if the
project ever stores data or adds sign-in.

---

### PR-DATA-11: A backfill also sets the value everywhere the row is created (Retired)

**Retired 2026-12-21.** No database or accounts (overview, Known Constraints; CAP-03 plan A20).
The full rule and its incident are in git history; bring it back, with its guard test, if the
project ever stores data or adds sign-in.

---

### PR-DATA-12: Deactivate what history points at; restrict deletes (Retired)

**Retired 2026-12-21.** No database or accounts (overview, Known Constraints; CAP-03 plan A20).
The full rule and its incident are in git history; bring it back, with its guard test, if the
project ever stores data or adds sign-in.

---

### PR-DATA-13: Normalize on write: trim and fold emails, canonicalize identifiers (Retired)

**Retired 2026-12-21.** No database or accounts (overview, Known Constraints; CAP-03 plan A20).
The full rule and its incident are in git history; bring it back, with its guard test, if the
project ever stores data or adds sign-in.

---

### PR-DATA-14: The system sets created and changed times, in one place (Retired)

**Retired 2026-12-21.** No database or accounts (overview, Known Constraints; CAP-03 plan A20).
The full rule and its incident are in git history; bring it back, with its guard test, if the
project ever stores data or adds sign-in.
