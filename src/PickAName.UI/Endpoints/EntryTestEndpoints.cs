using System.Security.Cryptography;
using PickAName.Core.Sessions;

namespace PickAName.UI.Endpoints;

/// <summary>
/// The CAP-04 test endpoints the E2E suite drives (CAP-04 plan A17, pre-build review M1, m3).
/// Development only, mapped from <see cref="TestEndpoints.MapTestEndpoints"/>, and each handler checks
/// again (PR-TEST-11).
/// </summary>
public static class EntryTestEndpoints
{
    /// <summary>The highest <c>count</c> one call may seed: CAP-03-CFG-02's upper bound.</summary>
    public const int MaxSeedCount = 2000;

    /// <summary>
    /// The synthetic circuit id a seeded entrant is attached with: it never disconnects, so seeded
    /// entrants stay Connected and are never removed (plan A17, pre-build review m3).
    /// </summary>
    public static string NewSeedCircuitId() => "test-" + Guid.NewGuid().ToString("N");

    internal static void MapEntryTestEndpoints(this IEndpointRouteBuilder app, RouteGroupBuilder group)
    {
        // Enters names through TryEnter, each from a fresh random browser credential. One body of
        // { name }, { names: [...] } or { count: n } (n generated names, "Entrant 1" and up, skipping
        // taken ones). Every name is tried. 200 when all entered; 409 when any was refused as full
        // (CAP-04-BR-04); 422 when any was refused for its name (CAP-04-BR-01, BR-02); 404 when the
        // session is unknown or ended (TryEnter answered Ended); 400 for a malformed body.
        group.MapPost("/sessions/{id}/entrants", (
            string id,
            AddEntrantRequest? request,
            IWebHostEnvironment environment,
            RaffleSessionService sessions) =>
        {
            if (!environment.IsDevelopment())
            {
                return Results.NotFound();
            }

            var body = request ?? new AddEntrantRequest(null, null, null);
            var given = (body.Name is not null ? 1 : 0) + (body.Names is not null ? 1 : 0) + (body.Count is not null ? 1 : 0);
            if (given != 1 || body.Names is { Length: 0 } || body.Count is < 1 or > MaxSeedCount)
            {
                return Results.BadRequest();
            }

            var entered = new List<SeedEntry>();
            var refused = new List<SeedRefusal>();
            if (body.Count is { } count)
            {
                var next = 1;
                while (entered.Count < count)
                {
                    var name = "Entrant " + next++;
                    var result = Enter(sessions, id, name);
                    if (result.Outcome == EntryOutcome.NameTaken)
                    {
                        continue;
                    }

                    if (!Record(result, name, entered, refused))
                    {
                        break;
                    }
                }
            }
            else
            {
                foreach (var name in body.Names ?? [body.Name!])
                {
                    if (!Record(Enter(sessions, id, name), name, entered, refused))
                    {
                        break;
                    }
                }
            }

            if (refused.Any(r => r.Outcome == nameof(EntryOutcome.Ended)))
            {
                return Results.NotFound();
            }

            var report = new
            {
                entrantId = entered.Count > 0 ? entered[0].EntrantId : null,
                entered,
                refused,
            };
            if (refused.Any(r => r.Outcome == nameof(EntryOutcome.Full)))
            {
                return Results.Json(report, statusCode: StatusCodes.Status409Conflict);
            }

            return refused.Count > 0
                ? Results.Json(report, statusCode: StatusCodes.Status422UnprocessableEntity)
                : Results.Ok(report);
        });

        // A session's entrants: [{ entrantId, name, connected, hasWon }], in join order; 404 when
        // unknown or ended (pre-build review M1). Phase 2's E2E waits read it.
        group.MapGet("/sessions/{id}/entrants", (string id, IWebHostEnvironment environment, RaffleSessionService sessions) =>
        {
            if (!environment.IsDevelopment())
            {
                return Results.NotFound();
            }

            var rows = sessions.ListEntrants(id);
            return rows is null
                ? Results.NotFound()
                : Results.Ok(rows.Select(r => new { entrantId = r.EntrantId, name = r.Name, connected = r.Connected, hasWon = r.HasWon }));
        });

        // Removes, now, every disconnected entrant of a session that doesn't keep them, as if
        // CAP-04-CFG-01 had passed (CAP-04-UC-03, plan A17). { removed: n }; 404 when unknown or ended.
        group.MapPost("/sessions/{id}/remove-disconnected", (string id, IWebHostEnvironment environment, RaffleSessionService sessions) =>
        {
            if (!environment.IsDevelopment())
            {
                return Results.NotFound();
            }

            var removed = sessions.RemoveDisconnectedNow(id);
            return removed is null ? Results.NotFound() : Results.Ok(new { removed });
        });
    }

    private static EntryResult Enter(RaffleSessionService sessions, string id, string name)
    {
        // A fresh 256-bit credential, as CAP-03's cookie carries, so each name is its own device.
        var credential = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var result = sessions.TryEnter(id, credential, name, NewSeedCircuitId(), static _ => { }, static _ => { });

        // Nothing listens to a seeded entry; the circuit stays attached and connected.
        result.Subscription?.Dispose();
        return result;
    }

    /// <summary>False when nothing more can be entered (the session ended or is full).</summary>
    private static bool Record(EntryResult result, string name, List<SeedEntry> entered, List<SeedRefusal> refused)
    {
        if (result.Success)
        {
            entered.Add(new SeedEntry(name, result.EntrantId!));
            return true;
        }

        refused.Add(new SeedRefusal(name, result.Outcome.ToString(), result.ErrorMessage));
        return result.Outcome is not (EntryOutcome.Ended or EntryOutcome.Full);
    }

    /// <summary>The one-name body CAP-03 Phase 3's tests send, or a list of names, or a count.</summary>
    public sealed record AddEntrantRequest(string? Name, string[]? Names, int? Count);

    private sealed record SeedEntry(string Name, string EntrantId);

    private sealed record SeedRefusal(string Name, string Outcome, string? Message);
}
