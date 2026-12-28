# CAP-07: Session Looks

| Field | Value |
|-------|-------|
| Status | Partial: Warp speed (BR-16) is not built yet; the rest is implemented |
| Last Updated | 2026-12-27 (Classic becomes Warp speed: BR-16, AC-07-15, AC-07-18, DEC-24 to DEC-26) |
| Implementation Plan | [session-looks-implementation.md](../plans/session-looks-implementation.md); nine more looks: [more-looks-implementation.md](../plans/more-looks-implementation.md); Spring, Fall and Winter: [four-seasons-implementation.md](../plans/four-seasons-implementation.md); Warp speed: [warp-speed-implementation.md](../plans/warp-speed-implementation.md) |

[← Back to Overview](00-specification-overview.md)

## Description

Lets the host pick how their session looks, from ten looks that are always there and six that come
and go: one for each season of the year, Halloween and Winter holidays. The host picks once, on the create form, and the host screen and every entrant's phone use that look
until the session ends. A look changes colors, lettering, how names are shown and how a winner is
revealed. It never changes who can enter, who can win, or how long a draw takes. The home page has
the look of the season, or of the holiday while there is one, so the site feels fun from the first
page and changes through the year.

**Season look** means Spring, Summer, Fall or Winter;
one is in season every day of the year. **Holiday look** means Halloween or Winter holidays.
**Seasonal look** means either. **Default look** means the holiday look that is in season, or the
season look when no holiday look is (CAP-07-BR-14).

## Personas Involved

- **P-01 Host:** Initiator — picks the look when creating the session.
- **P-02 Entrant:** Recipient — sees the session's look on their phone.

## Dependencies

- **Depends on:** CAP-03 (Host a Raffle Session) — the look is picked on its create form, kept on the
  session and shown on its host screen. CAP-04 (Enter a Raffle) — the entry form and entered view
  show the look. CAP-05 (Draw Winners) — each look has its own version of the reveal and the winner.
  CAP-06 (Manage Entrants) — its panel takes the look's colors.
- **Required by:** None.

## Information Flows

**CAP-07-IF-01: The session's look**
- **Direction:** Outbound to CAP-03, CAP-04, CAP-05, CAP-06
- **Trigger:** A session is created (CAP-03-UC-01 step 5).
- **Data Passed:** RaffleSession (sessionId, look)
- **Expected Behavior:** Every host tab and every entrant's phone in the session shows the look
  (CAP-07-BR-03).

## Use Cases

### CAP-07-UC-01: Pick a Look

**Triggering Persona:** P-01 Host

**Preconditions:**
- The host has the create form open (CAP-03-UC-01 step 2).

**Primary Flow:**
1. System shows the looks on offer today, each with its name and a small picture, with the default
   look picked (CAP-07-BR-01, BR-14).
2. Host optionally picks another look.
3. System marks the picked look and shows the create page in it (CAP-07-BR-02).
4. Host chooses **Create Session**. CAP-03-UC-01 continues at its step 4, and the new session keeps
   the picked look.

**Alternative Flows:**
- **4.alt.1 The session isn't created (name too long, or this browser already hosts a session):**
  - 4.alt.1.1 The form stays open with the picked look still picked.

**Exception Flows:**
- **4.exc.1 The request names a look that doesn't exist:**
  - 4.exc.1.1 System creates the session with the default look.

**Emits:** None of its own. `CAP-03-AE-01 RaffleSessionCreated` carries the look.

**Postconditions:**
- The session has one look, fixed until it ends (CAP-07-BR-04).

## UI Behavior & Display States

