using System.Text.Json;

namespace PickAName.E2ETests.Fixtures;

/// <summary>
/// What a page in a look really looks like and does, measured in the browser (CAP-07-BR-06 to BR-11; session-looks
/// plan Phase 2): text contrast, keyboard reach, the QR code's pixels, names taking turns, and movement. Each
/// check reports what it looked at as well as what it found, so a test can prove it looked (PR-TEST-12).
/// </summary>
public static class LookChecks
{
    /// <summary>Runs a script and reads its answer as JSON: Playwright can't fill a record itself.</summary>
    private static async Task<T> AskAsync<T>(IPage page, string script, object? argument = null)
    {
        var json = await page.EvaluateAsync<string>($"async argument => JSON.stringify(await ({script})(argument))", argument);
        return JsonSerializer.Deserialize<T>(json, JsonSerializerOptions.Web)!;
    }

    // ---------------------------------------------------------------------------------------------
    // Contrast (NF-ACC-02: WCAG 2.2 AA, 4.5:1, and 3:1 for text of 24px, or 18.66px bold)
    // ---------------------------------------------------------------------------------------------

    // Lists every piece of text that can be seen in the window now, with its computed color. A disabled control
    // is left out (WCAG 1.4.3), and so are text with something painted over it and the made-up names in the still
    // picture on the home and create pages, which is decoration.
    private const string CollectText = """
        () => {
          const allow = document.createElement('style');
          allow.textContent = '* { pointer-events: auto !important; }';
          document.head.appendChild(allow);
          const canvas = document.createElement('canvas');
          canvas.width = canvas.height = 1;
          const pen = canvas.getContext('2d', { willReadFrequently: true });
          const rgba = color => {
            pen.clearRect(0, 0, 1, 1);
            pen.fillStyle = color;
            pen.fillRect(0, 0, 1, 1);
            const [r, g, b, a] = pen.getImageData(0, 0, 1, 1).data;
            return [r, g, b, a / 255];
          };
          const paints = el => {
            const s = getComputedStyle(el);
            return el.matches('img, canvas, svg') || s.backgroundImage !== 'none' || rgba(s.backgroundColor)[3] > 0;
          };
          const covered = (el, x, y) => {
            for (const top of document.elementsFromPoint(x, y)) {
              if (top === el || top.contains(el) || el.contains(top)) return false;
              if (paints(top)) return true;
            }
            return true;
          };
          const found = [];
          const add = (el, text, rects) => {
            if (!text.trim() || el.closest('script, style, noscript, :disabled, [aria-disabled=true], .sky-still')) return;
            if (!el.checkVisibility({ opacityProperty: true, visibilityProperty: true })) return;
            const style = getComputedStyle(el);
            let opacity = 1;
            for (let up = el; up; up = up.parentElement) opacity *= parseFloat(getComputedStyle(up).opacity);
            const boxes = rects.filter(r => r.width > 2 && r.height > 2)
              .filter(r => r.left >= 0 && r.top >= 0 && r.right <= innerWidth + 1 && r.bottom <= innerHeight + 1)
              .filter(r => !covered(el, r.left + r.width / 2, r.top + r.height / 2))
              .map(r => ({ x: r.left, y: r.top, width: r.width, height: r.height }));
            if (boxes.length === 0) return;
            const color = rgba(style.color);
            const size = parseFloat(style.fontSize);
            const large = size >= 24 || (size >= 18.66 && parseInt(style.fontWeight) >= 700);
            found.push({ text: text.trim().replace(/\s+/g, ' ').slice(0, 200), color: color.slice(0, 3), alpha: color[3] * opacity, needs: large ? 3 : 4.5, boxes });
          };
          const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
          while (walker.nextNode()) {
            const range = document.createRange();
            range.selectNodeContents(walker.currentNode);
            add(walker.currentNode.parentElement, walker.currentNode.data, Array.from(range.getClientRects()));
          }
          for (const field of document.querySelectorAll('input:not([type=radio]):not([type=checkbox])')) {
            add(field, field.value, [field.getBoundingClientRect()]);
          }
          allow.remove();
          window.__text = found;
        }
        """;

