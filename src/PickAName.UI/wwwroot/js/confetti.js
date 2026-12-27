// Confetti when a reveal lands, in every look but Classic (CAP-07-BR-09, BR-10; session-looks plan A8). The
// page holds an empty layer behind the winner's name; the pieces are put in it here, fall for about 4 seconds
// and are gone. None are made when the device asks for reduced motion. looks.css colors and moves them.
window.confetti = (function () {
    const LASTS_MS = 4200;
    const KEY = 'pickaname.confetti';
    const REMEMBERED = 20;
    // After a reconnect the call can arrive before the page that shows the win (AC-07-23): look again this often,
    // this many times.
    const LAYER_RETRY_MS = 100;
    const LAYER_RETRIES = 100;

    let falls = 0;
    const timers = new Map();
    // The wins this phone has had confetti for, kept here too for when storage is blocked.
    const had = new Set();
    const waiting = new Set();

    const calm = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    function stored() {
        try {
            const list = JSON.parse(localStorage.getItem(KEY));
            return Array.isArray(list) ? list : [];
        } catch {
            return [];
        }
    }

    function remember(win) {
        had.add(win);
        try {
            localStorage.setItem(KEY, JSON.stringify(stored().concat(win).slice(-REMEMBERED)));
        } catch {
            // Storage is blocked; this page still remembers.
        }
    }

    function clear(layerId) {
        clearTimeout(timers.get(layerId));
        timers.delete(layerId);
        const layer = document.getElementById(layerId);
        if (layer) layer.textContent = '';
    }

    function fall(layerId) {
        clear(layerId);
        const layer = document.getElementById(layerId);
        if (!layer || calm()) return false;

        const count = Math.round(Math.min(130, Math.max(50, layer.clientWidth / 9)));
        const drop = layer.clientHeight + 60;
        const between = (from, to) => from + Math.random() * (to - from);
        for (let i = 0; i < count; i++) {
            const piece = document.createElement('span');
            piece.className = 'confetti-piece confetti-' + (i % 5) + (i % 4 === 0 ? ' confetti-round' : i % 7 === 0 ? ' confetti-ribbon' : '');
            piece.style.left = ((i + Math.random()) / count) * 100 + '%';
            piece.style.setProperty('--drop', drop + 'px');
            piece.style.setProperty('--sway', between(-70, 70).toFixed() + 'px');
            piece.style.setProperty('--turn', between(-540, 540).toFixed() + 'deg');
            piece.style.setProperty('--size', between(0.8, 1.5).toFixed(2));
            piece.style.animationDuration = between(2400, 3300).toFixed() + 'ms';
            piece.style.animationDelay = between(0, 800).toFixed() + 'ms';
            layer.appendChild(piece);
        }
        falls++;
        timers.set(layerId, setTimeout(() => clear(layerId), LASTS_MS));
        return true;
    }

    return {
        fall: fall,
        clear: clear,

        // The winner's phone: once per win on this device, whichever tab shows it first (BR-09). A phone in a
        // pocket has its confetti when it is looked at.
        fallOnce: function (layerId, win, tries) {
            if (had.has(win) || stored().includes(win) || calm()) return false;
            if (document.hidden) {
                if (!waiting.has(win)) {
                    waiting.add(win);
                    document.addEventListener('visibilitychange', function () {
                        waiting.delete(win);
                        window.confetti.fallOnce(layerId, win);
                    }, { once: true });
                }
                return false;
            }
            if (!document.getElementById(layerId)) {
                const tried = tries || 0;
                if (tried < LAYER_RETRIES) setTimeout(() => window.confetti.fallOnce(layerId, win, tried + 1), LAYER_RETRY_MS);
                return false;
            }
            remember(win);
            return fall(layerId);
        },

        // For tests only: how many times confetti has fallen in this page, and the pieces in it now.
        fallCount: () => falls,
        pieceCount: () => document.querySelectorAll('.confetti-piece').length,
    };
})();
