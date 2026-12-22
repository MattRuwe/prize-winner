using System.Buffers;
using System.Globalization;
using System.Text;

namespace PickAName.Core.Sessions;

/// <summary>A name after CAP-04-CALC-01 steps 1 to 4: the text kept and shown, and its length.</summary>
public readonly record struct PreparedName(string Text, int Length)
{
    /// <summary>CAP-04-CALC-01 step 3: no visible character remains.</summary>
    public bool IsEmpty => Length == 0;
}

/// <summary>
/// CAP-04-CALC-01: preparing and comparing entrant names (plan A3). Pure, and never throws on what a
/// browser can send.
/// </summary>
public static class EntrantName
{
    // Plan A3: blank fillers that are letters or symbols by category but show nothing.
    private static readonly HashSet<int> BlankFillers = [0x115F, 0x1160, 0x3164, 0xFFA0, 0x2800];

    /// <summary>
    /// CAP-04-CALC-01 steps 1 to 5. The text is walked by rune: a lone surrogate is dropped (never
    /// thrown on); line breaks and tabs become spaces, other control characters are dropped; every
    /// white-space character counts as a space; the ends are trimmed and inner runs become one space.
    /// Letter case is kept as typed (step 5).
    /// </summary>
    public static PreparedName Prepare(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return new PreparedName("", 0);
        }

        var text = new StringBuilder(raw.Length);
        var pendingSpace = false;
        var hasVisible = false;
        var rest = raw.AsSpan();
        while (!rest.IsEmpty)
        {
            var status = Rune.DecodeFromUtf16(rest, out var rune, out var consumed);
            rest = rest[consumed..];
            if (status != OperationStatus.Done)
            {
                // A lone surrogate: dropped (plan A3).
                continue;
            }

            // Step 1: line breaks and tabs are spaces (they are control characters and white space).
            if (Rune.IsWhiteSpace(rune))
            {
                pendingSpace = true;
                continue;
            }

            // Step 1: other control characters are dropped.
            if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.Control)
            {
                continue;
            }

            // Step 2: a run of spaces inside the name becomes one; none at either end.
            if (pendingSpace && text.Length > 0)
            {
                text.Append(' ');
            }

            pendingSpace = false;
            text.Append(rune.ToString());
            hasVisible |= IsVisible(rune);
        }

        // Step 3: only spaces or invisible characters means empty.
        if (!hasVisible)
        {
            return new PreparedName("", 0);
        }

        var kept = text.ToString();

        // Step 4: user-perceived characters, as CAP-03-BR-01 counts session names.
        return new PreparedName(kept, new StringInfo(kept).LengthInTextElements);
    }

    /// <summary>
    /// CAP-04-CALC-01 step 6: the form two names are compared in. One standard character form (NFC),
    /// invisible formatting characters dropped, and letter case fully folded per rune: upper then
    /// lower casing (so both Greek sigmas meet), then CaseFolding.txt's full mappings (ß to "ss").
    /// Accents still count: "Jose" and "José" differ.
    /// </summary>
    public static string Key(string prepared)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        var composed = prepared.Normalize(NormalizationForm.FormC);
        var key = new StringBuilder(composed.Length);
        foreach (var rune in composed.EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.Format)
            {
                continue;
            }

            if (CaseFoldFull.Map.TryGetValue(rune.Value, out var full))
            {
                key.Append(full);
                continue;
            }

            var folded = Rune.ToLowerInvariant(Rune.ToUpperInvariant(rune));
            key.Append(CaseFoldFull.Map.TryGetValue(folded.Value, out var foldedFull) ? foldedFull : folded.ToString());
        }

        return key.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Plan A3: visible means not white space, not a format character and not a blank filler.</summary>
    private static bool IsVisible(Rune rune) =>
        !Rune.IsWhiteSpace(rune)
        && Rune.GetUnicodeCategory(rune) != UnicodeCategory.Format
        && !BlankFillers.Contains(rune.Value);
}
