using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using PickAName.LoadTest;

// CAP-04 plan A18: fills one session with N phones and times how long each entry takes to reach the
// host's starfield. Everything runs in this one process, so every time is on one clock.
//
//   dotnet run --project tools/load/PickAName.LoadTest -- install
//   dotnet run --project tools/load/PickAName.LoadTest -- --url https://<azure address> --phones 500 --draw
//
// --draw (CAP-05 plan Phase 4) then presses Show Winner and times the landing with every name in the
// starfield. --look (CAP-07) runs it in another look, whose names are on the name board instead.
//
// tools/load/README.md says what it needs, how to read the result, and how to read the server's CPU
// and memory for the run's window.
if (args is ["install", ..])
{
    // Downloads the Chromium build this Playwright version drives; "install --with-deps" also installs
    // the system libraries it needs (as root, on a fresh CI runner).
    return Microsoft.Playwright.Program.Main(["install", .. args[1..], "chromium"]);
}

LoadOptions options;
try
{
    options = LoadOptions.Parse(args);
}
catch (ArgumentException ex)
{
    Console.Error.WriteLine(ex.Message);
    Console.Error.WriteLine(LoadOptions.Usage);
    return 2;
}

return await new LoadRun(options).RunAsync();

namespace PickAName.LoadTest
{
    internal sealed record LoadOptions(Uri Url, int Phones, int MinFreeMegabytes, int Browsers, int Renderers, int HoldSeconds, bool Headed, bool Draw, string Look)
    {
        public const string Classic = "classic";

        /// <summary>The looks as the create form's test ids and the page's data-look name them (CAP-07-BR-01).</summary>
        private static readonly string[] Looks = [Classic, "name-stickers", "game-show", "prize-balls", "arcade", "space-launch", "carnival", "movie-night", "campfire", "corkboard", "halloween", "winter-holidays", "spring", "summer", "fall", "winter"];

        /// <summary>The browser code that shows this look's names; both answer the same calls (session-looks plan A4).</summary>
        public string Display => Look == Classic ? "window.starfield" : "window.nameboard";

        public const string Usage = """
            Usage: dotnet run --project tools/load/PickAName.LoadTest -- --url <base address> [options]
                   dotnet run --project tools/load/PickAName.LoadTest -- install
              --phones <n>        phones to enter (default 500, CAP-03-CFG-02)
              --min-free-mb <n>   stop adding phones when this machine has less free memory (default 2048)
              --browsers <n>      Chromium browsers the phones are spread over (default 4)
              --renderers <n>     renderer processes per phone browser (default 4)
              --hold-seconds <n>  keep every phone open this long after the entries (default 60)
              --headed            show the browser windows
              --draw              after the entries, press Show Winner and time the landing (CAP-05)
              --look <look>       classic (default), name-stickers, game-show or prize-balls (CAP-07)
            """;

