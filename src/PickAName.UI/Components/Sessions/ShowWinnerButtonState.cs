using PickAName.Core.Sessions;

namespace PickAName.UI.Components.Sessions;

/// <summary>
/// Whether **Show Winner** is enabled in this tab (CAP-05-BR-06, BR-13; plan Phase 4; pre-build review
/// Phase 4, m2). The session decides through CanDraw; the tab adds only that a press is held from the
/// click until a newer snapshot shows its effect. A refused draw (RevealInProgress, NoEntrants, Locked,
/// Ended, NotHost, QrEnlarged from a stale tab, CAP-03-BR-14) lets go at once, so a lost race never leaves
/// the button dead.
/// </summary>
/// <param name="Pending">A press is waiting for the snapshot that shows it.</param>
/// <param name="PressedAtVersion">The version on screen at the press.</param>
public sealed record ShowWinnerButtonState(bool Pending, long PressedAtVersion)
{
    public static ShowWinnerButtonState Idle { get; } = new(false, 0);

    public bool IsEnabled(bool canDraw) => canDraw && !Pending;

    /// <summary>The click: held until a newer snapshot or a refusal.</summary>
    public static ShowWinnerButtonState Pressed(long versionOnScreen) => new(true, versionOnScreen);

    /// <summary>Draw answered. Only a started draw stays held, and only until a newer snapshot has shown.</summary>
    public ShowWinnerButtonState Answered(DrawOutcome outcome, long versionOnScreen) =>
        Pending && outcome == DrawOutcome.Started && versionOnScreen <= PressedAtVersion ? this : Idle;

    /// <summary>A snapshot was shown: one newer than the press lets go.</summary>
    public ShowWinnerButtonState SnapshotShown(long version) =>
        Pending && version > PressedAtVersion ? Idle : this;
}
