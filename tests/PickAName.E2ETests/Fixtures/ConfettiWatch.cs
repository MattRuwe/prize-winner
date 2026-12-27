namespace PickAName.E2ETests.Fixtures;

/// <summary>
/// Confetti in one page (CAP-07-BR-09, AC-07-14, AC-07-23). "No confetti" can only be checked once the page has been
/// asked for some and said no, so this counts the times it was asked, from the moment the page loads. Install it
/// before the page is opened; it stays through a refresh, and the counts start over with the page.
/// </summary>
public static class ConfettiWatch
{
    // confetti.js sets window.confetti; this wraps the call the phone makes, and changes nothing it does.
    private const string CountAsks = """
        (() => {
          let confetti;
          window.__confettiAsked = 0;
          Object.defineProperty(window, 'confetti', {
            configurable: true,
            get: () => confetti,
            set: value => {
              const once = value.fallOnce;
              value.fallOnce = (...args) => {
                const fell = once(...args);
                window.__confettiAsked++;
                return fell;
              };
              confetti = value;
            },
          });
        })();
        """;

    public static Task InstallAsync(IBrowserContext device) => device.AddInitScriptAsync(CountAsks);

    /// <summary>Waits until confetti has fallen this many times in the page since it was loaded.</summary>
    public static Task ExpectFallsAsync(IPage page, int times, float? timeoutMs = null) =>
        page.WaitForFunctionAsync("times => window.confetti.fallCount() === times", times, new() { Timeout = timeoutMs });

    /// <summary>Waits until a phone has asked for its confetti at least once since it was loaded.</summary>
    public static Task ExpectAskedAsync(IPage page) => page.WaitForFunctionAsync("() => window.__confettiAsked > 0");

    /// <summary>How many times confetti has fallen since the page was loaded. Read once settled.</summary>
    public static Task<int> FallsAsync(IPage page) => page.EvaluateAsync<int>("() => window.confetti.fallCount()");

    /// <summary>The pieces in the page now.</summary>
    public static Task<int> PiecesAsync(IPage page) => page.EvaluateAsync<int>("() => window.confetti.pieceCount()");

    public static Task ExpectNoPiecesAsync(IPage page, float? timeoutMs = null) =>
        page.WaitForFunctionAsync("() => window.confetti.pieceCount() === 0", null, new() { Timeout = timeoutMs });
}