        public static LoadOptions Parse(string[] args)
        {
            Uri? url = null;
            int phones = 500, minFree = 2048, browsers = 4, renderers = 4, hold = 60;
            var headed = false;
            var draw = false;
            var look = Classic;
            for (var i = 0; i < args.Length; i++)
            {
                string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value.");
                int NextInt(int min) =>
                    int.TryParse(Next(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= min
                        ? n
                        : throw new ArgumentException($"{args[i - 1]} needs a whole number of at least {min}.");

                switch (args[i])
                {
                    case "--url":
                        url = Uri.TryCreate(Next().TrimEnd('/'), UriKind.Absolute, out var u) ? u : throw new ArgumentException("--url must be an absolute address.");
                        break;
                    case "--phones": phones = NextInt(1); break;
                    case "--min-free-mb": minFree = NextInt(0); break;
                    case "--browsers": browsers = NextInt(1); break;
                    case "--renderers": renderers = NextInt(1); break;
                    case "--hold-seconds": hold = NextInt(0); break;
                    case "--headed": headed = true; break;
                    case "--draw": draw = true; break;
                    case "--look":
                        look = Next();
                        if (!Looks.Contains(look))
                        {
                            throw new ArgumentException($"--look must be one of {string.Join(", ", Looks)}.");
                        }

                        break;
                    default: throw new ArgumentException($"Unknown option {args[i]}.");
                }
            }

            return new LoadOptions(url ?? throw new ArgumentException("--url is required."), phones, minFree, browsers, renderers, hold, headed, draw, look);
        }
    }

    internal sealed partial class LoadRun(LoadOptions options)
    {
        /// <summary>The pass line (plan A18): entries on the host within 2 seconds at the 95th percentile.</summary>
        private const double PassP95Milliseconds = 2000;

        /// <summary>
        /// --draw's pass line: the 3-second reveal (CAP-05-CFG-01) plus the 2 seconds every host tab has to
        /// show the landing (CAP-05-BR-07, CAP-03-BR-09), from the press to the overlay.
        /// </summary>
        private const double PassDrawMilliseconds = 3000 + 2000;

        private static readonly TimeSpan PageTimeout = TimeSpan.FromSeconds(60);

        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly Dictionary<string, TimeSpan> _pressed = [];
        private readonly Dictionary<string, TimeSpan> _seenOnHost = [];
        private readonly List<string> _failures = [];
        private readonly List<string> _circuitErrors = [];
        private readonly Lock _gate = new();
        private long _peakUsedBytes;

        [GeneratedRegex(@"/join/([A-Za-z0-9]{12})$")]
        private static partial Regex HostScreenUrl();

        public async Task<int> RunAsync()
        {
            var startedUtc = DateTime.UtcNow;
            var startUsed = MachineMemory.UsedBytes();
            Report($"Target {options.Url}, {options.Phones} phones, {options.Look} look. Machine memory in use at start: {MachineMemory.Describe(startUsed)}.");
            if (startUsed is null)
            {
                Report("This machine's free memory can't be read (no /proc/meminfo), so --min-free-mb can't stop the run early.");
            }

            using var playwright = await Playwright.CreateAsync();

            // The host gets a browser of its own: its starfield animates every name on every frame, as on
            // the projector laptop, and must not share a renderer process with phones.
            await using var hostBrowser = await playwright.Chromium.LaunchAsync(new() { Headless = !options.Headed });
            var hostContext = await hostBrowser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 800 } });
            hostContext.SetDefaultTimeout((float)PageTimeout.TotalMilliseconds);
            var hostPage = await hostContext.NewPageAsync();
            var sessionId = await CreateSessionAsync(hostPage);
            var joinUrl = $"{options.Url.AbsoluteUri.TrimEnd('/')}/join/{sessionId}";
            Report($"Session {sessionId} created (keeps disconnected entrants). Join link: {joinUrl}");
            await WatchNamesAsync(hostPage);

            // Plan A18: phones are spread over a few Chromium browsers, each limited to a few renderer
            // processes. Pre-build review Phase 2, M5: one context per browser for all its phones. Each page
            // gets the cookie the site issues on its first response; once that page's circuit has started
            // the cookie is cleared, so the next page is issued a new one and is a new device
            // (CAP-04-BR-03). The circuit carries its credential in the page's persisted state, not the
            // cookie.
            var phoneBrowsers = new List<IBrowser>();
            var phoneContexts = new List<IBrowserContext>();
            for (var b = 0; b < options.Browsers; b++)
            {
                var phoneBrowser = await playwright.Chromium.LaunchAsync(new()
                {
                    Headless = !options.Headed,
                    Args = [$"--renderer-process-limit={options.Renderers}"],
                });
                phoneBrowsers.Add(phoneBrowser);
                var context = await phoneBrowser.NewContextAsync(new() { ViewportSize = new() { Width = 390, Height = 844 } });
                context.SetDefaultTimeout((float)PageTimeout.TotalMilliseconds);
                await context.RouteAsync("**/*", route =>
                    IsHeavyOrForeign(route.Request) ? route.AbortAsync() : route.ContinueAsync());
                phoneContexts.Add(context);
            }

            var pages = new List<IPage>();
            var entries = new List<Task>();
            var reached = 0;
            for (var i = 1; i <= options.Phones; i++)
            {
                SampleMemory();
                if (MachineMemory.AvailableBytes() is { } available && available < options.MinFreeMegabytes * 1024L * 1024L)
                {
                    Report($"Stopping at {reached} phones: this machine has {available / (1024 * 1024)} MB free, under --min-free-mb {options.MinFreeMegabytes}.");
                    break;
                }

                var name = $"load-{i}";
                var phones = phoneContexts[(i - 1) % phoneContexts.Count];
                IPage page;
                try
                {
                    page = await phones.NewPageAsync();
                    WatchConsole(page, name);
                    pages.Add(page);
                    await page.GotoAsync(joinUrl, new() { WaitUntil = WaitUntilState.DOMContentLoaded });
                    // The form renders only once the circuit is interactive.
                    await page.GetByTestId("entry-form").WaitForAsync(new() { State = WaitForSelectorState.Visible });
                }
                catch (Exception ex) when (ex is PlaywrightException or TimeoutException)
                {
                    Fail($"{name}: the entry form never showed ({ex.Message.Split('\n')[0]}).");
                    await phones.ClearCookiesAsync();
                    continue;
                }

                await phones.ClearCookiesAsync();
                entries.Add(EnterAsync(page, name));
                reached++;
                if (reached % 50 == 0)
                {
                    Report($"{reached} phones open; machine memory in use {MachineMemory.Describe(MachineMemory.UsedBytes())}.");
                }
            }