| View | Empty State | Loading State | Default Sort | Pagination | Key Interactions |
|------|-------------|---------------|--------------|------------|------------------|
| Look picker (within CAP-03's create form) | Never empty: the default look is picked | As the create form | The holiday look in season, if any; the season look; then Name stickers, Game show, Prize balls, Arcade, Space launch, Carnival, Movie night, Campfire, Corkboard, Warp speed | None | Picking a look marks it and shows the create page in it. One look is always picked. Works by keyboard |

**What each look shows.** Where CAP-03 to CAP-06 say "starfield", "highlight" and "winner overlay",
each look has its own version:

| Look | Names in the standard view (the starfield) | During the reveal (the highlight) | When the winner lands (the winner overlay) |
|------|------|------|------|
| **Name stickers** | "Hello my name is" stickers with handwritten names, on bright yellow | Stickers grow in turn | One giant "Winner!" sticker with the winner's name, and confetti |
| **Game show** | Tiles on a board framed in light bulbs, with sunburst rays behind it | Tiles light up in turn | A "We have a winner!" sign with the winner's name, and confetti |
| **Prize balls** | Colorful balls in a glass dome | The balls tumble | One big ball with the winner's name, and confetti |
| **Arcade** | A high-score table in chunky pixel letters on a dark screen | A cursor steps from name to name | "NEW HIGH SCORE" with the winner's name, and pixel confetti |
| **Space launch** | Small planets and moons in a starry sky | A beam of light moves between names, with a countdown of the last three seconds before the landing (fewer if less time is left) | A rocket lifts off with the winner's name on a banner, and star confetti |
| **Carnival** | Rubber ducks floating on a pond | A hook on a line moves from duck to duck | The hooked duck, big, with the winner's name on its tag, and confetti |
| **Movie night** | Cinema tickets on a dark red wall | Spotlights move between tickets | The winner's name in lights on a cinema marquee, and popcorn |
| **Campfire** | Fireflies in a night forest | Fireflies glow in turn | The winner's name glowing above the fire, and rising sparks |
| **Corkboard** | Snapshots and paper notes pinned to a corkboard | A magnifying glass moves between notes | The winner's note, big, with a gold star, and confetti |
| **Halloween** (seasonal) | Glowing pumpkins on a fence under a purple night sky | Pumpkins light up in turn | A giant pumpkin sign with the winner's name, and confetti |
| **Winter holidays** (seasonal) | Glass ornaments hanging over a snowy evening | Ornaments glow in turn, under a string of lights | A big gift tag or ornament with the winner's name, and confetti with snow |
| **Spring** (seasonal) | Flowers in a garden | Flowers light up in turn | One big bloom with the winner's name, and petals for confetti |
| **Summer** (seasonal) | Beach balls on sand by the sea | Balls light up in turn | A big beach sign with the winner's name, and confetti |
| **Fall** (seasonal) | Colored leaves in an orchard | Leaves light up in turn | A big harvest sign with the winner's name, and falling leaves for confetti |
| **Winter** (seasonal) | Snowballs on a snowy day, with a snowman | Snowballs light up in turn | A big snow-topped sign with the winner's name, and confetti with snow. No holiday decorations |
| **Warp speed** | Names flying toward the viewer, by turns, through a deep field of stars (CAP-07-BR-16) | The jump: the stars stretch into streaks of light, gathering speed until the landing, and names turn gold in turn | The stars drop back to a calm drift, and the winner's name flies up from far off, big and in gold, with a ring of light, and a burst of stars for confetti |

## Data Entities

### RaffleSession (owned by CAP-03)

Attribute this capability adds:

| Attribute | Type | Required | Constraints | Description |
|-----------|------|----------|-------------|-------------|
| look | enum | Yes | NameStickers, GameShow, PrizeBalls, Arcade, SpaceLaunch, Carnival, MovieNight, Campfire, Corkboard, Halloween, WinterHolidays, Spring, Summer, Fall, Winter, WarpSpeed; defaults to the default look; fixed at creation | How the session looks on host screens and phones |

**Concrete Example:**
> sessionId = "k7Qm2xVt9LpR", name = "Holiday Party 2026", look = GameShow

## Business Rules

| Rule ID | Rule Statement | Type | Enforcement Point |
|---------|----------------|------|-------------------|
| CAP-07-BR-01 | The create form MUST offer the ten year-round looks (Name stickers, Game show, Prize balls, Arcade, Space launch, Carnival, Movie night, Campfire, Corkboard, Warp speed) and every seasonal look that is in season, with the default look picked each time the form opens. IF a create request names no look or an unknown one THEN the session MUST get the default look. | Validation | CAP-07-UC-01 steps 1 and 4 |
| CAP-07-BR-02 | WHEN the host picks a look on the create form THEN the create page MUST show in that look within 1 second, and everything already typed or switched on the form MUST be kept | Constraint | CAP-07-UC-01 step 3 |
| CAP-07-BR-03 | Every host tab of a session, in both views, and every entrant's phone showing that session's entry form or entered view MUST show the session's look, including after a refresh or reconnect. The home page, a page for a session that doesn't exist, and the error and not-found pages MUST show the default look | Constraint | CAP-03-UC-01 step 5; CAP-04-UC-01; CAP-04-UC-02 |
| CAP-07-BR-04 | A session's look MUST NOT change while the session is live, and the host screen MUST NOT offer a way to change it | Constraint | After CAP-07-UC-01 step 4 |
| CAP-07-BR-05 | A look MUST NOT change what any other rule decides: who may enter, who is eligible, how a winner is picked, how long the reveal lasts, which controls show, or the words of any message or refusal | Constraint | CAP-04, CAP-05 and CAP-06 use cases |
| CAP-07-BR-06 | In every look, names in the standard view MUST be at least 20 pixels in size on a screen 1280×720 or larger and at least 16 pixels on a smaller one, each shown in full (a long name MAY wrap). IF not every current entrant's name fits at that size in the part of the display that isn't covered THEN the names MUST take turns: on a screen 1280×720 or larger, every name MUST have been shown within any CAP-07-CFG-01 (default 60 seconds) with no draw in it | Constraint | CAP-03-UC-05 step 4 |
| CAP-07-BR-07 | WHILE names take turns, a new entrant's name MUST show within 2 seconds of entering; IF more people enter at once than fit THEN the newest show first and the rest take turns. A removed entrant's name MUST go within 2 seconds, always. Turns MUST pause from the press of **Show Winner** until the reveal lands or stops: a name entered then takes a free place if there is one, and otherwise MUST show within 2 seconds of the landing or stop | Constraint | CAP-03-IF-03; CAP-05-UC-01 steps 4–6 |
| CAP-07-BR-08 | The winner is drawn from every eligible entrant (CAP-05-BR-03), whether or not their name is on screen at the press. The winner's name MUST show in full when the reveal lands, and nothing before the landing may hint at who it is, including whose names are on screen | Constraint | CAP-05-UC-01 steps 3–6 |
| CAP-07-BR-09 | In every look, confetti (or what the look has in its place, such as popcorn or sparks) MUST fall once in every host tab that showed the reveal when it lands, and once on the winner's phone the first time that phone shows that entry's win. It MUST NOT cover the winner's name or block a control, and MUST NOT fall again on a refresh, or in a tab opened later on the same device. A host tab that opens, refreshes or reconnects after the landing shows the winner with no confetti. It MUST clear with the winner overlay, and hide with it in the enlarged QR view (CAP-03-BR-14) | Constraint | CAP-05-UC-01 steps 6 and 8; CAP-05-UC-03 step 2 |
| CAP-07-BR-10 | Every look MUST meet NF-ACC-02, and nothing in any look may flash more than three times a second (CAP-05-BR-07). IF the person's device asks for reduced motion THEN confetti MUST NOT fall, and nothing in a look MUST tumble, drift, sway, grow or travel across the screen; the reveal still lasts CAP-05-CFG-01 and then shows the winner | Constraint | Every view |
| CAP-07-BR-11 | The QR code MUST be dark on white with a clear white margin in every look | Constraint | CAP-03-UC-01 step 5; CAP-03-UC-05 |
| CAP-07-BR-12 | WHILE a winner is showing in a look, the winner MUST take the middle of the display and names MUST keep showing in the space around it under CAP-07-BR-06 and BR-07, with none hidden behind the winner. On a screen too small to fit names around the winner, turns MAY pause until the winner clears. WHILE **Manage people** is open in a tab, names MUST keep taking turns in the space it leaves, but CAP-07-CFG-01 doesn't apply to that tab | Constraint | CAP-05-UC-01 step 9 |
| CAP-07-BR-13 | WHEN a session ends while a phone or host tab is open THEN that page MUST keep the session's look for CAP-03-WARN-04 until it is refreshed or goes to another page | Constraint | CAP-03-UC-03 steps 5 and 6 |
| CAP-07-BR-14 | A seasonal look MUST be on offer only on the days of its season, first and last included: Halloween October 1 to 31, Winter holidays December 1 to January 6, Spring March 1 to May 31, Summer June 1 to August 31, Fall September 1 to November 30, Winter December 1 to the last day of February. WHILE a holiday look and a season look are both in season, both MUST be on offer, the holiday look first and as the default look. The day is the calendar day in the CAP-07-CFG-02 time zone, for every visitor. A page MUST keep the default look it opened with, and the create form the looks it offered and the one picked, through loading and reconnecting, until the page is refreshed or left | Constraint | CAP-07-UC-01 step 1 |
| CAP-07-BR-15 | A season's end MUST NOT change a session that has its look, nor refuse a session created from a form that opened in season | Constraint | CAP-07-UC-01 step 4 |
| CAP-07-BR-16 | In Warp speed, names MUST keep flying by in the standard view, also when every current entrant's name fits: each then MUST fly past and come in again from far off within any CAP-07-CFG-01 (default 60 seconds) with no reveal and no winner showing, and MUST NOT be away longer than 2 seconds. When they don't all fit, CAP-07-BR-06 and BR-07 decide who shows. No name may start to fly out or in WHILE a reveal is playing, except as CAP-07-BR-07 allows; one already flying at the press MUST be in its place within 1 second, and MUST NOT be highlighted before it is. WHILE a winner is showing and every name fits, names MUST NOT fly out and in. Names MUST be readable over the stars, streaks included (CAP-07-BR-10). IF the person's device asks for reduced motion THEN names and stars MUST stay still | Constraint | CAP-03-UC-05 step 4 |

## Configuration Points

| Config ID | Name | Default Value | Valid Range | Configured By | Description |
|-----------|------|---------------|-------------|---------------|-------------|
| CAP-07-CFG-01 | Full turn of names | 60 seconds | 20–300 seconds | Deployment | Longest time for every name to come around when they don't all fit (CAP-07-BR-06) |
| CAP-07-CFG-02 | Season time zone | America/Chicago (US Central) | Any known time zone; an unknown one stops startup | Deployment | Whose calendar says what day it is for seasonal looks (CAP-07-BR-14) |

## Acceptance Criteria

| ID | Criterion |
|----|-----------|
| AC-07-01 | GIVEN March 15, WHEN the create form opens, THEN Spring is first and picked, followed by the ten year-round looks in the order of the UI table, and no other seasonal look is on offer |
| AC-07-02 | GIVEN the create form with "Holiday Party" typed and the keep setting switched off, WHEN the host picks Game show, THEN within 1 second the create page shows in Game show, and the name and setting are unchanged |
| AC-07-03 | GIVEN each look in turn, WHEN the host picks it and creates a session, THEN the host screen shows that look in the enlarged QR view and in the standard view |
| AC-07-04 | GIVEN a Prize balls session, WHEN a host tab refreshes or a second one opens, THEN it shows Prize balls |
| AC-07-05 | GIVEN a Game show session, WHEN a phone opens its join link, or types its join code on the home page, THEN the entry form shows in Game show, and so does the entered view after joining and after a refresh |
| AC-07-06 | GIVEN March 15 and any visitor, WHEN they open the home page, a link to a session that doesn't exist, an address with no page, or the error page, THEN it shows in Spring |
| AC-07-07 | GIVEN a live session, THEN the host screen offers no way to change the look |
| AC-07-08 | GIVEN Game show is picked and a 61-character name typed, WHEN the host chooses Create Session, THEN CAP-03-WARN-01 shows and Game show is still picked |
| AC-07-09 | GIVEN a create request naming a look that doesn't exist, or none, THEN the session has Spring on March 15 and Winter holidays on December 26 |
| AC-07-10 | GIVEN a session in each look with the same entrants and wins, THEN the eligible entrants, the length of the reveal and the controls shown are the same |
| AC-07-11 | GIVEN 500 entrants in each look on a 1280×720 screen in the standard view, WHEN 60 seconds pass with no draw, THEN every entrant's name has been shown, and none was smaller than 20 pixels or cut off, including a 30-character name |
| AC-07-12 | GIVEN a session with room for 500 entrants, 499 in it and names taking turns, WHEN Dee enters, THEN Dee's name shows within 2 seconds; WHEN Dee is removed, THEN it is gone within 2 seconds |
| AC-07-13 | GIVEN 500 entrants in a look, WHEN the draw picks someone whose name isn't on screen, and nobody enters or is removed, THEN the names on screen don't change during the reveal, and the winner's name shows in full when it lands |
| AC-07-14 | GIVEN a look, WHEN a reveal lands, THEN confetti falls once in every host tab and on the winner's phone; WHEN a host tab or that phone is then refreshed, THEN the winner shows and no confetti falls |
| AC-07-15 | GIVEN a Warp speed session with three entrants in the standard view, WHEN 60 seconds pass with no draw, THEN each name has flown past and come in again, and none was away longer than 2 seconds; WHEN a reveal is playing or a winner is showing, or on a device that asks for reduced motion, THEN no name starts to fly out or in, and with reduced motion the stars don't move; WHEN the host draws while a name is flying in, THEN it is in its place within 1 second and isn't highlighted before that |
| AC-07-16 | GIVEN a look showing Sam as the winner, WHEN Sam is removed or the host draws again, THEN Sam's winner display and its confetti clear |
| AC-07-17 | GIVEN a device that asks for reduced motion and a look, WHEN the host draws, THEN nothing falls, tumbles, drifts, sways, grows or travels, and the winner shows after CAP-05-CFG-01 |
| AC-07-18 | GIVEN each look on every page at 375 and 1280 pixels wide, THEN text meets NF-ACC-02's contrast, every control can be reached by keyboard, and nothing flashes more than three times a second during a draw |
| AC-07-19 | GIVEN each look in both host views, THEN the QR code is dark on white with a white margin and opens the join link when scanned |
| AC-07-20 | GIVEN a look with every place on the board taken and a reveal playing, WHEN Dee enters, THEN Dee's name shows within 2 seconds of the landing; WHEN someone else on the board is removed during the reveal, THEN their name goes within 2 seconds and the reveal still lands on its winner |
| AC-07-21 | GIVEN 500 entrants in each look on a 1280×720 screen with a winner showing, WHEN 60 seconds pass, THEN every other entrant's name has been shown, none behind the winner; WHEN Dee enters, THEN Dee's name shows within 2 seconds |
| AC-07-22 | GIVEN a phone in a Game show session, WHEN the host ends the session, THEN the phone shows CAP-03-WARN-04 in Game show; WHEN it is refreshed on March 15, THEN the page shows in Spring |
| AC-07-23 | GIVEN a look and a host tab that was disconnected during the landing, WHEN it reconnects, THEN it shows the winner and no confetti; GIVEN the winner's phone was disconnected, WHEN it next shows the win, THEN confetti falls once, and not again when the same phone opens the join link in a new tab |
| AC-07-24 | GIVEN December 26, WHEN the create form opens, THEN Winter holidays is first and picked, followed by Winter and then the year-round looks; and the home page, a link to a session that doesn't exist, an address with no page and the error page show in Winter holidays |
| AC-07-25 | GIVEN each season, THEN its look is on offer on its first and last day and not on the day before or after: Halloween October 1 and 31, not September 30 or November 1; Winter holidays December 1 and January 6, not November 30 or January 7; Spring March 1 and May 31, not the last day of February or June 1; Summer June 1 and August 31, not May 31 or September 1; Fall September 1 and November 30, not August 31 or December 1; Winter December 1 and the last day of February (February 29 in a leap year), not November 30 or March 1 |
| AC-07-26 | GIVEN 05:59 UTC on December 1 (11:59 PM Central on November 30), THEN Winter holidays is not on offer; GIVEN 06:00 UTC, THEN it is; GIVEN 04:59 UTC on June 1, THEN Summer is not on offer; GIVEN 05:00 UTC, THEN it is |
| AC-07-27 | GIVEN a Winter holidays session live at the end of January 6, WHEN January 7 begins and a phone joins or a host tab refreshes, THEN it still shows Winter holidays |
| AC-07-28 | GIVEN a create form opened on January 6 with Winter holidays picked, WHEN the page reconnects on January 7, THEN Winter holidays is still offered and picked; WHEN the host creates the session, THEN it has Winter holidays |
| AC-07-29 | GIVEN the home page open at the end of January 6, WHEN January 7 begins, THEN it stays in Winter holidays, also after a reconnect; WHEN it is refreshed, THEN it shows in Winter |
| AC-07-30 | GIVEN any day of the year, THEN exactly one season look is on offer; and the default look is Halloween from October 1 to 31, Winter holidays from December 1 to January 6, and that season look on every other day |
| AC-07-31 | GIVEN October 15, WHEN the create form opens, THEN Halloween is first and picked, and Fall is second and can be picked; and the home page shows in Halloween. GIVEN November 1, THEN Fall is first and picked, Halloween isn't on offer, and the home page shows in Fall |

## Traceability

**Business Rule → Acceptance Criteria:**

| Rule ID | Acceptance Criteria |
|---------|---------------------|
| CAP-07-BR-01 | AC-07-01, AC-07-09, AC-07-24, AC-07-31 |
| CAP-07-BR-02 | AC-07-02 |
| CAP-07-BR-03 | AC-07-03, AC-07-04, AC-07-05, AC-07-06, AC-07-24, AC-07-31 |
| CAP-07-BR-04 | AC-07-07 |
| CAP-07-BR-05 | AC-07-10 |
| CAP-07-BR-06 | AC-07-11 |
| CAP-07-BR-07 | AC-07-12, AC-07-13, AC-07-20 |
| CAP-07-BR-08 | AC-07-13 |
| CAP-07-BR-09 | AC-07-14, AC-07-16, AC-07-23 |
| CAP-07-BR-10 | AC-07-17, AC-07-18 |
| CAP-07-BR-11 | AC-07-19 |
| CAP-07-BR-12 | AC-07-21 |
| CAP-07-BR-13 | AC-07-22 |
| CAP-07-BR-14 | AC-07-01, AC-07-24, AC-07-25, AC-07-26, AC-07-28, AC-07-29, AC-07-30, AC-07-31 |
| CAP-07-BR-15 | AC-07-27, AC-07-28 |
| CAP-07-BR-16 | AC-07-15 |

**Use Case Flow → Acceptance Criteria:**

| Use Case | Flow | Acceptance Criteria |
|----------|------|---------------------|
| CAP-07-UC-01 | Primary Flow | AC-07-01, AC-07-02, AC-07-03, AC-07-24, AC-07-31 |
| CAP-07-UC-01 | 4.alt.1 | AC-07-08 |
| CAP-07-UC-01 | 4.exc.1 | AC-07-09 |

## Current vs. New Behavior

| Aspect | Current Behavior | New Behavior | Migration Notes |
|--------|------------------|--------------|-----------------|
| Look of a session | One look, navy and gold, for everything | The host picks one of ten, or one that is in season; the old look became Classic, and then Warp speed (DEC-24) | None: sessions don't outlive the deploy |
| Home page | Navy and gold | The holiday look in season, or the season look | None |
| Names on the drawing screen | Every name drifts by in the starfield | Names take turns when they don't all fit. In Warp speed they still fly by | None |

## Amendments to Other Capabilities

| Capability | Change |
|------------|--------|
| CAP-03 Host a Raffle Session | The create form has the look picker (CAP-03-UC-01 steps 2 and 3); CAP-03-IF-01 and CAP-03-AE-01 carry the look; the Create session and Host screen UI rows point here |
| CAP-04 Enter a Raffle | The entry form and entered view show in the session's look (UI rows) |
| CAP-05 Draw Winners | The reveal, highlight and overlay of CAP-05-BR-07 take the form the session's look gives them |
| CAP-06 Manage Entrants | The **Manage people** panel takes the look's colors; nothing it does changes |

## Key Decisions

| Decision ID | Decision | Rationale | Alternatives Considered |
|-------------|----------|-----------|-------------------------|
| CAP-07-DEC-01 | Four looks: Name stickers, Game show, Prize balls, and the look the site has today (stakeholder, 2026-12-26) | The site should be more fun, and a host whose event needs the plainer look keeps it | One new look replacing today's |
| CAP-07-DEC-02 | The host picks the look when starting the session, and it is fixed after that (stakeholder, 2026-12-26) | Keeps the host screen uncluttered | Changeable any time except during a draw |
| CAP-07-DEC-03 | The home page shows Name stickers, and so does the create page until another look is picked (stakeholder, 2026-12-26) | Visitors see a fun site from the first page | Keep today's look on the home page; a random look each visit |
| CAP-07-DEC-04 | Name stickers is picked when the form opens (stakeholder, 2026-12-26) | A host in a hurry still gets a fun look | Classic picked; nothing picked and a choice required |
| CAP-07-DEC-05 | When names don't all fit at a readable size they take turns, and the winner is still drawn from everyone (stakeholder, 2026-12-26) | Names stay readable from across the room, and everyone's comes around | Shrink to fit everyone; fall back to Classic for big crowds |
| CAP-07-DEC-06 | No sound (stakeholder, 2026-12-26) | Keeps this change to the looks; sound can be its own work later | A drumroll and cheer with a mute button |
| CAP-07-DEC-07 | Today's look is labeled **Classic** and stays as it is, with no confetti. Default chosen during spec writing (2026-12-26). Replaced by DEC-24 | It's kept for hosts who want the plainer look | Adding confetti to it |
| CAP-07-DEC-08 | Sizes and times: names at least 20 pixels (16 on small screens), and all names around within 60 seconds. Defaults chosen during spec writing (2026-12-26) | Gives "readable" and "take turns" something to test | None |
| CAP-07-DEC-09 | The session-created activity event records the look, and picking a look on the form records nothing. Default chosen during spec writing (2026-12-26) | Shows which looks get used, with nothing about any person | A separate event per pick |
| CAP-07-DEC-10 | Looks are their own capability. Default chosen during spec writing (2026-12-26) | Adding or changing a look shouldn't mean changing how sessions, entries or draws work | Spreading the rules over CAP-03 to CAP-05 |
| CAP-07-DEC-11 | While a winner shows, names keep taking turns around it (stakeholder, review round 1, 2026-12-26) | The winner can be up for most of an event; the screen stays lively and late arrivals still see their name | Pausing until the next draw; shrinking the winner to a corner after a few seconds |
| CAP-07-DEC-12 | During a reveal the board holds still: a new name waits for the landing if there's no free place. A page open when its session ends keeps the look until refreshed. Defaults chosen in review round 1 (2026-12-26) | Swapping names mid-reveal would look like part of the draw | Letting new names in during the reveal |
| CAP-07-DEC-13 | A tab with **Manage people** open has no time limit for names to come around. Default chosen while building (2026-12-26) | The panel covers half the board, is open only while the host uses it, and long names beside a winner can then need about 94 seconds | Smaller names while it is open; pausing turns |
| CAP-07-DEC-14 | Nine more looks: Arcade, Space launch, Carnival, Movie night, Campfire, Corkboard, and the seasonal Halloween, Winter holidays and Summer (stakeholder, 2026-12-26). Supersedes the count in DEC-01 | More themes for more kinds of event | Stopping at about six, so picking stays quick |
| CAP-07-DEC-15 | Seasonal looks show by themselves in season: Halloween October 1 to 31, Winter holidays December 1 to January 6, Summer June 1 to August 31 (stakeholder, 2026-12-26) | Nobody has to switch them on, and they feel special | Longer seasons; one seasonal look showing at all times |
| CAP-07-DEC-16 | The look in season is picked when the form opens, and the home page shows it (stakeholder, 2026-12-26). Amends DEC-03 and DEC-04; amended by DEC-21 for the days two are in season | The whole site joins the season | Keeping Name stickers picked; preselecting without changing the home page |
| CAP-07-DEC-17 | Seasons go by one time zone, US Central, for everyone. Default chosen during spec writing (2026-12-26) | The site is drawn before it knows a visitor's time zone, and a page that changed look after loading would be worse than being a few hours off | Each visitor's own time zone |
| CAP-07-DEC-18 | A session outlives its season, and so does an open form. Default chosen during spec writing (2026-12-26) | A look never changes under a live event (BR-04) | Falling back to Name stickers |
| CAP-07-DEC-19 | Winter holidays isn't tied to one religion or tradition. Default chosen during spec writing (2026-12-26) | It fits any December event | A Christmas look |
| CAP-07-DEC-20 | Every season has a look, and one is always in season: Spring, Fall and Winter join Summer (stakeholder, 2026-12-27). Amends DEC-15, and replaces Name stickers as the look when nothing is in season (DEC-03, DEC-04) | The site changes by itself all year | Name stickers between the seasonal looks |
| CAP-07-DEC-21 | A holiday look goes ahead of the season it falls in, and both can be picked (stakeholder, 2026-12-27) | The holiday gets its month, and a host who doesn't want it still gets the season. Amends DEC-16 | The holiday replacing the season; the season staying first |
| CAP-07-DEC-22 | Seasons go by calendar month, Winter being December to February (stakeholder, 2026-12-27) | It matches how people talk about seasons, and Summer keeps its dates | The solstices and equinoxes |
| CAP-07-DEC-23 | Spring is a garden of flowers, Fall is leaves in an orchard, and Winter is a snow day with nothing from a holiday in it (stakeholder, 2026-12-27) | Fall stays apart from Halloween, and Winter from Winter holidays | Kites, a pumpkin patch and a ski slope |
| CAP-07-DEC-24 | Classic becomes **Warp speed**: a calm flight through real stars that jumps to light speed on a draw (stakeholder, 2026-12-27). Replaces DEC-07, so every look is now a "fun look" as earlier decisions use the term, and the "🏆 <name> 🏆" overlay is gone | "Classic" said nothing to a new host, and the look felt flat beside the others | The names Starfield and Classic; constellations; a spinning galaxy; the old look with stars added |
| CAP-07-DEC-25 | In Warp speed names take turns, as in the other looks (stakeholder, 2026-12-27) | With every name in flight at once, a big crowd overlapped and many names were too small or faint to read | Everyone at once, as before |
| CAP-07-DEC-26 | A small crowd's names keep flying by too, but hold still in a reveal and around a winner. Default chosen during spec writing (2026-12-27) | The flight is the look; the draw and the winner should have the room's attention | Names staying put when they all fit |

## Open Questions

None.
