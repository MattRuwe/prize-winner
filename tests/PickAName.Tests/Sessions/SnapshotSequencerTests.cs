using PickAName.Core.Sessions;

namespace PickAName.Tests.Sessions;

/// <summary>CAP-04 plan A7: an entrant view orders its EntryState callbacks by the session's version.</summary>
[TestClass]
public class SnapshotSequencerTests
{
    // Plan A7
    [TestMethod]
    public void AcceptByVersionDropsOlderAndEqualVersions()
    {
        var sequencer = new SnapshotSequencer();

        Assert.IsTrue(sequencer.Accept(5L), "5 is newer than nothing");
        Assert.IsFalse(sequencer.Accept(4L), "4 arrived after 5");
        Assert.IsFalse(sequencer.Accept(5L), "5 again");
        Assert.IsTrue(sequencer.Accept(6L));

        Assert.IsTrue(sequencer.AcceptEnded());
        Assert.IsFalse(sequencer.Accept(7L), "nothing after Ended");
    }
}
