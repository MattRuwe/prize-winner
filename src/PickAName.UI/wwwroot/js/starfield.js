// The host screen's animated starfield of entrant names (CAP-03 UI table; plan A13). Ported from the
// old site (archive/original-site:PrizeWinner/wwwroot/js/starfield.js). Names are drawn with canvas
// fillText, which can't run markup (PR-SEC-08). Changes from the old file:
// - init calls destroy first, so a second init (a .NET 10 circuit resume, a re-render) leaves one
//   animation loop and one resize observer (pre-build review Phase 3, M2);
// - read-only helpers for E2E: currentNames(), isRunning() and loopCount() (M2, M4);
// - CAP-05's reveal (CAP-05 plan A11): startReveal, land, stopReveal and clearWinner, and the read-only
//   hooks currentWinner(), isRevealing() and highlightChanges(). updateNames takes names only; the
//   highlight belongs to the draw calls and goes by name, so a star added later for the landed name
//   comes back highlighted (pre-build review Phase 4, M2).
window.starfield = (function () {
    let canvas, ctx;
    let stars = [];
    let animationId = null;
    let resizeObserver = null;
    // Animation loops started and not yet stopped. More than one means two loops draw at once.
    let liveLoops = 0;

    // CAP-05-BR-07, DEC-13, NF-ACC-02 (plan A11): one spacing rule over every highlight change. The
    // highlight never changes within SPACING_MS of the previous change; a change asked for sooner is
    // applied at that mark, and only the latest one asked for. So no area changes more than 2.5 times a
    // second, under the limit of three, whatever the server sends.
    const SPACING_MS = 400;
    // A reveal whose time runs out with no land call stops highlighting after this grace, while it waits
    // for the server (plan A11). The landing normally arrives within it, so it never flickers to nothing.
    const LANDING_GRACE_MS = 1500;
    const CHANGE_LOG_SIZE = 50;

    let shown = null;      // the highlight on screen: { name, kind: 'cycle' | 'winner' } or null
    let desired = null;    // the highlight asked for
    let lastChangeAt = -Infinity;
    let syncTimer = null;
    let changes = [];      // performance.now() of the last CHANGE_LOG_SIZE highlight changes
    let revealing = false;
    let revealDraw = null;
    let revealTimers = [];

    // The starfield's colors come from app.css (--pan-quiet for names, --pan-win for the highlight), read
    // once a second so they follow the stylesheet without a style read on every frame. Read from the body,
    // where a look sets them (session-looks plan A2).
    let nameColor = '#b9c8ff';
    let winColor = '#ffc233';
    let colorsReadAt = -Infinity;
    function readColors() {
        const style = getComputedStyle(document.body);
        nameColor = style.getPropertyValue('--pan-quiet').trim() || nameColor;
        winColor = style.getPropertyValue('--pan-win').trim() || winColor;
        colorsReadAt = performance.now();
    }

    const MAX_Z = 800;
    const MIN_Z = 1;
    const SPEED = 2;
    const FOV = 300;

    function createStar(name, randomZ) {
        return {
            name: name,
            x: (Math.random() - 0.5) * 1600,
            y: (Math.random() - 0.5) * 1000,
            z: randomZ ? Math.random() * MAX_Z : MAX_Z,
        };
    }

    function resizeCanvas() {
        if (!canvas || !canvas.parentElement) return;
        const dpr = window.devicePixelRatio || 1;
        const rect = canvas.parentElement.getBoundingClientRect();
        canvas.width = rect.width * dpr;
        canvas.height = rect.height * dpr;
        ctx.scale(dpr, dpr);
        canvas.style.width = rect.width + 'px';
        canvas.style.height = rect.height + 'px';
    }

    function render() {
        if (!canvas || !ctx) return;

        const dpr = window.devicePixelRatio || 1;
        const w = canvas.width / dpr;
        const h = canvas.height / dpr;
        const centerX = w / 2;
        const centerY = h / 2;

        ctx.clearRect(0, 0, w, h);
        if (performance.now() - colorsReadAt > 1000) readColors();

        // Sort back-to-front
        stars.sort((a, b) => b.z - a.z);

        for (let i = 0; i < stars.length; i++) {
            const star = stars[i];

            star.z -= SPEED;
            if (star.z <= MIN_Z) {
                star.z = MAX_Z;
                star.x = (Math.random() - 0.5) * 1600;
                star.y = (Math.random() - 0.5) * 1000;
            }

            const screenX = (star.x / star.z) * FOV + centerX;
            const screenY = (star.y / star.z) * FOV + centerY;

            // Skip if off-screen
            if (screenX < -200 || screenX > w + 200 || screenY < -100 || screenY > h + 100) {
                continue;
            }

            const scale = 1 - star.z / MAX_Z;
            // To the half pixel: a size of its own for every name on every frame left the browser nothing to reuse,
            // and 500 names drew at 4 frames a second (docs/dev/ui-gotchas.md).
            const fontSize = Math.round(Math.max(12, Math.min(44, 14 + scale * 30)) * 2) / 2;
            const opacity = Math.max(0.15, Math.min(1, scale * 1.3));

            ctx.save();
            ctx.globalAlpha = opacity;
            ctx.font = fontSize + 'px "Young Serif", Georgia, serif';
            ctx.textAlign = 'center';
            ctx.textBaseline = 'middle';

            if (shown !== null && star.name === shown.name) {
                ctx.globalAlpha = 1;
                ctx.fillStyle = winColor;
            } else {
                ctx.fillStyle = nameColor;
            }

            ctx.fillText(star.name, screenX, screenY);
            ctx.restore();
        }

        animationId = requestAnimationFrame(render);
    }

    function now() {
        return performance.now();
    }

    function sameHighlight(a, b) {
        return a === b || (a !== null && b !== null && a.name === b.name && a.kind === b.kind);
    }

    // Applies the highlight asked for, now or at the spacing mark.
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
    }

    function highlight(next) {
        desired = next;
        sync();
    }

    function cancelRevealTimers() {
        for (let i = 0; i < revealTimers.length; i++) clearTimeout(revealTimers[i]);
        revealTimers = [];
    }

    function endReveal() {
        cancelRevealTimers();
        revealing = false;
        revealDraw = null;
    }

    // One reveal step: a name chosen at random, never the one already lit when there is another.
    function step() {
        if (!revealing || stars.length === 0) return;
        const names = Array.from(new Set(stars.map(s => s.name)));
        let pick = names[Math.floor(Math.random() * names.length)];
        if (names.length > 1 && desired !== null && pick === desired.name) {
            pick = names[(names.indexOf(pick) + 1) % names.length];
        }
        highlight({ name: pick, kind: 'cycle' });
    }

    // Steps at times counted back from the end (end - 400 ms, end - 800 ms ...), none earlier than one
    // spacing after the clear, so the last step is at least 400 ms before the landing and a mid-reveal
    // tab, given its shorter remainder, keeps the same spacing (plan A11).
    function scheduleReveal(durationMs) {
        cancelRevealTimers();
        const start = now();
        const end = start + Math.max(0, durationMs);
        const clearAt = Math.max(start, lastChangeAt + SPACING_MS);
        const earliest = clearAt + SPACING_MS;
        for (let at = end - SPACING_MS; at >= earliest; at -= SPACING_MS) {
            revealTimers.push(setTimeout(step, at - start));
        }
        revealTimers.push(setTimeout(function () {
            // No land came: stop and highlight nothing; the server decides what shows next.
            endReveal();
            highlight(null);
        }, end - start + LANDING_GRACE_MS));
    }

    const api = {
        init: function (canvasId) {
            // M2: idempotent. Whatever ran before (an earlier circuit's loop) stops first.
            api.destroy();

            canvas = document.getElementById(canvasId);
            if (!canvas) return;
            ctx = canvas.getContext('2d');

            resizeCanvas();

            resizeObserver = new ResizeObserver(function () {
                resizeCanvas();
            });
            resizeObserver.observe(canvas.parentElement);

            liveLoops++;
            animationId = requestAnimationFrame(render);
        },

        // Names only (M2). Updates keep working during a reveal (AC-05-21).
        updateNames: function (nameList) {
            // Build a set of current names for quick lookup
            const nameSet = new Set(nameList);
            const existingNames = new Set(stars.map(s => s.name));

            // Remove stars no longer in the list
            stars = stars.filter(s => nameSet.has(s.name));

            // Add new stars
            for (let i = 0; i < nameList.length; i++) {
                if (!existingNames.has(nameList[i])) {
                    stars.push(createStar(nameList[i], true));
                }
            }

        },

        // CAP-05-UC-01 steps 4-5: clears any highlight, then cycles names until the remainder runs out.
        // The same draw again (a replay after a reconnect) keeps going with the new remainder.
        startReveal: function (durationMs, drawNumber) {
            if (revealing && revealDraw === drawNumber) {
                scheduleReveal(durationMs);
                return;
            }
            revealing = true;
            revealDraw = drawNumber;
            highlight(null);
            scheduleReveal(durationMs);
        },

        // CAP-05-UC-01 step 6: stops cycling and highlights the winner in the old gold style.
        land: function (winnerName) {
            endReveal();
            highlight({ name: winnerName, kind: 'winner' });
        },

        // CAP-05-UC-01 5.exc.2: a reveal the server stopped; nothing stays highlighted.
        stopReveal: function () {
            endReveal();
            highlight(null);
        },

        // CAP-05-UC-03 step 2: the shown winner was removed.
        clearWinner: function () {
            if (desired !== null && desired.kind === 'winner') highlight(null);
        },

        destroy: function () {
            if (animationId) {
                cancelAnimationFrame(animationId);
                animationId = null;
                liveLoops--;
            }
            if (resizeObserver) {
                resizeObserver.disconnect();
                resizeObserver = null;
            }
            endReveal();
            if (syncTimer !== null) {
                clearTimeout(syncTimer);
                syncTimer = null;
            }
            shown = null;
            desired = null;
            lastChangeAt = -Infinity;
            changes = [];
            canvas = null;
            ctx = null;
            stars = [];
        },

        // For E2E only: read, never change.
        currentNames: function () {
            return stars.map(s => s.name);
        },

        isRunning: function () {
            return animationId !== null && canvas !== null && canvas.isConnected;
        },

        loopCount: function () {
            return liveLoops;
        },

        // The landed winner on screen, or null (none, or a reveal still cycling).
        currentWinner: function () {
            return shown !== null && shown.kind === 'winner' ? shown.name : null;
        },

        isRevealing: function () {
            return revealing;
        },

        // performance.now() of the last 50 highlight changes, the clear and the landing included (NF-ACC-02).
        highlightChanges: function () {
            return changes.slice();
        }
    };

    return api;
})();
