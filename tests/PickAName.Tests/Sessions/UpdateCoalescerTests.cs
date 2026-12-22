using Microsoft.Extensions.Time.Testing;
using PickAName.UI.Components.Sessions;

namespace PickAName.Tests.Sessions;

/// <summary>
/// The host screen's starfield updates: at most one per 250 ms, carrying the latest names (plan A7;
/// CAP-03-BR-09, PR-OPS-12).
/// </summary>
[TestClass]
public class UpdateCoalescerTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 21, 18, 0, 0, TimeSpan.Zero);

    // Plan A7: 10 changes within 200 ms give one call at 250 ms carrying the tenth list; a change at
    // 600 ms gives a second call, 250 ms later, at 850 ms.
    [TestMethod]
    public void ABurstWithin250MsSendsOneUpdateWithTheLatestNames()
    {
        var time = new FakeTimeProvider(Start);
        var sent = new List<(double AtMs, string[] Names)>();
        using var coalescer = new UpdateCoalescer<string[]>(time, TimeSpan.FromMilliseconds(250),
            names => sent.Add(((time.GetUtcNow() - Start).TotalMilliseconds, names)));

        // Changes at 0, 20, 40, ... 180 ms: ten in all, the last holding ten names.
        for (var i = 1; i <= 10; i++)
        {
            coalescer.Post(Enumerable.Range(1, i).Select(n => $"Entrant {n}").ToArray());
            if (i < 10)
            {
                time.Advance(TimeSpan.FromMilliseconds(20));
            }
        }

        time.Advance(TimeSpan.FromMilliseconds(69));   // 249 ms
        Assert.IsEmpty(sent, "Sent before the window ended.");

        time.Advance(TimeSpan.FromMilliseconds(1));    // 250 ms
        Assert.HasCount(1, sent);
        Assert.AreEqual(250, sent[0].AtMs);
        CollectionAssert.AreEqual(
            new[] { "Entrant 1", "Entrant 2", "Entrant 3", "Entrant 4", "Entrant 5", "Entrant 6", "Entrant 7", "Entrant 8", "Entrant 9", "Entrant 10" },
            sent[0].Names);

        time.Advance(TimeSpan.FromMilliseconds(350));  // 600 ms: quiet since 250 ms, nothing more sent
        Assert.HasCount(1, sent);

        coalescer.Post(["Ana"]);
        time.Advance(TimeSpan.FromMilliseconds(249));  // 849 ms
        Assert.HasCount(1, sent);
        time.Advance(TimeSpan.FromMilliseconds(1));    // 850 ms
        Assert.HasCount(2, sent);
        Assert.AreEqual(850, sent[1].AtMs);
        CollectionAssert.AreEqual(new[] { "Ana" }, sent[1].Names);

        time.Advance(TimeSpan.FromSeconds(5));
        Assert.HasCount(2, sent, "A window with no change sends nothing.");
    }

    // CAP-03-BR-09: a lone change reaches the starfield within 250 ms.
    [TestMethod]
    public void AQuietChangeIsSentWithin250Ms()
    {
        var time = new FakeTimeProvider(Start);
        var sent = new List<(double AtMs, string[] Names)>();
        using var coalescer = new UpdateCoalescer<string[]>(time, TimeSpan.FromMilliseconds(250),
            names => sent.Add(((time.GetUtcNow() - Start).TotalMilliseconds, names)));

        time.Advance(TimeSpan.FromSeconds(1));
        coalescer.Post(["Ana", "Ben"]);
        time.Advance(TimeSpan.FromMilliseconds(250));

        Assert.HasCount(1, sent);
        Assert.AreEqual(1250, sent[0].AtMs);
        CollectionAssert.AreEqual(new[] { "Ana", "Ben" }, sent[0].Names);
    }

    [TestMethod]
    public void NothingIsSentAfterDispose()
    {
        var time = new FakeTimeProvider(Start);
        var sent = 0;
        var coalescer = new UpdateCoalescer<string[]>(time, TimeSpan.FromMilliseconds(250), _ => sent++);

        coalescer.Post(["Ana"]);
        coalescer.Dispose();
        coalescer.Post(["Ben"]);
        time.Advance(TimeSpan.FromSeconds(1));

        Assert.AreEqual(0, sent);
    }
}