            await Task.WhenAll(entries);
            Report($"{reached} phones opened; {_pressed.Count} pressed Join Session. Waiting for the host's screen...");
            await WaitForHostAsync(TimeSpan.FromSeconds(30));
            var draw = options.Draw ? await DrawAsync(hostPage) : null;
            var connectionDown = await CountConnectionDownAsync(pages);
            SampleMemory();

            var passed = Summarize(reached, connectionDown, startUsed, draw);

            if (options.HoldSeconds > 0)
            {
                Report($"Holding {pages.Count} phones and the host open for {options.HoldSeconds} s, for the server's metrics...");
                await Task.Delay(TimeSpan.FromSeconds(options.HoldSeconds));
            }

            Report($"Run window for the Azure portal (UTC): {startedUtc:yyyy-MM-dd HH:mm:ss} to {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}.");
            foreach (var phoneBrowser in phoneBrowsers)
            {
                await phoneBrowser.DisposeAsync();
            }

            return passed ? 0 : 1;
        }

        private async Task<string> CreateSessionAsync(IPage hostPage)
        {
            await hostPage.GotoAsync($"{options.Url.AbsoluteUri.TrimEnd('/')}/new");
            await hostPage.Locator("[data-testid=create-session][data-interactive=yes]").WaitForAsync();
            await hostPage.GetByLabel("Session name").FillAsync("Load test");
            await hostPage.GetByTestId($"look-{options.Look}").CheckAsync();
            await Assertions.Expect(hostPage.Locator("[data-look]")).ToHaveAttributeAsync("data-look", options.Look);
            await hostPage.GetByTestId("create-button").ClickAsync();
            await Assertions.Expect(hostPage).ToHaveURLAsync(HostScreenUrl(), new() { Timeout = (float)PageTimeout.TotalMilliseconds });
            await hostPage.GetByTestId("host-screen").WaitForAsync();
            await hostPage.WaitForFunctionAsync($"() => {options.Display} && {options.Display}.isRunning()");
            if (options.Look != LoadOptions.Classic)
            {
                // The name board shows only in the standard view, so the entries are timed against it (CAP-07-BR-07).
                await hostPage.GetByTestId("shrink-qr").ClickAsync();
                await hostPage.GetByTestId("show-winner").WaitForAsync();
            }

            return HostScreenUrl().Match(hostPage.Url).Groups[1].Value;
        }

        /// <summary>
        /// Plan A18: the host page reports each name the first time it appears in the starfield or on the name board, through an
        /// exposed function, so the time is taken on this process's clock. It polls every 50 ms. While the
        /// session is in the enlarged QR view (where a new session opens, CAP-03-BR-13) the names are read
        /// from its list, which the room sees, not from the hidden starfield (big-qr plan A7).
        /// </summary>
        private async Task WatchNamesAsync(IPage hostPage)
        {
            await hostPage.ExposeFunctionAsync<string, bool>("__loadSeen", name =>
            {
                var at = _clock.Elapsed;
                lock (_gate)
                {
                    _seenOnHost.TryAdd(name, at);
                }

                return true;
            });
            await hostPage.EvaluateAsync($$"""
                () => {
                  const seen = new Set();
                  setInterval(() => {
                    const list = document.querySelector('[data-testid=entrant-list]');
                    const names = list
                      ? Array.from(list.querySelectorAll('[data-testid=entrant-list-name]'), e => e.textContent)
                      : {{options.Display}}.currentNames();
                    for (const name of names) {
                      if (!seen.has(name)) { seen.add(name); window.__loadSeen(name); }
                    }
                  }, 50);
                }
                """);
        }

        /// <summary>The landing as --draw measured it; Failure is null when it landed.</summary>
        private sealed record DrawRun(double PressToOverlayMs, string? Winner, int Names, string? Failure);