    // The text goes and everything behind it stays, its own shadow included, so a picture of the page shows what
    // each letter sits on.
    private const string HideText = """
        () => {
          const hide = document.createElement('style');
          hide.id = '__hide-text';
          hide.textContent = '*, *::before, *::after { color: transparent !important; -webkit-text-fill-color: transparent !important; transition: none !important; }';
          document.head.appendChild(hide);
        }
        """;

    // Each text's color over the pixels its letters cover: the ones that differ between the page with its text
    // and without, and moved toward the text's own color: a tilted text's box also takes in letters of its
    // neighbors, in another color. The ratio reported is the worst one. Letters that can't be told from what is behind them
    // leave no such pixels, and then the whole of the text's box counts.
    private const string MeasureText = """
        async pictures => {
          document.getElementById('__hide-text').remove();
          const [shown, behind] = await Promise.all(pictures.map(async picture => {
            const image = await createImageBitmap(await (await fetch('data:image/png;base64,' + picture)).blob());
            const canvas = document.createElement('canvas');
            canvas.width = image.width;
            canvas.height = image.height;
            const pen = canvas.getContext('2d');
            pen.drawImage(image, 0, 0);
            return pen.getImageData(0, 0, image.width, image.height);
          }));
          const scale = shown.width / innerWidth;
          const light = rgb => {
            const [r, g, b] = rgb.map(v => v / 255).map(v => v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4);
            return 0.2126 * r + 0.7152 * g + 0.0722 * b;
          };
          return window.__text.map(item => {
            const letters = [], everywhere = [];
            for (const box of item.boxes) {
              const right = Math.min(shown.width, (box.x + box.width) * scale), bottom = Math.min(shown.height, (box.y + box.height) * scale);
              for (let y = Math.ceil(box.y * scale); y < bottom; y++) {
                for (let x = Math.ceil(box.x * scale); x < right; x++) {
                  const i = (y * shown.width + x) * 4;
                  everywhere.push(i);
                  const change = [0, 1, 2].map(c => shown.data[i + c] - behind.data[i + c]);
                  const toward = change.reduce((sum, v, c) => sum + v * (item.color[c] - behind.data[i + c]), 0);
                  if (toward > 0 && change.reduce((sum, v) => sum + Math.abs(v), 0) > 90) letters.push(i);
                }
              }
            }
            let worst = 21, on = null;
            for (const i of letters.length >= 10 ? letters : everywhere) {
              const back = [behind.data[i], behind.data[i + 1], behind.data[i + 2]];
              const front = item.color.map((v, c) => v * item.alpha + back[c] * (1 - item.alpha));
              const [a, b] = [light(front), light(back)].sort((p, q) => q - p);
              const ratio = (a + 0.05) / (b + 0.05);
              if (ratio < worst) { worst = ratio; on = back; }
            }
            return { text: item.text, ratio: worst, needs: item.needs, color: item.color.join(','), on: (on || []).join(',') };
          });
        }
        """;

    private const string TextsAndColors = "() => JSON.stringify(window.__text.map(t => [t.text, t.color]))";

    /// <summary>One piece of text: its worst contrast, and what NF-ACC-02 asks of its size.</summary>
    public sealed record TextContrast(string Text, double Ratio, double Needs, string Color, string On);

    /// <summary>
    /// The contrast of all the text on the page, a window's height at a time. The text's color is the computed
    /// one; what is behind it is read from the painted page, so gradients, scenes and layers count. It is measured with
    /// reduced motion, so both pictures have the same still stars behind the names (warp-speed plan D7).
    /// </summary>
    public static async Task<IReadOnlyList<TextContrast>> ContrastAsync(IPage page)
    {
        var alreadyReduced = await page.EvaluateAsync<bool>("() => matchMedia('(prefers-reduced-motion: reduce)').matches");
        await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        try
        {
            return await ContrastStandingStillAsync(page);
        }
        finally
        {
            await page.EmulateMediaAsync(new() { ReducedMotion = alreadyReduced ? ReducedMotion.Reduce : ReducedMotion.NoPreference });
        }
    }

