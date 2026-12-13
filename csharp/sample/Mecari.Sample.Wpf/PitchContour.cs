namespace Mecari.Sample.Wpf;

/// <summary>
/// Turns Mecari's accent annotations into a Tokyo-style pitch contour.
/// Within an accent phrase the first mora is low and the second rises, unless
/// the accent nucleus is on the first mora (then only the first mora is
/// high). Pitch stays high up to the nucleus mora and is low after it. Mecari
/// gives, per pronunciation part, whether it starts a phrase and the nucleus
/// position (1-based mora within that part; 0 = none).
/// </summary>
public static class PitchContour
{
    /// <param name="High">null when the part has no accent annotation.</param>
    /// <param name="Edge">Pitch changes between the previous mora of the phrase and this one.</param>
    public sealed record Cell(string Mora, bool? High, bool Edge, bool PhraseStart);

    /// <summary>Cells per token, per pronunciation part.</summary>
    public static List<List<List<Cell>>> ForLine(IReadOnlyList<TokenResult> tokens)
    {
        bool inPhrase = false;
        int k = 0;              // mora index within the phrase
        bool dropped = false;   // the nucleus has passed
        bool? prev = null;      // previous mora's pitch within the phrase
        var result = new List<List<List<Cell>>>(tokens.Count);
        foreach (TokenResult token in tokens)
        {
            var parts = new List<List<Cell>>(token.Prons.Count);
            foreach (PronResult part in token.Prons)
            {
                var cells = new List<Cell>(part.Moras.Count);
                if (part.Special)
                {
                    inPhrase = false;
                }
                else if (!part.HasAccent)
                {
                    inPhrase = false;
                    cells.AddRange(part.Moras.Select(m => new Cell(m, null, false, false)));
                }
                else
                {
                    if (part.PhraseStart)
                    {
                        inPhrase = true;
                        k = 0;
                        dropped = false;
                        prev = null;
                    }
                    int nucleus = part.AccentType;
                    for (int i = 0; i < part.Moras.Count; i++)
                    {
                        bool phraseStart = part.PhraseStart && i == 0;
                        if (!inPhrase)
                        {
                            cells.Add(new Cell(part.Moras[i], null, false, phraseStart));
                            continue;
                        }
                        bool high = !dropped && (k == 0 ? nucleus == 1 && i == 0 : true);
                        cells.Add(new Cell(part.Moras[i], high, prev is not null && prev != high, phraseStart));
                        prev = high;
                        if (!dropped && nucleus > 0 && i + 1 == nucleus) dropped = true;
                        k++;
                    }
                }
                parts.Add(cells);
            }
            result.Add(parts);
        }
        return result;
    }
}
