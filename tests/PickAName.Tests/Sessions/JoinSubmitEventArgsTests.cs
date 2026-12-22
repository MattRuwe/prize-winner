using PickAName.UI.Components.Sessions;

namespace PickAName.Tests.Sessions;

/// <summary>
/// The entry form enters the name the browser had in the field at the submit, not the bound value
/// (CAP-04 plan A16; CAP-04-BR-13, AC-04-27).
/// </summary>
[TestClass]
public class JoinSubmitEventArgsTests
{
    // AC-04-27: the name was edited to "Sam Lee 2" while disconnected, so the server still holds "Sam Lee".
    [TestMethod]
    public void AC_04_27_TheNameInTheFieldAtTheSubmitWinsOverTheBoundValue()
    {
        var name = JoinSubmitEventArgs.NameToEnter(new JoinSubmitEventArgs { Name = "Sam Lee 2" }, "Sam Lee");

        Assert.AreEqual("Sam Lee 2", name);
    }

    // AC-04-27: a field cleared while disconnected is sent empty, and refused with WARN-01 by the engine.
    [TestMethod]
    public void AC_04_27_AFieldClearedWhileDisconnectedIsSentEmpty()
    {
        var name = JoinSubmitEventArgs.NameToEnter(new JoinSubmitEventArgs { Name = "" }, "Sam Lee");

        Assert.AreEqual("", name);
    }

    // Plan A16: with no value from the browser (no marked field found), the bound value stands in.
    [TestMethod]
    public void WithNoValueFromTheBrowserTheBoundValueStandsIn()
    {
        Assert.AreEqual("Sam Lee", JoinSubmitEventArgs.NameToEnter(new JoinSubmitEventArgs { Name = null }, "Sam Lee"));
        Assert.AreEqual("Sam Lee", JoinSubmitEventArgs.NameToEnter(null, "Sam Lee"));
    }
}