    private static async Task<IReadOnlyList<TextContrast>> ContrastStandingStillAsync(IPage page)
    {
        var all = new List<TextContrast>();
        var height = await page.EvaluateAsync<int>("() => Math.max(document.documentElement.scrollHeight, innerHeight)");
        var window = page.ViewportSize!.Height;
        for (var top = 0; top == 0 || top + 100 < height; top += window - 100)
        {
            await page.EvaluateAsync("top => scrollTo(0, top)", top);
            for (var attempt = 1; ; attempt++)
            {
                await SettledAsync(page);
                await page.EvaluateAsync(CollectText);
                var before = await page.EvaluateAsync<string>(TextsAndColors);
                var shown = await PictureAsync(page);
                await page.EvaluateAsync(HideText);
                var behind = await PictureAsync(page);
                var measured = await AskAsync<TextContrast[]>(page, MeasureText, new[] { shown, behind });

                // Names take turns on the board. One that came, went or lit up after its color was read is in the
                // pictures with something else behind it, so that measurement is of no page anyone saw.
                await SettledAsync(page);
                await page.EvaluateAsync(CollectText);
                if (before == await page.EvaluateAsync<string>(TextsAndColors))
                {
                    all.AddRange(measured);
                    break;
                }

                Assert.IsLessThan(10, attempt, "The page never held still long enough to measure its contrast.");
            }
        }

        await page.EvaluateAsync("() => scrollTo(0, 0)");
        return all;
    }

    private static async Task<string> PictureAsync(IPage page) => Convert.ToBase64String(
        await page.ScreenshotAsync(new() { Animations = ScreenshotAnimations.Disabled, Caret = ScreenshotCaret.Hide }));

