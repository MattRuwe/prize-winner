namespace PickAName.UI.Components.Sessions;

/// <summary>The entrant phone's own text, where the session engine has no say (the connection is the browser's).</summary>
public static class EntrantMessages
{
    /// <summary>CAP-04-WARN-06, the same text as CAP-03-WARN-05 (ReconnectModal.razor; plan A16).</summary>
    public const string CantReach = "Can't reach Pick-a-Name right now. Check your connection and try again.";
}
