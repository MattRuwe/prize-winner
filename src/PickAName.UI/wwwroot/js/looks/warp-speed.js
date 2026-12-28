// Warp speed's shape on the name board, and the stars it flies through (nameboard.js; CAP-07-BR-16; warp-speed plan D2 to D5).
(function () {
    // How long a star takes from far off to the viewer in the calm drift, and how much faster at the landing.
    const CROSSING_MS = 24000;
    const JUMP = 27;
    // How fast the speed follows: up in a reveal, and down after it (CAP-05-BR-07: it eases, so nothing flashes).
    const SPEED_UP_MS = 170;
    const SLOW_DOWN_MS = 420;
    // A reveal that starts this soon after the page opened was already going on.
    const JUST_OPENED_MS = 1500;
    // The one ring of gold light that spreads from the middle at the landing.
    const RING_MS = 1700;
    // Mostly white, some pale blue, a little gold and rose. In the jump they all turn blue-white.
    const TINTS = [[255, 255, 255], [184, 206, 255], [255, 224, 166], [255, 196, 218], [128, 118, 255]];
    const MIX = [0, 0, 0, 0, 1, 1, 1, 2, 3];
    const BEAM = 4;
    const JUMP_TINT = [206, 224, 255];
    const SHADES = 7;
    // The most pixels drawn, about 2560 by 1440: more is no sharper to a room, and slower.
    const MOST_PIXELS = 3700000;

    const clamp = (value, from, to) => Math.min(to, Math.max(from, value));
    const mix = (a, b, t) => a.map((v, i) => Math.round(v + (b[i] - v) * t));

    // A soft round light, drawn once and then stretched.
    function lightOf(size, stops) {
        const canvas = document.createElement('canvas');
        canvas.width = canvas.height = size;
        const pen = canvas.getContext('2d');
        const light = pen.createRadialGradient(size / 2, size / 2, 0, size / 2, size / 2, size / 2);
        for (const [at, color] of stops) light.addColorStop(at, color);
        pen.fillStyle = light;
        pen.fillRect(0, 0, size, size);
        return canvas;
    }

    function backdrop(canvas) {
        const pen = canvas.getContext('2d');
        const openedAt = performance.now();
        const halos = TINTS.map(t => lightOf(64, [[0, 'rgba(' + t + ',0.5)'], [0.25, 'rgba(' + t + ',0.16)'], [1, 'rgba(' + t + ',0)']]));
        const tunnel = lightOf(512, [[0, 'rgba(160,190,255,0.7)'], [0.08, 'rgba(120,150,255,0.5)'], [0.32, 'rgba(84,84,240,0.28)'], [0.68, 'rgba(74,50,210,0.1)'], [1, 'rgba(60,40,180,0)']]);
        const buckets = TINTS.map(() => Array.from({ length: SHADES }, () => []));
        let width = 0, height = 0, center = { x: 0, y: 0 };
        let stars = [];
        // 0: the calm drift. 1: light speed.
        let warp = 0;
        let landsAt = null;
        let landedAt = null;
        let movedAt = openedAt;

        // Its depth goes from 1, far off, to 0, at the viewer. More of them lie near the middle, where the flight goes.
        function place(star, depth) {
            const angle = Math.random() * Math.PI * 2;
            star.across = Math.cos(angle);
            star.down = Math.sin(angle);
            star.out = 0.05 + 0.95 * Math.random();
            star.depth = depth;
            star.tint = MIX[Math.floor(Math.random() * MIX.length)];
            star.size = 0.6 + 0.8 * Math.random() ** 2;
            star.light = 0.55 + 0.45 * Math.random();
            star.beam = Math.random() < 0.14;
            star.age = 0;
            return star;
        }

        // CAP-07-BR-10: the speed there should be this long before the landing, whenever the page opened.
        const speedAt = left => 1 / (1 + (Math.max(0, left) / 1150) ** 2);

        function move(ms) {
            const at = performance.now();
            const target = landsAt === null ? 0 : speedAt(landsAt - at);
            // Back from a time nobody could see it: at the speed it should have by now.
            if (at - movedAt > 500) warp = target;
            movedAt = at;
            warp += (target - warp) * (1 - Math.exp(-ms / (target > warp ? SPEED_UP_MS : SLOW_DOWN_MS)));
            if (landsAt === null && warp < 0.001) warp = 0;
            const step = ms / CROSSING_MS * (1 + JUMP * warp ** 1.6);
            for (const star of stars) {
                star.depth -= step * (0.75 + 0.5 * star.light);
                star.age += ms;
            }
        }

        // A streak from the star back toward the middle: a point at its far end, round at the near one. All turn the same
        // way around, so where two overlap in one path there is no hole.
        function streak(path, tailX, tailY, x, y, half, star) {
            const along = Math.atan2(star.down, star.across);
            if ((x - tailX) * star.across + (y - tailY) * star.down > half) path.moveTo(tailX, tailY);
            else path.moveTo(x - star.down * half, y + star.across * half);
            path.arc(x, y, half, along + Math.PI / 2, along - Math.PI / 2, true);
            path.closePath();
        }

        // It is drawn with the stars, so it goes out behind the names and stays off the QR code.
        function ring(reach) {
            const gone = landedAt === null ? 1 : (performance.now() - landedAt) / RING_MS;
            if (gone >= 1) return;
            const out = reach * 1.3 * (1 - (1 - gone) ** 2.4);
            const strength = Math.min(1, gone / 0.12) * (1 - gone);
            for (const [wide, light, color] of [[0.09, 0.16, '255,190,70'], [0.035, 0.3, '255,211,107'], [0.009, 0.75, '255,236,184']]) {
                pen.strokeStyle = 'rgba(' + color + ',' + light * strength + ')';
                pen.lineWidth = reach * wide * (0.35 + gone);
                pen.beginPath();
                pen.arc(center.x, center.y, out, 0, Math.PI * 2);
                pen.stroke();
            }
        }

        // Whether a star shows in the calm drift.
        function inView(star) {
            const out = star.out * Math.hypot(width, height) / 2 * 0.92 / Math.max(star.depth, 0.03);
            const x = center.x + star.across * out, y = center.y + star.down * out;
            return x > 0 && x < width && y > 0 && y < height;
        }

        function paint() {
            const reach = Math.hypot(width, height) / 2 * 0.92;
            const scale = clamp(reach / 720, 0.75, 1.7);
            const tail = 0.009 + 0.42 * warp ** 1.35;
            const jumping = Math.min(1, warp * 1.7);
            pen.clearRect(0, 0, width, height);
            if (warp > 0.01) {
                const size = reach * (1.5 + 0.7 * warp);
                pen.globalAlpha = Math.min(1, warp * 0.95);
                pen.drawImage(tunnel, center.x - size, center.y - size * 0.8, size * 2, size * 1.6);
                pen.globalAlpha = 1;
            }
            for (const star of stars) {
                const far = star.out * reach / (Math.max(star.depth, 0) + tail);
                const tailX = center.x + star.across * far, tailY = center.y + star.down * far;
                if (star.depth < 0.012 && warp < 0.05 || tailX < -20 || tailX > width + 20 || tailY < -20 || tailY > height + 20) {
                    place(star, warp < 0.05 ? 1 : 0.4 + 0.6 * Math.random());
                    continue;
                }
                const depth = Math.max(star.depth, 0.03);
                const near = star.out * reach / depth;
                const x = center.x + star.across * near, y = center.y + star.down * near;
                const half = scale * star.size * clamp(0.62 / depth ** 0.72, 0.7, 3.4) * (1 + 0.25 * warp);
                const bright = clamp((1 - star.depth) * 2 + 0.22, 0, 1) * star.light * Math.min(1, star.age / (900 - 780 * jumping));
                const shade = Math.min(SHADES - 1, Math.floor(bright * SHADES));
                if (bright < 0.04) continue;
                buckets[star.tint][shade].push(star, tailX, tailY, x, y, half);
                if (star.beam && warp > 0.05) buckets[BEAM][Math.min(SHADES - 1, Math.floor(warp * bright * 3))].push(star, tailX, tailY, x, y, half * 3.4);
                if (half > 1.5 * scale && warp < 0.6 && x > -40 && x < width + 40 && y > -40 && y < height + 40) {
                    pen.globalAlpha = bright * (1 - warp / 0.6);
                    pen.drawImage(halos[star.tint], x - half * 8, y - half * 8, half * 16, half * 16);
                }
            }
            buckets.forEach(function (shades, tint) {
                pen.fillStyle = 'rgb(' + (tint === BEAM ? TINTS[BEAM] : mix(TINTS[tint], JUMP_TINT, jumping * 0.85)) + ')';
                shades.forEach(function (found, shade) {
                    if (found.length === 0) return;
                    pen.globalAlpha = tint === BEAM ? 0.03 + 0.025 * shade : (shade + 1) / SHADES * (1 - 0.26 * warp);
                    pen.beginPath();
                    for (let i = 0; i < found.length; i += 6) streak(pen, found[i + 1], found[i + 2], found[i + 3], found[i + 4], found[i + 5], found[i]);
                    pen.fill();
                    found.length = 0;
                });
            });
            pen.globalAlpha = 1;
            ring(reach);
        }

        return {
            resize: function (w, h, middle) {
                width = w;
                height = h;
                center = middle;
                const sharp = Math.min(window.devicePixelRatio || 1, 2, Math.sqrt(MOST_PIXELS / Math.max(1, w * h)));
                canvas.width = Math.round(w * sharp);
                canvas.height = Math.round(h * sharp);
                pen.setTransform(sharp, 0, 0, sharp, 0, 0);
                const count = Math.round(clamp(w * h / 1000, 260, 1300));
                while (stars.length < count) {
                    const star = place({}, Math.random());
                    star.age = 1000;
                    stars.push(star);
                }
                stars.length = count;
            },
            draw: function (ms) {
                move(Math.min(ms, 100));
                paint();
            },
            still: function () {
                landsAt = landedAt = null;
                warp = 0;
                // paint() sends a star that isn't in view back to far off, where it is still too faint to see. Here none will
                // come nearer, so each is put somewhere in view.
                for (const star of stars) {
                    for (let tries = 0; tries < 20 && !inView(star); tries++) place(star, Math.random());
                    star.age = 1000;
                }
                paint();
            },
            reveal: function (msLeft) {
                landedAt = null;
                landsAt = performance.now() + msLeft;
                if (performance.now() - openedAt < JUST_OPENED_MS) warp = speedAt(msLeft);
            },
            land: () => {
                // Only at the end of a reveal that showed here: a landing told again after a reconnect has no ring.
                landedAt = landsAt === null ? null : performance.now();
                landsAt = null;
            },
            stop: () => { landsAt = null; },
        };
    }

    window.nameboard.shapes['warp-speed'] = {
        // The gap is room to drift in: warp-speed.css moves a name 9 pixels at most.
        width: 204, narrow: 172, height: 68, gap: 20, padX: 22, padY: 10, font: 34, variants: 5, order: 'center',
        // As long as warp-in and warp-out in warp-speed.css.
        enterMs: 600, leaveMs: 450, flyBy: true, backdrop: backdrop,
        region: area => ({ x: area.x + 22, y: area.y + 18, width: area.width - 44, height: area.height - 36, top: 0, bottom: 0 }),
    };
})();