    /// <summary>
    /// Every text on the page meets NF-ACC-02, and these texts were among those checked: a check that skipped the
    /// error, or found nothing, fails.
    /// </summary>
    public static async Task ExpectContrastAsync(IPage page, string where, params string[] including)
    {
        var texts = await ContrastAsync(page);
        foreach (var expected in including)
        {
            Assert.IsTrue(texts.Any(t => t.Text.Contains(expected, StringComparison.Ordinal)),
                $"{where}: \"{expected}\" wasn't checked. Checked: {string.Join(" | ", texts.Select(t => t.Text))}");
        }

        var poor = texts.Where(t => t.Ratio < t.Needs).ToList();
        Assert.IsEmpty(poor, $"{where}: {string.Join("; ", poor.Select(t => $"\"{t.Text}\" {t.Ratio:F2}:1, needs {t.Needs}:1 ({t.Color} on {t.On})"))}");
    }

    /// <summary>
    /// Waits until nothing that ends is still moving (buttons fading, a winner popping in, confetti falling) and
    /// the board has kept the same places for ten frames: it lays itself out again a moment after a scroll.
    /// </summary>
    public static Task SettledAsync(IPage page) => page.WaitForFunctionAsync("""
        () => {
          const still = document.fonts.status === 'loaded'
            && document.querySelectorAll('.confetti-piece').length === 0
            && document.getAnimations().every(a => a.playState !== 'running' || a.effect.getComputedTiming().iterations === Infinity);
          const now = JSON.stringify([window.nameboard.places(), scrollY]);
          window.__stillFrames = still && now === window.__lastLayout ? window.__stillFrames + 1 : 0;
          window.__lastLayout = now;
          return window.__stillFrames >= 10;
        }
        """);

    // ---------------------------------------------------------------------------------------------
    // Keyboard (NF-ACC-02)
    // ---------------------------------------------------------------------------------------------

    // Every control a person can see and use. In a group of radio buttons Tab reaches the picked one and the
    // arrow keys the rest, so only the picked one counts.
    private const string ListControls = """
        () => {
          window.__reached = new Set();
          document.addEventListener('focusin', e => window.__reached.add(e.target));
          // An open dialog keeps the focus, so only its own controls count.
          const within = document.querySelector('.mud-dialog') ?? document;
          window.__controls = Array.from(within.querySelectorAll('a[href], button, input, select, textarea'))
            .filter(e => !e.disabled && e.tabIndex >= 0 && !e.closest('[inert]') && e.checkVisibility({ visibilityProperty: true }))
            .filter(e => e.type !== 'radio' || e.checked);
          document.activeElement?.blur();
          return window.__controls.length;
        }
        """;

    private const string UnreachedControls = """
        () => window.__controls.filter(e => !window.__reached.has(e)).map(e => e.dataset.testid || e.id || e.textContent.trim() || e.tagName)
        """;

    /// <summary>Tab reaches every control on the page, and there are at least this many.</summary>
    public static async Task ExpectEveryControlByKeyboardAsync(IPage page, string where, int atLeast)
    {
        var controls = await page.EvaluateAsync<int>(ListControls);
        Assert.IsGreaterThanOrEqualTo(atLeast, controls, $"{where}: controls found.");
        string[] unreached = [];
        // Focus may start after some of them, and goes through the browser's own stops between rounds.
        for (var press = 0; press < 3 * controls + 10; press++)
        {
            await page.Keyboard.PressAsync("Tab");
            unreached = await page.EvaluateAsync<string[]>(UnreachedControls);
            if (unreached.Length == 0)
            {
                return;
            }
        }

        Assert.Fail($"{where}: Tab never reached {string.Join(", ", unreached)}.");
    }

    // ---------------------------------------------------------------------------------------------
    // The QR code (CAP-07-BR-11)
    // ---------------------------------------------------------------------------------------------

    // The picture as painted. The size of a module comes from the corner square, which is 7 modules wide in
    // every QR code (ISO/IEC 18004); the margin is measured in modules from the picture's edge.
    private const string ReadQr = """
        async picture => {
          const image = await createImageBitmap(await (await fetch('data:image/png;base64,' + picture)).blob());
          const canvas = document.createElement('canvas');
          canvas.width = image.width;
          canvas.height = image.height;
          const pen = canvas.getContext('2d');
          pen.drawImage(image, 0, 0);
          const { data, width, height } = pen.getImageData(0, 0, image.width, image.height);
          const at = (x, y) => { const i = (y * width + x) * 4; return [data[i], data[i + 1], data[i + 2]]; };
          const dark = (x, y) => Math.max(...at(x, y)) < 128;
          // The rounded corners of the picture are outside the code; the scan starts past them.
          const skip = Math.round(width * 0.05);
          let left = width, top = height, right = 0, bottom = 0;
          for (let y = skip; y < height - skip; y++) {
            for (let x = skip; x < width - skip; x++) {
              if (!dark(x, y)) continue;
              left = Math.min(left, x); right = Math.max(right, x);
              top = Math.min(top, y); bottom = Math.max(bottom, y);
            }
          }
          let corner = 0;
          while (dark(left + corner, top + 1)) corner++;
          const module = corner / 7;
          let paper = 255, colored = 0;
          for (let y = skip; y < height - skip; y++) {
            for (let x = skip; x < width - skip; x++) {
              const c = at(x, y);
              if (Math.max(...c) - Math.min(...c) > 12) colored++;
              const outside = x < left - 1 || x > right + 1 || y < top - 1 || y > bottom + 1;
              if (outside) paper = Math.min(paper, ...c);
            }
          }
          const ink = Math.max(...at(Math.round(left + corner / 2), Math.round(top + corner / 2)));
          return { ink, paper, colored, module, margins: [left, top, width - 1 - right, height - 1 - bottom].map(m => m / module) };
        }
        """;

    /// <summary>A QR code as painted: its darkest and lightest values (0 to 255), and its margins in modules.</summary>
    public sealed record QrPicture(int Ink, int Paper, int Colored, double Module, double[] Margins);

    public static async Task<QrPicture> ReadQrAsync(ILocator qrCode)
    {
        await SettledAsync(qrCode.Page);
        var picture = await qrCode.ScreenshotAsync(new() { Animations = ScreenshotAnimations.Disabled });
        return await AskAsync<QrPicture>(qrCode.Page, ReadQr, Convert.ToBase64String(picture));
    }

    // ---------------------------------------------------------------------------------------------
    // Names taking turns (CAP-07-BR-06, BR-07, BR-12)
    // ---------------------------------------------------------------------------------------------

    // Three minutes of the board's own nextTurn, in the places the board has now, on a clock that runs as fast
    // as the browser can: a step every 50 ms, as the board takes them.
    private const string RunTurns = """
        fullTurnMs => {
          const names = window.nameboard.allNames();
          const places = window.nameboard.places().map(() => ({ name: null, changedAt: -Infinity }));
          const shownAt = new Map(names.map(name => [name, { enteredAt: 0, shownAt: null }]));
          const left = new Map(names.map(name => [name, 0]));
          const shown = new Set();
          let turnedAt = 0, longestWait = 0, shortestStay = Infinity;
          const end = 3 * fullTurnMs;
          for (let now = 0; now <= end; now += 50) {
            const turn = window.nameboard.nextTurn(names, places, shownAt, { now, fullTurnMs, turnedAt, pausedAt: null });
            turnedAt = turn.turnedAt;
            for (const { place, name } of turn.changes) {
              const was = places[place];
              if (was.name !== null) {
                shownAt.get(was.name).shownAt = now;
                left.set(was.name, now);
                shortestStay = Math.min(shortestStay, now - was.changedAt);
              }
              longestWait = Math.max(longestWait, now - left.get(name));
              places[place] = { name, changedAt: now };
              shownAt.get(name).shownAt = now;
              left.delete(name);
              shown.add(name);
            }
          }
          for (const since of left.values()) longestWait = Math.max(longestWait, end - since);
          return { names: names.length, places: places.length, shown: shown.size, longestWait, shortestStay };
        }
        """;

    /// <summary>What <see cref="RunTurnsAsync"/> saw. Waits and stays are in ms on the sped-up clock.</summary>
    public sealed record Turns(int Names, int Places, int Shown, double LongestWait, double ShortestStay);

    /// <summary>Runs three full turns of the names on the board now, in the places it has now, on a sped-up clock.</summary>
    public static Task<Turns> RunTurnsAsync(IPage page, int fullTurnMs) => AskAsync<Turns>(page, RunTurns, fullTurnMs);

    // Puts every name on the real board, a boardful at a time. Emptying the board and giving it the same names
    // in another order brings up the last ones first, at the size everyone together gets.
    private const string MeasureNames = """
        async () => {
          await document.fonts.ready;
          const names = window.nameboard.allNames();
          const sizes = new Map();
          let rounds = 0;
          for (let rest = names; rest.length > 0 && rounds < names.length; rounds++) {
            window.nameboard.updateNames([]);
            window.nameboard.updateNames(names.filter(name => sizes.has(name)).concat(rest));
            for (const size of window.nameboard.nameSizes()) sizes.set(size.name, size);
            rest = names.filter(name => !sizes.has(name));
          }
          window.nameboard.updateNames(names);
          return Array.from(sizes.values());
        }
        """;

    /// <summary>A name as the browser laid it out on the board: its lettering in pixels, and whether all of it shows.</summary>
    public sealed record NameSize(string Name, double FontSize, double Width, double Height, bool Fits);

    /// <summary>Every current name, measured on the board.</summary>
    public static Task<NameSize[]> MeasureNamesAsync(IPage page) => AskAsync<NameSize[]>(page, MeasureNames);

    // ---------------------------------------------------------------------------------------------
    // The reveal and movement (CAP-07-BR-07, BR-08, BR-10)
    // ---------------------------------------------------------------------------------------------

    // From now until StopWatching: the different sets of names on the board during a reveal, everything in the
    // look that is animated (a change of color alone isn't movement), and each name's box during a reveal.
    private const string StartWatching = """
        () => {
          const watch = window.__watch = { boards: [], moving: new Set(), boxes: new Map(), moved: new Set(), frames: 0, on: true };
          const colors = ['color', 'background-color', 'border-color', 'outline-color'];
          const look = () => {
            if (!watch.on) return;
            for (const a of document.getAnimations()) {
              const target = a.effect && a.effect.target;
              if (a.playState !== 'running' || !target || colors.includes(a.transitionProperty)) continue;
              if (target.closest('.starfield-container, .starfield-winner-overlay, .confetti-layer, .entrant-view')) {
                watch.moving.add((a.animationName || a.transitionProperty) + ' on ' + target.className + (a.effect.pseudoElement || ''));
              }
            }
            if (window.nameboard.isRevealing()) {
              watch.frames++;
              const names = JSON.stringify(window.nameboard.currentNames());
              if (watch.boards[watch.boards.length - 1] !== names) watch.boards.push(names);
              for (const item of document.querySelectorAll('.nb-places .nb-item')) {
                const r = item.getBoundingClientRect(), name = item.querySelector('.nb-text').textContent;
                const box = [r.x, r.y, r.width, r.height].map(v => v.toFixed(1)).join();
                if (watch.boxes.has(name) && watch.boxes.get(name) !== box) watch.moved.add(name);
                watch.boxes.set(name, box);
              }
            }
            requestAnimationFrame(look);
          };
          look();
        }
        """;

    private const string StopWatching = """
        () => {
          const watch = window.__watch;
          watch.on = false;
          return { frames: watch.frames, boards: watch.boards.map(names => JSON.parse(names)), moving: Array.from(watch.moving), moved: Array.from(watch.moved) };
        }
        """;

    /// <summary>What <see cref="WatchAsync"/> saw, frame by frame. Boards has one entry when the board held still.</summary>
    public sealed record Watched(int Frames, string[][] Boards, string[] Moving, string[] Moved);

    /// <summary>Starts recording the board and everything that moves in the look.</summary>
    public static Task WatchAsync(IPage page) => page.EvaluateAsync(StartWatching);

    public static Task<Watched> StopWatchingAsync(IPage page) => AskAsync<Watched>(page, StopWatching);

    // From now until StopWatchingEffects, frame by frame in a reveal: which name is lit, which name the pointer is sent to
    // and whether it got there, and the names under the countdown; and everything the countdown says, with the time.
    private const string StartWatchingEffects = """
        () => {
          const watch = window.__effects = { frames: 0, lit: new Set(), visited: new Set(), arrived: new Set(), wrong: new Set(), covered: new Set(), counts: [], on: true };
          const pointer = document.querySelector('.nb-pointer'), count = document.querySelector('.nb-count');
          if (count) {
            new MutationObserver(() => watch.counts.push({ text: count.textContent, at: performance.now() }))
              .observe(count, { childList: true, characterData: true, subtree: true });
          }
          const look = () => {
            if (!watch.on) return;
            if (window.nameboard.isRevealing()) {
              watch.frames++;
              const lit = document.querySelector('.nb-places .nb-lit .nb-text')?.textContent ?? null;
              const places = window.nameboard.places();
              if (lit !== null) watch.lit.add(lit);
              if (pointer && pointer.classList.contains('nb-pointing') && pointer.checkVisibility({ visibilityProperty: true })) {
                const board = pointer.offsetParent.getBoundingClientRect(), to = getComputedStyle(pointer);
                const x = board.left + parseFloat(to.getPropertyValue('--at-x')), y = board.top + parseFloat(to.getPropertyValue('--at-y'));
                const place = places.find(p => Math.abs(p.left - x) < 1 && Math.abs(p.top - y) < 1);
                if (!place || place.name !== lit) {
                  watch.wrong.add((place ? place.name : 'nowhere') + ' while ' + lit + ' was lit');
                } else {
                  watch.visited.add(place.name);
                  const at = pointer.getBoundingClientRect();
                  if (Math.abs(at.left - place.left) < 1 && Math.abs(at.top - place.top) < 1) watch.arrived.add(place.name);
                }
              }
              if (count && count.textContent !== '') {
                const c = count.getBoundingClientRect();
                for (const p of places) {
                  if (p.name !== null && p.left < c.right && p.left + p.width > c.left && p.top < c.bottom && p.top + p.height > c.top) watch.covered.add(p.name);
                }
              }
            }
            requestAnimationFrame(look);
          };
          look();
        }
        """;

    private const string StopWatchingEffects = """
        () => {
          const watch = window.__effects;
          watch.on = false;
          return {
            frames: watch.frames, counts: watch.counts,
            ...Object.fromEntries(['lit', 'visited', 'arrived', 'wrong', 'covered'].map(key => [key, Array.from(watch[key])])),
          };
        }
        """;

    /// <summary>What the countdown said, and when on the page's clock in ms. Empty text: it stopped showing.</summary>
    public sealed record Count(string Text, double At);

    /// <summary>
    /// What <see cref="WatchEffectsAsync"/> saw in the reveals: the names lit, the ones the pointer was sent to and the ones it
    /// reached, every time it was somewhere else, the names under the countdown, and what the countdown said.
    /// </summary>
    public sealed record Effects(int Frames, string[] Lit, string[] Visited, string[] Arrived, string[] Wrong, string[] Covered, Count[] Counts);

    /// <summary>Starts recording the look's pointer and countdown (more-looks plan B5).</summary>
    public static Task WatchEffectsAsync(IPage page) => page.EvaluateAsync(StartWatchingEffects);

    public static Task<Effects> StopWatchingEffectsAsync(IPage page) => AskAsync<Effects>(page, StopWatchingEffects);

    /// <summary>Waits until the look's pointer doesn't show, faded out or not drawn at all.</summary>
    public static Task ExpectPointerHiddenAsync(IPage page) => page.WaitForFunctionAsync(
        "() => { const p = document.querySelector('.nb-pointer'); return p !== null && !p.checkVisibility({ visibilityProperty: true }); }");

    // Every line of the winner's name is inside its display (inside the ball, in Prize balls), and the display
    // is inside the window.
    private const string WinnerShowsInFull = """
        () => {
          const card = document.querySelector('[data-testid=winner-card]'), name = card.querySelector('[data-testid=winner-name]');
          const box = card.getBoundingClientRect(), x = box.x + box.width / 2, y = box.y + box.height / 2;
          const round = getComputedStyle(card).borderRadius === '50%';
          const range = document.createRange();
          // The words themselves: the box of a wrapped name is as wide as its room, whatever its lines are.
          range.selectNodeContents(name.firstElementChild);
          const lines = Array.from(range.getClientRects());
          const inside = lines.every(r => round
            ? [[r.left, r.top], [r.right, r.top], [r.left, r.bottom], [r.right, r.bottom]].every(([px, py]) => Math.hypot(px - x, py - y) <= box.width / 2)
            : r.left >= box.left && r.right <= box.right && r.top >= box.top && r.bottom <= box.bottom);
          const words = name.firstElementChild;
          return lines.length > 0 && inside && name.scrollWidth <= name.clientWidth + 1 && words.scrollWidth <= words.clientWidth + 1
            && box.left >= 0 && box.top >= 0 && box.right <= innerWidth && box.bottom <= innerHeight;
        }
        """;

    /// <summary>Waits until the winner's display has popped in with the whole name showing (CAP-07-BR-08).</summary>
    public static Task ExpectWinnerInFullAsync(IPage page) => page.WaitForFunctionAsync(WinnerShowsInFull);

    /// <summary>The names on the board with any of their place behind the winner's display (CAP-07-BR-12).</summary>
    public static Task<string[]> NamesBehindTheWinnerAsync(IPage page) => page.EvaluateAsync<string[]>("""
        () => {
          const w = document.querySelector('[data-testid=winner-card]').getBoundingClientRect();
          return window.nameboard.places()
            .filter(p => p.name !== null && p.left < w.right - 1 && p.left + p.width > w.left + 1 && p.top < w.bottom - 1 && p.top + p.height > w.top + 1)
            .map(p => p.name);
        }
        """);

    /// <summary>
    /// The animations that never end, with the length of one round in ms. One round of each is at most one flash,
    /// so 334 ms or more is under three a second (CAP-07-BR-10).
    /// </summary>
    public static Task<Loop[]> LoopsAsync(IPage page) => AskAsync<Loop[]>(page, """
        () => document.getAnimations()
          .filter(a => a.playState === 'running' && a.effect.getComputedTiming().iterations === Infinity)
          .map(a => ({ name: a.animationName || 'unnamed', ms: a.effect.getComputedTiming().duration }))
        """);

    public sealed record Loop(string Name, double Ms);
}
