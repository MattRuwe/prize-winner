// The host screen's name display in every look (CAP-07; session-looks plan A4 to A8), which the specs call the
// starfield. Names are page elements filled with textContent, never markup (PR-SEC-08); looks.css and css/looks/<look>.css draw them. What differs by look is its shape, which
// js/looks/<look>.js puts in nameboard.shapes (more-looks plan B1); no code here names a look.
//
// - The board has places, all one size and big enough for every name at a readable size (CAP-07-BR-06), in the
//   part of the board that can be seen: not behind the rail, Manage people or the winner (BR-12).
// - When there are more names than places they take turns. nextTurn decides who is next, as a pure function;
//   the rest of this file measures and draws (plan A5).
// - Turns pause during a reveal, and the reveal lights only names already on the board, so nothing hints at
//   the winner (BR-07, BR-08). The board learns the winner from land().
window.nameboard = (function () {
    // One rule over every highlight change: at most one per 400 ms (CAP-05-BR-07, NF-ACC-02), and
    // a reveal that hears nothing stops highlighting after this grace.
    const SPACING_MS = 400;
    const LANDING_GRACE_MS = 1500;
    const CHANGE_LOG_SIZE = 50;

    const TICK_MS = 50;
    // CAP-07-BR-10: a place never changes more than once in this time, whatever the setting.
    const PLACE_REST_MS = 700;
    // CAP-07-BR-07: a new name goes ahead of the turns for this long after it enters.
    const NEW_NAME_MS = 2000;
    // Everyone comes around within this share of CAP-07-CFG-01, so a late timer doesn't break BR-06.
    const PACE = 0.95;
    // With only a few names waiting, still a turn this often, so the board stays lively.
    const SLOWEST_TURN_MS = 2500;
    // After the winner clears, wait for the next reveal's start before filling the room it leaves.
    const CLEAR_HOLD_MS = 600;
    // How long a name takes to come in and to go, unless the look's shape says otherwise.
    const ENTER_MS = 500;
    const LEAVE_MS = 260;
    const FLIGHT_LOG_SIZE = 200;

    /*
     * Each look's shape, by its data-look value. Sizes are at scale 1, in CSS pixels:
     *   width, height   one name's place. In a round shape the height follows the width.
     *   narrow          the width to fall back to when too few places fit.
     *   round           a ball: the lines of a name follow its edge. Otherwise a rectangle.
     *   wideCard        true: a round shape whose winner's card isn't a ball, so it takes a rectangle's room.
     *   band            height at the top of an item where no name goes. rise: height above an item, inside its row,
     *                   for something drawn over its top edge. Both 0 unless set.
     *   gap             between places. padX, padY: inside one, both sides together.
     *   font            the largest lettering. variants: how many colors (nb-v0 and up).
     *   order           how places fill: 'reading' (like a page), 'pile' (from the bottom), 'center' (from the middle).
     *   blanks          true: the places nobody has yet show as nb-blank.
     *   pointer         true: one nb-pointer element, moved to the lit name during a reveal (more-looks plan B5). It is as big as a
     *                   place (--place-w, --place-h) and sits on it; the look draws the hook, the lens or the light in it.
     *   countdown       true: one nb-count element, which says 3, 2 and 1 over the last three seconds of a reveal, by the
     *                   time that is left, so it is right in a tab opened late (CAP-05-BR-07).
     *   tilt            degrees the winner's card is turned.
     *   adorn(item, make)  adds the look's own elements to a name's item, before its text.
     *   region(area, winner)  where places may go: { x, y, width, height, top, bottom }, the last two the radius of round
     *                   top and bottom corners. The board with a small margin unless set. winner is the room the
     *                   winner's card takes, or null.
     *   scene(area, winner)  more sizes for the look's styles: { '--name': pixels }, set on the board.
     *   enterMs, leaveMs  how long the look's nb-in and nb-out animations last; 500 and 260 unless set. With enterMs a
     *                   reveal lights no name that is still on its way in. A place has --away-x and --away-y, the
     *                   direction from the middle of the board to it (a length of 1, or 0 in the middle), and --far, how
     *                   far away it is, so a name can come from there.
     *   flyBy           true: names keep going out and coming in again when they all fit too (CAP-07-BR-16).
     *   backdrop(canvas)  draws a moving background on a canvas behind the names (warp-speed plan D2). Returns
     *                     resize(width, height, center)  the board's size in CSS pixels, and the middle of what can be seen;
     *                     draw(ms)   one frame, ms after the last (0: the same moment again);
     *                     still()    the one frame for reduced motion, whatever was going on;
     *                     reveal(msLeft), land(), stop()  a reveal began, landed, or stopped with no winner.
     *                   The board runs the only loop, and none while nobody can see it or with reduced motion.
     */
    const shapes = {};
    const plainRegion = area => ({ x: area.x + 12, y: area.y + 12, width: area.width - 24, height: area.height - 26, top: 0, bottom: 0 });
    // With few names the places are bigger: the largest of these at which every name still has a place.
    const SCALES = [2.1, 1.85, 1.6, 1.4, 1.2, 1];
    const LINE_HEIGHT = 1.06;
    // Enough places for 500 names in 60 seconds with some to spare (plan A5).
    const ENOUGH_PLACES = 12;

    // ── Who shows next (pure) ───────────────────────────────────────────────────────────────────────

    /*
     * One step of taking turns (CAP-07-BR-06, BR-07). Pure: it changes nothing and reads no clock.
     *   names    every current name, in join order.
     *   places   [{ name, changedAt }]: the name in each place (null: free) and when that last changed.
     *   shownAt  Map of name -> { enteredAt, shownAt }: when the board first had the name, and when it was last
     *            on the board (null: never).
     *   clock    { now, fullTurnMs, turnedAt, pausedAt }: fullTurnMs is CAP-07-CFG-01; turnedAt is what the last
     *            call returned; pausedAt is when a reveal began, or null.
     * Returns { changes: [{ place, name }], turnedAt }. Times are milliseconds on any one clock.
     */
    function nextTurn(names, places, shownAt, clock) {
        const now = clock.now;
        const idle = { changes: [], turnedAt: now };
        if (places.length === 0) return idle;

        const onBoard = new Set();
        for (const place of places) if (place.name !== null) onBoard.add(place.name);
        const waiting = [];
        names.forEach(function (name, index) {
            if (onBoard.has(name)) return;
            const seen = shownAt.get(name) || { enteredAt: now, shownAt: null };
            const isNew = seen.shownAt === null;
            waiting.push({ name: name, index: index, enteredAt: seen.enteredAt, isNew: isNew, since: isNew ? seen.enteredAt : seen.shownAt });
        });
        if (waiting.length === 0) return idle;

        const paused = clock.pausedAt !== null && clock.pausedAt !== undefined;
        const changes = [];
        const free = [];
        const taken = [];
        places.forEach(function (place, index) {
            if (now - place.changedAt < PLACE_REST_MS) return;
            if (place.name === null) free.push(index);
            else taken.push(index);
        });
        taken.sort((a, b) => places[a].changedAt - places[b].changedAt || a - b);

        // New names first, the newest first of all (BR-07). One takes a free place, or the place of whoever has
        // shown longest among those who entered before it. In a pause only a free place, and only for a name
        // that entered during it.
        const jumping = waiting
            .filter(w => w.isNew && (paused ? w.enteredAt >= clock.pausedAt : now - w.enteredAt <= NEW_NAME_MS))
            .sort((a, b) => b.enteredAt - a.enteredAt || b.index - a.index);
        const placed = new Set();
        for (const w of jumping) {
            let place = free.shift();
            if (place === undefined) {
                if (paused) break;
                const at = taken.findIndex(function (index) {
                    const there = shownAt.get(places[index].name);
                    return !there || there.enteredAt < w.enteredAt;
                });
                if (at < 0) break;
                place = taken.splice(at, 1)[0];
            }
            changes.push({ place: place, name: w.name });
            placed.add(w.name);
        }
        if (paused) return { changes: changes, turnedAt: now };

        // Everyone else in turn: longest since shown goes next. Free places fill at once.
        const queue = waiting.filter(w => !placed.has(w.name)).sort((a, b) => a.since - b.since || a.index - b.index);
        while (queue.length > 0 && free.length > 0) changes.push({ place: free.shift(), name: queue.shift().name });
        if (queue.length === 0) return { changes: changes, turnedAt: now };

        // The time between turns: short enough that the k-th in line is up by its own deadline, for every k.
        const turn = clock.fullTurnMs * PACE;
        let step = Math.min(SLOWEST_TURN_MS, turn / queue.length);
        queue.forEach(function (w, k) {
            step = Math.min(step, (w.since + turn - now) / (k + 1));
        });
        step = Math.max(step, PLACE_REST_MS / places.length);

        const due = Math.floor((now - clock.turnedAt) / step);
        let done = 0;
        while (done < due && queue.length > 0 && taken.length > 0) {
            changes.push({ place: taken.shift(), name: queue.shift().name });
            done++;
        }
        return { changes: changes, turnedAt: done < due ? now : clock.turnedAt + due * step };
    }

    // ── State ───────────────────────────────────────────────────────────────────────────────────────

    let board = null, overlay = null, shape = null;
    let blanks, holder, probe;
    let pointer = null, countdown = null;
    let backdrop = null, backdropSize = '', frameRequest = null, drawnAt = 0, framesDrawn = 0;
    let fullTurnMs = 60000;
    let names = [];
    let seen = new Map();        // nextTurn's shownAt
    let slots = [];              // { name, changedAt, x, y, el, item, lines, color, flownAt, inPlaceAt }
    let flights = [];            // { name, startedAt, inPlaceAt }: the last names to come in, for tests
    let flewAt = -Infinity;      // when a name last flew by
    let middle = { x: 0, y: 0 }; // of the part of the board that can be seen
    let plan = null;             // the places as laid out: { places, width, height, scale, minFont }
    let geometryKey = '';
    let turnedAt = 0;
    let pausedAt = null;
    let holdUntil = -Infinity;
    let hadWinner = false;
    let timer = null;
    let liveLoops = 0, liveBackdrops = 0;
    let watchers = [];
    let widths = new Map();      // a piece of a name -> its width in ems

    let shown = null, desired = null, lastChangeAt = -Infinity, syncTimer = null, changes = [];
    let revealing = false, revealDraw = null, revealTimers = [];

    const now = () => performance.now();
    const calm = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    function make(className, parent) {
        const el = document.createElement('div');
        el.className = className;
        if (parent) parent.appendChild(el);
        return el;
    }

    // ── Fitting a name ──────────────────────────────────────────────────────────────────────────────

    // A name as the pieces a line can break between: words, and the parts after a hyphen.
    function piecesOf(name) {
        const pieces = [];
        name.split(' ').forEach(function (word, w) {
            (word.match(/[^-]+-*|-+/g) || []).forEach(function (text, i) {
                pieces.push({ text: text, space: w > 0 && i === 0 });
            });
        });
        return pieces;
    }

    const lettersOf = text => typeof Intl !== 'undefined' && Intl.Segmenter
        ? Array.from(new Intl.Segmenter().segment(text), s => s.segment)
        : Array.from(text);

    // Measures every piece not measured yet, in the look's own lettering, all in one layout. The probe's
    // lettering is 100 pixels, so a width over 100 is in ems. A space is what it adds between two letters.
    function measure(texts) {
        const missing = Array.from(new Set(texts)).filter(t => !widths.has(t));
        if (missing.length === 0) return;
        const add = function (text) {
            const span = document.createElement('span');
            span.textContent = text;
            probe.appendChild(span);
            return span;
        };
        const spans = missing.map(text => add(text === ' ' ? 'n n' : text));
        const pair = add('nn');
        spans.forEach(function (span, i) {
            const width = span.getBoundingClientRect().width - (missing[i] === ' ' ? pair.getBoundingClientRect().width : 0);
            widths.set(missing[i], width / 100);
        });
        probe.textContent = '';
    }

    function measureNames(list) {
        const pieces = list.flatMap(piecesOf).map(p => p.text);
        measure([' '].concat(pieces));
        // A piece too wide for a place breaks between letters, so those are measured too.
        const tight = (shape.narrow - shape.padX) * 0.5;
        measure(pieces.filter(t => widths.get(t) * 16 > tight).flatMap(lettersOf));
    }

    // The widths of the lines the name wraps to, or null when a word would have to break and breaking isn't
    // allowed.
    function linesOf(pieces, font, width, breaking) {
        const lines = [];
        let x = 0;
        for (const piece of pieces) {
            // The browser rounds lettering to its own grid, so a hair over what was measured.
            const w = widths.get(piece.text) * font * 1.015;
            const space = piece.space ? widths.get(' ') * font : 0;
            if (x > 0 && x + space + w <= width) {
                x += space + w;
                continue;
            }
            if (x > 0) {
                lines.push(x);
                x = 0;
            }
            if (w <= width) {
                x = w;
                continue;
            }
            if (!breaking) return null;
            for (const letter of lettersOf(piece.text)) {
                const lw = (widths.get(letter) || 1) * font * 1.03;
                if (x > 0 && x + lw > width) {
                    lines.push(x);
                    x = 0;
                }
                x += lw;
            }
        }
        lines.push(x);
        return lines;
    }

    // How wide a ball is this far above or below its middle.
    const chord = (across, away) => away * 2 >= across ? 0 : Math.sqrt(across * across - 4 * away * away);

    // The widths worth trying for n lines of text. In a ball: the block that touches it with its corners, then
    // one as wide as its middle line may be, if the lines above and below turn out shorter.
    function widthsFor(n, lineHeight, width, height, scale) {
        const pad = shape.padX * Math.max(1, scale);
        if (shape.round) {
            const middle = n % 2 === 1 ? lineHeight / 2 : lineHeight;
            return [chord(width - pad, n * lineHeight / 2) - 1, chord(width - pad, middle) - 1].filter(w => w > 0);
        }
        return n * lineHeight > height - (shape.band || 0) * scale - shape.padY ? [] : [width - pad - 1];
    }

    // Whether each line is inside the ball at its own height.
    function insideBall(lines, lineHeight, across) {
        return lines.every(function (w, i) {
            const top = (i - lines.length / 2) * lineHeight;
            return w <= chord(across, Math.max(Math.abs(top), Math.abs(top + lineHeight)));
        });
    }

    // The largest lettering at which the whole name shows in a place, or null when it can't at the smallest
    // readable size (CAP-07-BR-06). Words break only when there is no other way.
    function fit(name, width, height, scale, minFont, largest) {
        const pieces = piecesOf(name);
        const across = width - shape.padX * Math.max(1, scale);
        for (const breaking of [false, true]) {
            for (let font = breaking ? minFont : Math.max(minFont, Math.round(largest)); font >= minFont; font--) {
                const lineHeight = font * LINE_HEIGHT;
                for (let n = 1; n <= 12 && n * lineHeight < height; n++) {
                    for (const room of widthsFor(n, lineHeight, width, height, scale)) {
                        const lines = linesOf(pieces, font, room, breaking);
                        if (lines === null || lines.length > n) continue;
                        if (shape.round && !insideBall(lines, lineHeight, across)) continue;
                        return { font: font, width: Math.floor(room) + 1, lines: lines.length };
                    }
                }
            }
        }
        return null;
    }

    // ── Laying out the places ───────────────────────────────────────────────────────────────────────

    // The part of the board that can be seen, in the board's own coordinates (plan A5).
    function visiblePart(box) {
        let left = box.left, top = box.top;
        const right = box.right, bottom = box.bottom;
        const covers = [document.querySelector('.environment-banner'), document.querySelector('.manage-people'), document.querySelector('.rail')];
        for (const el of covers) {
            const r = el && el.getBoundingClientRect();
            if (!r || r.width === 0 || r.right <= left + 1 || r.left >= right || r.bottom <= top || r.top >= bottom) continue;
            if (r.right - left >= (right - left) * 0.9) top = Math.max(top, r.bottom);
            else left = Math.max(left, r.right);
        }
        // On a narrow screen the site's name sits over the board.
        if (box.left <= 1) top = Math.max(top, 48);
        return { x: left - box.left, y: top - box.top, width: Math.max(0, right - left), height: Math.max(0, bottom - top) };
    }

    // Puts the winner's card in the middle of what can be seen, at most 52% by 42% of it, with its name as
    // large as fits (plan A5; CAP-07-BR-08, BR-12). Returns the room it takes on the board, or null.
    function placeWinner(box, seenPart) {
        const card = overlay && overlay.querySelector('.winner-card');
        if (!card) return null;
        const narrow = box.left <= 1;
        const ball = shape.round && !shape.wideCard;
        const area = narrow ? { x: 0, y: 0, width: window.innerWidth, height: window.innerHeight } : seenPart;
        // A tilted card is a little smaller than the room it takes.
        const tilt = Math.sin((shape.tilt || 0) * Math.PI / 180);
        // On a phone it is over the page, so it is small enough to leave the QR code clear.
        let maxHeight = area.height * (narrow ? ball ? 0.32 : 0.26 : 0.42);
        // A little smaller in a thin dome (Manage people open), so two rows of balls fit above it and below.
        let maxWidth = area.width * (narrow ? 0.8 : ball && area.width < 480 ? 0.46 : 0.52);
        maxWidth -= tilt * maxHeight;
        maxHeight -= tilt * maxWidth;
        if (ball) maxWidth = maxHeight = Math.min(maxWidth, maxHeight);

        const centerX = area.x + area.width / 2 + (narrow ? 0 : box.left);
        const centerY = box.top + area.y + area.height / 2;
        overlay.style.setProperty('--winner-x', centerX + 'px');
        overlay.style.setProperty('--winner-y', centerY + 'px');
        overlay.style.setProperty('--winner-width', Math.floor(maxWidth) + 'px');
        overlay.style.setProperty('--winner-height', Math.floor(maxHeight) + 'px');
        overlay.style.setProperty('--winner-unit', Math.max(5, Math.min(maxHeight / 30, maxWidth / 40)) + 'px');

        const name = card.querySelector('.winner-name');
        const body = card.querySelector('.winner-body');
        // The words' own box too: a long word can run into the margin beside it without widening the name.
        const words = name.firstElementChild;
        const fits = () => name.scrollWidth <= name.clientWidth + 1 && words.scrollWidth <= words.clientWidth + 1
            && (ball ? roundFits(card, body, name) : card.offsetHeight <= maxHeight + 1);
        // Words stay whole when that leaves lettering big enough to read; otherwise they break.
        const largest = Math.round(Math.min(130, maxHeight * 0.36));
        sizing: for (const [wrap, smallest] of [['normal', 22], ['anywhere', 12]]) {
            name.style.overflowWrap = wrap;
            for (let size = largest; size >= smallest; size -= size > 60 ? 4 : 2) {
                name.style.fontSize = size + 'px';
                if (fits()) break sizing;
            }
        }

        if (narrow) {
            const top = window.innerHeight - 24 - card.offsetHeight;
            return { x: centerX - card.offsetWidth / 2 - box.left, y: top - box.top, width: card.offsetWidth, height: card.offsetHeight };
        }
        const width = card.offsetWidth + tilt * card.offsetHeight;
        const height = card.offsetHeight + tilt * card.offsetWidth;
        return { x: centerX - box.left - width / 2, y: centerY - box.top - height / 2, width: width, height: height };
    }

    // In the round winner ball the name's corners and the words above it stay inside the ball. Offsets are the
    // card's own, at rest: it may still be popping in.
    function roundFits(card, body, name) {
        const radius = card.offsetWidth / 2;
        const inside = radius * 0.9;
        const top = radius - body.offsetHeight / 2;
        const nameTop = top + name.offsetTop - body.offsetTop;
        const far = Math.max(Math.abs(nameTop - radius), Math.abs(nameTop + name.offsetHeight - radius));
        // The widest line. A wrapped block is as wide as its room, whatever its lines are.
        const lines = document.createRange();
        lines.selectNodeContents(name.firstElementChild);
        const popping = card.getBoundingClientRect().width / card.offsetWidth || 1;
        const half = Math.max(...Array.from(lines.getClientRects(), r => r.width)) / popping / 2;
        return body.offsetHeight <= inside * 2 * 0.95 && half * half + far * far <= inside * inside;
    }

    // The free stretches of one row, clear of the winner and of the dome's round corners.
    function stretches(region, y, height, winner, gap) {
        let left = region.x, right = region.x + region.width;
        const r = height / 2;
        const above = y + r - region.y, below = region.y + region.height - (y + r);
        for (const [radius, depth] of [[region.top, above], [region.bottom, below]]) {
            if (depth >= radius || radius <= r) continue;
            const reach = Math.sqrt(Math.max(0, (radius - r) * (radius - r) - (radius - depth) * (radius - depth)));
            left = Math.max(left, region.x + radius - reach - r);
            right = Math.min(right, region.x + region.width - radius + reach + r);
        }
        if (!winner || y >= winner.y + winner.height + gap || y + height + gap <= winner.y) return [[left, right]];
        return [[left, Math.min(right, winner.x - gap)], [Math.max(left, winner.x + winner.width + gap), right]];
    }

    // As many rows as fit between two heights, spread evenly.
    function rowsIn(from, to, height, gap) {
        const count = Math.max(0, Math.floor((to - from + gap) / (height + gap)));
        const between = (to - from - count * height) / (count + 1);
        return Array.from({ length: count }, (_, i) => from + between + i * (height + between));
    }

    // Every place of this size that fits (CAP-07-BR-06, BR-12): rows evenly down the board, or packed above,
    // beside and below the winner, whichever holds more.
    function placesOf(region, width, height, winner, gap) {
        const bottom = region.y + region.height;
        const options = [rowsIn(region.y, bottom, height, gap)];
        if (winner) {
            const above = rowsIn(region.y, winner.y - gap, height, gap);
            const below = rowsIn(winner.y + winner.height + gap, bottom, height, gap);
            const from = above.length ? above[above.length - 1] + height + gap : region.y;
            const to = below.length ? below[0] - gap : bottom;
            options.push(above.concat(rowsIn(from, to, height, gap), below));
        }
        let best = [];
        for (const rows of options) {
            const found = [];
            rows.forEach(function (y, row) {
                for (const [start, end] of stretches(region, y, height, winner, gap)) {
                    const long = end - start;
                    let count = Math.max(0, Math.floor((long + gap) / (width + gap)));
                    // Balls sit in each other's gaps, like a real pile.
                    if (shape.round && !winner && row % 2 === 1 && count > 4) count--;
                    const between = Math.min((long - count * width) / (count + 1), width * 0.45);
                    const first = start + (long - count * width - (count - 1) * between) / 2;
                    for (let i = 0; i < count; i++) found.push({ x: first + i * (width + between), y: y });
                }
            });
            if (found.length > best.length) best = found;
        }
        return best;
    }

    // The order the places fill in: like a page, from the bottom, or from the middle.
    function inOrder(places, region, width, height) {
        const cx = region.x + region.width / 2, cy = region.y + region.height / 2;
        const across = p => Math.abs(p.x + width / 2 - cx);
        const away = p => Math.hypot(across(p), (p.y + height / 2 - cy) * 1.3);
        places.sort({
            reading: (a, b) => a.y - b.y || a.x - b.x,
            pile: (a, b) => b.y - a.y || across(a) - across(b),
            center: (a, b) => away(a) - away(b),
        }[shape.order]);
    }

    // A few names take the middle of the board, or the bottom of a pile, in rows as even as they go.
    function gather(places, count, region, height) {
        const rows = [];
        for (const place of places) {
            const row = rows.find(r => Math.abs(r[0].y - place.y) < 1);
            if (row) row.push(place);
            else rows.push([place]);
        }
        // A pile starts at the bottom; elsewhere the widest rows are all alike.
        const pile = shape.order === 'pile';
        if (pile) rows.reverse();
        let needed = 0;
        for (let room = 0; room < count; needed++) room += rows[needed].length;
        const between = (region.height - needed * height) / (needed + 1);
        const gathered = [];
        let left = count;
        for (let i = 0; i < needed; i++) {
            const row = rows[i];
            const take = Math.min(row.length, Math.max(Math.ceil(left / (needed - i)), left - rows.slice(i + 1, needed).reduce((n, r) => n + r.length, 0)));
            left -= take;
            const step = row.length > 1 ? row[1].x - row[0].x : 0;
            const first = (row[0].x + row[row.length - 1].x) / 2 - step * (take - 1) / 2;
            const y = pile ? row[0].y : region.y + between + i * (height + between);
            for (let n = 0; n < take; n++) gathered.push({ x: first + n * step, y: y });
        }
        return gathered;
    }

    // An item's row: the item and the room above it.
    const riseOf = scale => (shape.rise || 0) * scale;

    function planPlaces(area, winner) {
        // CAP-07-BR-06: 20 pixels on a screen 1280×720 or larger, 16 on a smaller one.
        const large = (window.screen.width >= 1280 && window.screen.height >= 720) || (window.innerWidth >= 1280 && window.innerHeight >= 720);
        const minFont = large ? 20 : 16;
        const base = large ? Math.max(1, Math.min(1.8, 1 + (Math.min(area.width / 845, area.height / 720) - 1) * 0.5)) : 0.8;
        const region = (shape.region || plainRegion)(area, winner);
        const sizes = SCALES.map(s => [shape.width, s * base]);
        if (shape.narrow < shape.width) sizes.push([shape.narrow, base]);

        // An empty board is drawn as if a dozen people were about to come.
        const wanted = names.length || 12;
        let best = null;
        for (const [acrossAtOne, scale] of sizes) {
            let width = acrossAtOne * scale;
            let height = shape.round ? width : shape.height * scale;
            // Taller (a ball: bigger all round) until the longest name fits at the smallest readable size.
            for (let grown = 0; grown < 40 && names.some(n => fit(n, width, height, scale, minFont, minFont) === null); grown++) {
                height += 8;
                if (shape.round) width += 8;
            }
            const places = placesOf(region, width, height + riseOf(scale), winner, shape.gap);
            const option = { places: places, width: width, height: height, scale: scale, minFont: minFont };
            const usual = acrossAtOne === shape.width && scale === base;
            if (places.length >= wanted || (usual && places.length >= ENOUGH_PLACES)) {
                best = option;
                break;
            }
            if (best === null || places.length > best.places.length) best = option;
        }
        // A board that shows its free places shows them all.
        const few = names.length || (shape.round ? 8 : 5);
        const rise = riseOf(best.scale);
        if (!winner && !shape.blanks && few < best.places.length) best.places = gather(best.places, few, region, best.height + rise);
        best.places = best.places.map(p => ({ x: p.x, y: p.y + rise }));
        inOrder(best.places, region, best.width, best.height);
        return best;
    }

    // ── Drawing ─────────────────────────────────────────────────────────────────────────────────────

    // One of the colors the board has least of, so no color takes over.
    function nextColor() {
        const used = new Array(shape.variants).fill(0);
        for (const el of board.querySelectorAll('.nb-item:not(.nb-out)')) used[Number(/nb-v(\d)/.exec(el.className)[1])]++;
        const least = Math.min(...used);
        const free = used.flatMap((n, color) => n === least ? [color] : []);
        return free[Math.floor(Math.random() * free.length)];
    }

    function newItem(name, color) {
        const item = make('nb-item nb-v' + color);
        if (shape.adorn) shape.adorn(item, make);
        make('nb-text', make('nb-box', item)).textContent = name;
        return item;
    }

    function dress(slot) {
        slot.item.style.width = plan.width + 'px';
        slot.item.style.height = plan.height + 'px';
        slot.item.style.fontSize = 10 * plan.scale + 'px';
        const text = slot.item.querySelector('.nb-text');
        const best = fit(slot.name, plan.width, plan.height, plan.scale, plan.minFont, shape.font * plan.scale)
            || { font: plan.minFont, width: plan.width - shape.padX };
        text.style.fontSize = best.font + 'px';
        text.style.width = best.width + 'px';
        slot.lines = best.lines;
        light(slot);
    }

    function light(slot) {
        if (!slot.item) return;
        const on = shown !== null && shown.name === slot.name;
        slot.item.classList.toggle('nb-lit', on);
        slot.el.classList.toggle('nb-front', on);
    }

    // Moves the look's pointer to the name a reveal has lit. It says nothing the highlight doesn't, and it never goes to the
    // winner (CAP-07-BR-08).
    function point() {
        if (!pointer) return;
        const slot = shown !== null && shown.kind === 'cycle' ? slots.find(s => s.name === shown.name) : undefined;
        if (slot === undefined) {
            pointer.classList.remove('nb-pointing');
            return;
        }
        // It appears on the first name instead of crossing the board from where it last was.
        const appears = !pointer.classList.contains('nb-pointing');
        if (appears) pointer.style.transition = 'none';
        for (const [name, value] of [['--at-x', slot.x], ['--at-y', slot.y], ['--place-w', plan.width], ['--place-h', plan.height]]) {
            pointer.style.setProperty(name, value + 'px');
        }
        if (appears) {
            pointer.getBoundingClientRect();
            pointer.style.transition = '';
        }
        pointer.classList.add('nb-pointing');
    }

    // color: the one it had, when the same name comes in again.
    function put(slot, name, color) {
        take(slot);
        slot.name = name;
        slot.color = color === undefined ? nextColor() : color;
        slot.flownAt = now();
        slot.inPlaceAt = shape.enterMs && !calm() ? slot.flownAt + shape.enterMs : slot.flownAt;
        const flight = { name: name, startedAt: slot.flownAt, inPlaceAt: null };
        flights.push(flight);
        if (flights.length > FLIGHT_LOG_SIZE) flights.shift();
        const item = slot.item = newItem(name, slot.color);
        item.classList.add('nb-in');
        setTimeout(function () {
            item.classList.remove('nb-in');
            if (slot.item === item) flight.inPlaceAt = now();
        }, shape.enterMs || ENTER_MS);
        slot.el.appendChild(slot.item);
        dress(slot);
    }

    // Takes the name out of its place. It plays its way out, already gone as far as the board is concerned.
    function take(slot) {
        const item = slot.item;
        slot.name = null;
        slot.item = null;
        if (!item) return;
        if (calm()) {
            item.remove();
            return;
        }
        item.classList.add('nb-out');
        setTimeout(() => item.remove(), shape.leaveMs || LEAVE_MS);
    }

    function moveTo(slot, place, index) {
        slot.x = place.x;
        slot.y = place.y;
        slot.el.style.transform = 'translate(' + place.x.toFixed(1) + 'px,' + place.y.toFixed(1) + 'px)';
        const across = place.x + plan.width / 2 - middle.x, down = place.y + plan.height / 2 - middle.y;
        const far = Math.hypot(across, down);
        slot.el.style.setProperty('--away-x', far < 1 ? 0 : (across / far).toFixed(3));
        slot.el.style.setProperty('--away-y', far < 1 ? 0 : (down / far).toFixed(3));
        slot.el.style.setProperty('--far', far.toFixed(1) + 'px');
        slot.el.style.setProperty('--tilt', ((index * 7) % 9) - 4 + 'deg');
        slot.el.style.setProperty('--beat', -((index * 0.61) % 3.2).toFixed(2) + 's');
    }

    function newSlot() {
        return { name: null, changedAt: -Infinity, x: 0, y: 0, el: make('nb-place', holder), item: null, color: 0, flownAt: -Infinity, inPlaceAt: -Infinity };
    }

    // Lays the board out again and moves the names showing to their new places. When there are fewer places,
    // the names shown longest give theirs up and wait for their next turn.
    function layout(area, winner) {
        plan = planPlaces(area, winner);
        middle = middleOf(area);
        const at = now();
        const count = plan.places.length;
        const staying = slots.filter(s => s.name !== null).sort((a, b) => b.changedAt - a.changedAt);
        for (const slot of staying.splice(count)) {
            seen.get(slot.name).shownAt = at;
            slot.name = null;
        }
        const next = new Array(count).fill(null);
        const moving = [];
        slots.forEach(function (slot, i) {
            if (slot.name === null) slot.el.remove();
            else if (i < count) next[i] = slot;
            else moving.push(slot);
        });
        for (let i = 0; i < count; i++) {
            next[i] = next[i] || moving.shift() || newSlot();
            moveTo(next[i], plan.places[i], i);
            if (next[i].name !== null) dress(next[i]);
        }
        slots = next;
        drawScene(area, winner);
    }

    // What the look draws around the names: its styles place it by these.
    function drawScene(area, winner) {
        const sizes = {
            '--seen-x': area.x, '--seen-y': area.y, '--seen-width': area.width, '--seen-height': area.height,
            ...(shape.scene ? shape.scene(area, winner) : {}),
        };
        for (const key of Object.keys(sizes)) board.style.setProperty(key, sizes[key] + 'px');
        board.classList.toggle('nb-tiny', area.width < 150 || area.height < 150);
        blanks.textContent = '';
        // Before anyone has entered, a few items wait with no name on them.
        const waiting = shape.blanks || names.length === 0 ? plan.places : [];
        for (const [i, place] of waiting.entries()) {
            const blank = shape.blanks ? make('nb-blank') : newItem('', nextColor());
            blanks.appendChild(blank);
            blank.classList.add('nb-waiting');
            blank.style.fontSize = 10 * plan.scale + 'px';
            blank.style.setProperty('--tilt', (i * 7) % 9 - 4 + 'deg');
            blank.style.setProperty('--beat', -((i * 0.61) % 3.2).toFixed(2) + 's');
            blank.style.left = place.x + 'px';
            blank.style.top = place.y + 'px';
            blank.style.width = plan.width + 'px';
            blank.style.height = plan.height + 'px';
        }
    }

    // Measures the page again and lays the board out when anything it depends on has changed (plan A5):
    // the board, the rail, Manage people, the winner, the number of names.
    function refresh(force) {
        if (!board || !board.isConnected) return;
        const box = board.getBoundingClientRect();
        const area = visiblePart(box);
        sizeBackdrop(box, area);
        const card = overlay ? overlay.querySelector('.winner-card') : null;
        // CAP-07-BR-07: the board holds still in a reveal, whatever moves on the page. The page can show the winner's
        // card a moment before land() is called: the card takes its place, and the names make room at the landing.
        if (revealing) {
            if (card !== null) placeWinner(box, area);
            return;
        }
        const key = [area.x, area.y, area.width, area.height, window.innerWidth, window.innerHeight].map(Math.round).join()
            + '|' + (card ? overlay.textContent : '');
        if (!force && key === geometryKey) return;
        geometryKey = key;
        if (hadWinner && card === null) holdUntil = now() + CLEAR_HOLD_MS;
        hadWinner = card !== null;
        layout(area, placeWinner(box, area));
    }

    // ── The moving background (warp-speed plan D2) ──────────────────────────────────────────────────

    const middleOf = area => ({ x: area.x + area.width / 2, y: area.y + area.height / 2 });
    const canBeSeen = () => !document.hidden && getComputedStyle(board).visibility !== 'hidden';

    // A new size empties the canvas, so it is drawn again at once.
    function redraw() {
        if (calm()) backdrop.still();
        else backdrop.draw(0);
    }

    function sizeBackdrop(box, area) {
        if (!backdrop) return;
        const center = middleOf(area);
        const size = [box.width, box.height, center.x, center.y].map(Math.round).join();
        if (size === backdropSize) return;
        backdropSize = size;
        backdrop.resize(box.width, box.height, center);
        redraw();
    }

    function drawFrame(at) {
        frameRequest = requestAnimationFrame(drawFrame);
        backdrop.draw(Math.max(0, at - drawnAt));
        drawnAt = at;
        framesDrawn++;
    }

    function stopBackdrop() {
        if (frameRequest === null) return;
        cancelAnimationFrame(frameRequest);
        frameRequest = null;
        liveBackdrops--;
    }

    // Starts or stops the one loop: none while nobody can see it, or with reduced motion (CAP-07-BR-10).
    function runBackdrop() {
        if (!backdrop) return;
        const moving = !calm() && canBeSeen();
        if (!moving) {
            stopBackdrop();
        } else if (frameRequest === null) {
            drawnAt = now();
            liveBackdrops++;
            frameRequest = requestAnimationFrame(drawFrame);
        }
    }

    // With reduced motion a reveal lights names and nothing else.
    function tellBackdrop(what, value) {
        if (backdrop && !calm()) backdrop[what](value);
    }

    // The device's setting changed while the page is open.
    function motionChanged() {
        if (!backdrop) return;
        runBackdrop();
        if (calm()) backdrop.still();
    }

    // ── Taking turns ────────────────────────────────────────────────────────────────────────────────

    // Turns pause during a reveal (CAP-07-BR-07) and while nobody can see the board.
    function setPause() {
        if (!board) return;
        runBackdrop();
        const pause = revealing || !canBeSeen();
        const at = now();
        if (pause && pausedAt === null) {
            pausedAt = at;
        } else if (!pause && pausedAt !== null) {
            // Time stood still: nobody lost any of their wait, and whoever entered meanwhile is new now.
            const away = at - pausedAt;
            const onBoard = new Set(slots.map(s => s.name));
            seen.forEach(function (record, name) {
                if (onBoard.has(name)) return;
                if (record.shownAt !== null) record.shownAt += away;
                else record.enteredAt = record.enteredAt >= pausedAt ? at : record.enteredAt + away;
            });
            turnedAt = at;
            pausedAt = null;
            refresh(true);
        }
    }

    function tick() {
        if (!board || !board.isConnected) return;
        setPause();
        refresh(false);
        const at = now();
        if (pausedAt === null && at < holdUntil) return;
        const turn = nextTurn(names, slots, seen, { now: at, fullTurnMs: fullTurnMs, turnedAt: turnedAt, pausedAt: pausedAt });
        turnedAt = turn.turnedAt;
        for (const change of turn.changes) {
            const slot = slots[change.place];
            // A long name that enters during a reveal may need bigger places, which wait for the landing.
            if (fit(change.name, plan.width, plan.height, plan.scale, plan.minFont, plan.minFont) === null) continue;
            if (slot.name !== null) seen.get(slot.name).shownAt = at;
            put(slot, change.name);
            slot.changedAt = at;
            seen.get(change.name).shownAt = at;
        }
        flyBy(at);
    }

    // CAP-07-BR-16: when everyone fits, the name in its place longest goes by and at the same moment comes in again from
    // far off, to the same place. As far as the turns are concerned it never left. Not in a reveal, nor around a winner.
    function flyBy(at) {
        const on = slots.filter(s => s.name !== null);
        if (!shape.flyBy || on.length === 0 || on.length < names.length || pausedAt !== null || calm()
            || hadWinner || (desired !== null && desired.kind === 'winner')) {
            flewAt = at;
            return;
        }
        // Everyone goes around within CAP-07-CFG-01.
        if (at - flewAt < Math.min(SLOWEST_TURN_MS, fullTurnMs * PACE / on.length)) return;
        flewAt = at;
        const slot = on.reduce((first, s) => s.flownAt < first.flownAt ? s : first);
        put(slot, slot.name, slot.color);
        // It has just come in, so its place rests like any other (PLACE_REST_MS).
        slot.changedAt = at;
    }

    // ── The highlight ───────────────────────────────────────────────────────────────────────────────

    function sameHighlight(a, b) {
        return a === b || (a !== null && b !== null && a.name === b.name && a.kind === b.kind);
    }

    function sync() {
        if (syncTimer !== null || sameHighlight(shown, desired)) return;
        const wait = lastChangeAt + SPACING_MS - now();
        if (wait > 0) {
            syncTimer = setTimeout(function () {
                syncTimer = null;
                sync();
            }, wait);
            return;
        }
        shown = desired;
        lastChangeAt = now();
        changes.push(lastChangeAt);
        if (changes.length > CHANGE_LOG_SIZE) changes.shift();
        slots.forEach(light);
        point();
    }

    function highlight(next) {
        desired = next;
        sync();
    }

    function cancelRevealTimers() {
        revealTimers.forEach(clearTimeout);
        revealTimers = [];
        if (countdown) countdown.textContent = '';
    }

    function endReveal() {
        cancelRevealTimers();
        revealing = false;
        revealDraw = null;
        if (board) board.classList.remove('nb-revealing');
        setPause();
    }

    // CAP-07-BR-08: only names already on the board, chosen at random, never the one already lit. In a look with a flight in,
    // only names that have arrived (CAP-07-BR-16).
    function step() {
        const at = now();
        const on = slots.filter(s => s.name !== null && s.inPlaceAt <= at).map(s => s.name);
        if (!revealing || on.length === 0) return;
        let pick = on[Math.floor(Math.random() * on.length)];
        if (on.length > 1 && desired !== null && pick === desired.name) pick = on[(on.indexOf(pick) + 1) % on.length];
        highlight({ name: pick, kind: 'cycle' });
    }

    // Steps counted back from the end: the last is at least 400 ms before the landing.
    function scheduleReveal(durationMs) {
        cancelRevealTimers();
        const start = now();
        const end = start + Math.max(0, durationMs);
        const earliest = Math.max(start, lastChangeAt + SPACING_MS) + SPACING_MS;
        for (let at = end - SPACING_MS; at >= earliest; at -= SPACING_MS) revealTimers.push(setTimeout(step, at - start));
        if (countdown) {
            // The call comes a little after the reveal starts, so a 3-second one has a hair under 3 seconds left: the
            // number that is due shows at once, and each one after it on its second.
            const due = Math.ceil((end - start) / 1000);
            if (due >= 1 && due <= 3) countdown.textContent = String(due);
            for (let left = Math.min(3, due - 1); left > 0; left--) {
                revealTimers.push(setTimeout(() => { countdown.textContent = String(left); }, end - left * 1000 - start));
            }
        }
        revealTimers.push(setTimeout(function () {
            endReveal();
            tellBackdrop('stop');
            highlight(null);
        }, end - start + LANDING_GRACE_MS));
        tellBackdrop('reveal', durationMs);
    }

    function listen(target, type, handler, options) {
        target.addEventListener(type, handler, options);
        watchers.push(() => target.removeEventListener(type, handler, options));
    }

    const api = {
        // js/looks/<look>.js puts its look's shape here; App.razor loads those files right after this one.
        shapes: shapes,

        // options: { look, overlayId, fullTurnSeconds }: the page's data-look value, the winner overlay's id
        // and CAP-07-CFG-01.
        init: function (boardId, options) {
            // Whatever ran before (an earlier circuit's board) stops first, so a circuit resume leaves one loop.
            api.destroy();
            const el = document.getElementById(boardId);
            if (!el || !shapes[options.look]) return;
            board = el;
            shape = shapes[options.look];
            overlay = document.getElementById(options.overlayId);
            fullTurnMs = options.fullTurnSeconds * 1000;

            board.textContent = '';
            const decor = make('nb-decor', board);
            for (let i = 1; i <= 4; i++) make('nb-decor-' + i, decor);
            if (shape.backdrop) {
                const canvas = document.createElement('canvas');
                canvas.className = 'nb-backdrop';
                board.appendChild(canvas);
                backdrop = shape.backdrop(canvas);
            }
            blanks = make('nb-blanks', board);
            holder = make('nb-places', board);
            pointer = shape.pointer ? make('nb-pointer', board) : null;
            countdown = shape.countdown ? make('nb-count', board) : null;
            probe = make('nb-text nb-probe', board);
            turnedAt = now();
            liveLoops++;
            timer = setInterval(tick, TICK_MS);

            const resized = new ResizeObserver(() => refresh(false));
            resized.observe(board);
            watchers.push(() => resized.disconnect());
            if (overlay) {
                const changed = new MutationObserver(() => refresh(true));
                changed.observe(overlay, { childList: true, characterData: true, subtree: true });
                watchers.push(() => changed.disconnect());
            }
            listen(window, 'scroll', () => refresh(false), { passive: true });
            listen(document, 'visibilitychange', setPause);
            listen(window.matchMedia('(prefers-reduced-motion: reduce)'), 'change', motionChanged);
            // The lettering may arrive after the names, and it decides what fits.
            listen(document.fonts, 'loadingdone', function () {
                widths.clear();
                measureNames(names);
                refresh(true);
            });
            measureNames([]);
            refresh(true);
            // A board that opens out of sight (the enlarged QR view) is paused before its names come, so they get their places.
            setPause();
        },

        // Every current name, in join order. A removed name goes at once, in a reveal too (CAP-07-BR-07).
        updateNames: function (list) {
            if (!board) return;
            const at = now();
            const current = new Set(list);
            for (const slot of slots) {
                if (slot.name === null || current.has(slot.name)) continue;
                take(slot);
                slot.changedAt = at;
            }
            for (const name of Array.from(seen.keys())) if (!current.has(name)) seen.delete(name);
            for (const name of current) if (!seen.has(name)) seen.set(name, { enteredAt: at, shownAt: null });
            const changed = current.size !== names.length || names.some(name => !current.has(name));
            names = Array.from(current);
            measureNames(names);
            // A name that goes during a reveal takes the pointer with it.
            if (revealing) point();
            // In a reveal the board holds still; it is laid out for the new names when turns go on.
            if (changed && !revealing) refresh(true);
            tick();
        },

        // CAP-05-UC-01 steps 4 and 5. The same draw again (a replay after a reconnect) keeps going.
        startReveal: function (durationMs, drawNumber) {
            if (!board) return;
            if (revealing && revealDraw === drawNumber) {
                scheduleReveal(durationMs);
                return;
            }
            revealing = true;
            revealDraw = drawNumber;
            setPause();
            board.classList.add('nb-revealing');
            highlight(null);
            scheduleReveal(durationMs);
        },

        // CAP-05-UC-01 step 6. The overlay shows the winner; here its name lights up if it is on the board.
        land: function (winnerName) {
            endReveal();
            tellBackdrop('land');
            highlight({ name: winnerName, kind: 'winner' });
        },

        // CAP-05-UC-01 5.exc.2: a reveal the server stopped.
        stopReveal: function () {
            endReveal();
            tellBackdrop('stop');
            highlight(null);
        },

        // CAP-05-UC-03 step 2: the shown winner was removed.
        clearWinner: function () {
            if (desired !== null && desired.kind === 'winner') highlight(null);
        },

        destroy: function () {
            if (timer !== null) {
                clearInterval(timer);
                timer = null;
                liveLoops--;
            }
            watchers.forEach(stop => stop());
            watchers = [];
            stopBackdrop();
            backdrop = null;
            backdropSize = '';
            framesDrawn = 0;
            if (board) {
                board.textContent = '';
                board.classList.remove('nb-revealing');
            }
            board = null;
            overlay = null;
            endReveal();
            pointer = null;
            countdown = null;
            if (syncTimer !== null) {
                clearTimeout(syncTimer);
                syncTimer = null;
            }
            shown = null;
            desired = null;
            lastChangeAt = -Infinity;
            changes = [];
            names = [];
            seen = new Map();
            slots = [];
            flights = [];
            flewAt = -Infinity;
            plan = null;
            widths = new Map();
            geometryKey = '';
            pausedAt = null;
            holdUntil = -Infinity;
            hadWinner = false;
        },

        nextTurn: nextTurn,

        // ── For tests only: read, never change ──────────────────────────────────────────────────────

        // The names on the board now; allNames is everyone (plan A5).
        currentNames: () => slots.filter(s => s.name !== null).map(s => s.name),
        allNames: () => names.slice(),

        // Every place, taken or free, in the window's coordinates.
        places: function () {
            if (!plan) return [];
            const box = board.getBoundingClientRect();
            return slots.map(s => ({ name: s.name, left: box.left + s.x, top: box.top + s.y, width: plan.width, height: plan.height }));
        },

        // Each name on the board as the browser laid it out: its lettering in pixels, the text's box at rest,
        // and whether all of it is inside its place.
        nameSizes: () => slots.filter(s => s.name !== null).map(function (s) {
            const text = s.item.querySelector('.nb-text');
            const holds = text.parentElement;
            const w = text.offsetWidth, h = text.offsetHeight;
            const fontSize = parseFloat(getComputedStyle(text).fontSize);
            // In a ball: it wrapped to no more lines than were worked out to be inside it.
            const fits = text.scrollWidth <= text.clientWidth + 1
                && (shape.round ? h <= s.lines * fontSize * LINE_HEIGHT + 1 : h <= holds.clientHeight + 1 && w <= holds.clientWidth + 1);
            return { name: s.name, fontSize: fontSize, width: w, height: h, fits: fits };
        }),

        isRunning: () => timer !== null && board !== null && board.isConnected,
        loopCount: () => Math.max(liveLoops, liveBackdrops),
        currentWinner: () => shown !== null && shown.kind === 'winner' ? shown.name : null,
        isRevealing: () => revealing,
        // performance.now() of the last 50 highlight changes (NF-ACC-02).
        highlightChanges: () => changes.slice(),

        // The last names to come in, each with when it set off and when it was in its place (null: not yet), on
        // performance.now()'s clock; and how many moving frames of the backdrop have been drawn (warp-speed plan D8).
        flights: () => flights.map(f => ({ ...f })),
        backdropFrames: () => framesDrawn,
    };

    return api;
})();
