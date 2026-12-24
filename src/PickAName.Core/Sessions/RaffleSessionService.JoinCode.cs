namespace PickAName.Core.Sessions;

/// <summary>Joining with a typed code (CAP-04-UC-04; join-code plan A3).</summary>
public sealed partial class RaffleSessionService
{
    /// <summary>CAP-04-CFG-04 in <see cref="TimeProvider.GetTimestamp"/> units (PR-DATA-07).</summary>
    private long WrongCodeWindow => _options.WrongCodeWindowSeconds * _time.TimestampFrequency;

    /// <summary>
    /// CAP-04-UC-04 step 3: which session a typed code leads to, or why none.
    /// <paramref name="connectionKey"/> is <see cref="ConnectionKey.For"/> of the page request's address. The
    /// wait, the lookup and the count share one locked step, so a burst of guesses can't pass the limit
    /// (CAP-04-BR-16). Records no activity event (CAP-04-DEC-21) and logs neither the code nor the key.
    /// </summary>
    public JoinByCodeResult JoinByCode(string? typed, string connectionKey)
    {
        ArgumentException.ThrowIfNullOrEmpty(connectionKey);

        // CAP-04-BR-14: a badly formed code is refused the same way during a wait, and is never counted.
        var code = JoinCodes.Prepare(typed);
        if (code is null)
        {
            return JoinByCodeResult.Refused(JoinByCodeOutcome.Invalid, EntryMessages.CodeInvalid);
        }

        lock (_store.Gate)
        {
            var now = _time.GetTimestamp();

            // CAP-04-BR-16: every code is refused, right or wrong, and the try doesn't lengthen the wait.
            if (_store.WrongCodes.IsWaiting(connectionKey, now))
            {
                return JoinByCodeResult.Refused(JoinByCodeOutcome.Waiting,
                    EntryMessages.TooManyWrongCodes(_options.WrongCodeWindowSeconds));
            }

            // CAP-04-BR-15: a right code is never counted.
            if (_store.FindByJoinCode(code) is { } session)
            {
                return new JoinByCodeResult(JoinByCodeOutcome.Found, null, session.Id);
            }

            // CAP-04-BR-15: never used and ended get the same answer. The code that starts the wait gets it too.
            _store.WrongCodes.Add(connectionKey, now, _options.MaxWrongCodes, WrongCodeWindow);
            return JoinByCodeResult.Refused(JoinByCodeOutcome.NotFound, EntryMessages.CodeNotFound);
        }
    }
}