        /// <summary>
        /// CAP-05 plan Phase 4: presses Show Winner on the host and times the press to the overlay, then checks
        /// the starfield or the name board has the overlay's name as the winner, with every name in hand.
        /// </summary>
        private async Task<DrawRun> DrawAsync(IPage hostPage)
        {
            Report("Pressing Show Winner...");
            try
            {
                // CAP-03-BR-14: no Show Winner in the enlarged QR view; shrink it first (big-qr plan A7).
                var shrink = hostPage.GetByTestId("shrink-qr");
                if (await shrink.CountAsync() > 0)
                {
                    await shrink.ClickAsync();
                }

                var button = hostPage.GetByTestId("show-winner");
                await Assertions.Expect(button).ToBeEnabledAsync(new() { Timeout = (float)PageTimeout.TotalMilliseconds });
                var pressed = _clock.Elapsed;
                await button.ClickAsync();
                var overlay = hostPage.GetByTestId("winner-overlay");
                // Classic's overlay is "🏆 <name> 🏆"; the other looks have the name in a display of their own (CAP-07-BR-08).
                var classic = options.Look == LoadOptions.Classic;
                var shown = classic ? overlay : overlay.GetByTestId("winner-name");
                await Assertions.Expect(shown).ToHaveTextAsync(new Regex(classic ? "^🏆 .+ 🏆$" : ".+"), new() { Timeout = (float)PageTimeout.TotalMilliseconds });
                var landedMs = (_clock.Elapsed - pressed).TotalMilliseconds;
                var text = (await shown.TextContentAsync())!.Trim();
                var winner = classic ? text["🏆 ".Length..^" 🏆".Length] : text;
                await hostPage.WaitForFunctionAsync($"name => {options.Display}.currentWinner() === name", winner,
                    new() { Timeout = (float)PageTimeout.TotalMilliseconds });
                // The board shows only the names that fit; allNames is everyone it takes turns with.
                var names = await hostPage.EvaluateAsync<int>($"() => {options.Display}.{(classic ? "currentNames" : "allNames")}().length");
                return new DrawRun(landedMs, winner, names, null);
            }
            catch (Exception ex) when (ex is PlaywrightException or TimeoutException)
            {
                return new DrawRun(0, null, 0, ex.Message.Split('\n')[0]);
            }
        }

        private async Task EnterAsync(IPage page, string name)
        {
            try
            {
                await page.GetByTestId("entrant-name-input").FillAsync(name);
                var pressed = _clock.Elapsed;
                lock (_gate)
                {
                    _pressed[name] = pressed;
                }

                await page.GetByTestId("join-button").ClickAsync();
                await page.GetByTestId("entered-view").WaitForAsync(new() { State = WaitForSelectorState.Visible });
            }
            catch (Exception ex) when (ex is PlaywrightException or TimeoutException)
            {
                Fail($"{name}: the entered view never showed ({ex.Message.Split('\n')[0]}).");
            }
        }

        private async Task WaitForHostAsync(TimeSpan limit)
        {
            var deadline = _clock.Elapsed + limit;
            while (_clock.Elapsed < deadline)
            {
                lock (_gate)
                {
                    if (_pressed.Keys.All(_seenOnHost.ContainsKey))
                    {
                        return;
                    }
                }

                await Task.Delay(100);
            }
        }

        /// <summary>Phones whose connection is down or failed at the end (ReconnectModal.razor.js sets body[data-connection]).</summary>
        private static async Task<int> CountConnectionDownAsync(List<IPage> pages)
        {
            var down = 0;
            foreach (var page in pages.Where(p => !p.IsClosed))
            {
                try
                {
                    var state = await page.EvaluateAsync<string?>("() => document.body.dataset.connection ?? null");
                    if (state is "down" or "failed")
                    {
                        down++;
                    }
                }
                catch (PlaywrightException)
                {
                    down++;
                }
            }

            return down;
        }

        private bool Summarize(int reached, int connectionDown, long? startUsed, DrawRun? draw)
        {
            List<double> latencies;
            int missing;
            lock (_gate)
            {
                latencies = _pressed
                    .Where(p => _seenOnHost.ContainsKey(p.Key))
                    .Select(p => (_seenOnHost[p.Key] - p.Value).TotalMilliseconds)
                    .Order()
                    .ToList();
                missing = _pressed.Count - latencies.Count;
            }

            Report("");
            Report("Result");
            Report($"  Phones reached:            {reached} of {options.Phones}");
            Report($"  Entries on the host:       {latencies.Count} ({missing} never appeared within 30 s)");
            if (latencies.Count > 0)
            {
                Report($"  Entry to host, ms:         p50 {Percentile(latencies, 0.50):F0}, p95 {Percentile(latencies, 0.95):F0}, max {latencies[^1]:F0}");
            }

            Report($"  Failures:                  {_failures.Count}");
            foreach (var failure in _failures.Take(10))
            {
                Report($"    {failure}");
            }

            Report($"  Circuit errors (console):  {_circuitErrors.Count}");
            foreach (var error in _circuitErrors.Take(10))
            {
                Report($"    {error}");
            }

            if (draw is not null)
            {
                Report(draw.Failure is null
                    ? $"  Draw, press to overlay:    {draw.PressToOverlayMs:F0} ms (reveal 3,000 ms), landed on one of {draw.Names} names"
                    : $"  Draw:                      never landed ({draw.Failure})");
            }

            Report($"  Phones disconnected at end: {connectionDown}");
            var peak = Interlocked.Read(ref _peakUsedBytes);
            Report($"  This machine's memory:     {MachineMemory.Describe(startUsed)} at start, {MachineMemory.Describe(peak == 0 ? null : peak)} at peak");
            if (startUsed is { } start && peak > start && reached > 0)
            {
                Report($"  Per phone, roughly:        {(peak - start) / reached / (1024 * 1024)} MB");
            }

            var passed = reached == options.Phones
                && missing == 0
                && _failures.Count == 0
                && _circuitErrors.Count == 0
                && connectionDown == 0
                && latencies.Count > 0
                && Percentile(latencies, 0.95) <= PassP95Milliseconds
                && (draw is null || (draw.Failure is null && draw.PressToOverlayMs <= PassDrawMilliseconds));
            Report(passed
                ? "PASS on this machine's side. Now read the container's CPU and memory for the run window (README)."
                : "FAIL: see above.");
            return passed;
        }

        /// <summary>Nearest-rank percentile of a sorted list.</summary>
        private static double Percentile(List<double> sorted, double p) =>
            sorted[Math.Clamp((int)Math.Ceiling(p * sorted.Count) - 1, 0, sorted.Count - 1)];

        /// <summary>Plan A18: phones stay light. No images, fonts or media, and nothing from another host.</summary>
        private bool IsHeavyOrForeign(IRequest request) =>
            request.ResourceType is "image" or "font" or "media"
            || !Uri.TryCreate(request.Url, UriKind.Absolute, out var url)
            || (url.Scheme is "http" or "https" && !string.Equals(url.Host, options.Url.Host, StringComparison.OrdinalIgnoreCase));

        private void WatchConsole(IPage page, string name)
        {
            page.Console += (_, message) =>
            {
                // Requests this tool aborts on purpose (images, fonts, other hosts) log as failed loads.
                if (message.Type == "error" && !message.Text.StartsWith("Failed to load resource", StringComparison.Ordinal))
                {
                    lock (_gate)
                    {
                        _circuitErrors.Add($"{name}: {message.Text}");
                    }
                }
            };
            page.PageError += (_, error) =>
            {
                lock (_gate)
                {
                    _circuitErrors.Add($"{name}: {error}");
                }
            };
        }

        private void SampleMemory()
        {
            if (MachineMemory.UsedBytes() is { } used && used > Interlocked.Read(ref _peakUsedBytes))
            {
                Interlocked.Exchange(ref _peakUsedBytes, used);
            }
        }

        private void Fail(string message)
        {
            lock (_gate)
            {
                _failures.Add(message);
            }
        }

        private void Report(string line) => Console.WriteLine(line.Length == 0 ? "" : $"[{_clock.Elapsed.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)}] {line}");
    }

    /// <summary>This machine's memory, from /proc/meminfo (Linux and WSL). Null where it can't be read.</summary>
    internal static class MachineMemory
    {
        public static long? AvailableBytes() => Read("MemAvailable:");

        public static long? UsedBytes() => Read("MemTotal:") is { } total && AvailableBytes() is { } available ? total - available : null;

        public static string Describe(long? bytes) => bytes is { } b ? $"{b / (1024.0 * 1024 * 1024):F1} GB" : "unknown";

        private static long? Read(string key)
        {
            const string path = "/proc/meminfo";
            if (!File.Exists(path))
            {
                return null;
            }

            foreach (var line in File.ReadLines(path))
            {
                if (line.StartsWith(key, StringComparison.Ordinal))
                {
                    var kilobytes = line[key.Length..].Trim().Split(' ')[0];
                    return long.TryParse(kilobytes, NumberStyles.None, CultureInfo.InvariantCulture, out var kb) ? kb * 1024 : null;
                }
            }

            return null;
        }
    }
}
