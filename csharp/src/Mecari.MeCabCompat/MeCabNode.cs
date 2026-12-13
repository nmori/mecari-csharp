namespace MeCab;

/// <summary>MeCab node status (<c>MECAB_NOR_NODE</c> ...).</summary>
public enum MeCabNodeStat
{
    Nor = 0,
    Unk = 1,
    Bos = 2,
    Eos = 3,
    EON = 4,
}

/// <summary>One pronunciation part of a Mecari token (numbers etc. have several).</summary>
/// <param name="Pron">Hiragana pronunciation (or a special value such as <c>sil-m</c>).</param>
/// <param name="HasAccent">The model predicts pitch accents (<c>*_pitch</c> models).</param>
/// <param name="PhraseStart">This part starts an accent phrase.</param>
/// <param name="AccentType">Accent nucleus: 1-based mora where the pitch falls; 0 = flat (heiban).</param>
/// <param name="Foreign">Pronunciation guessed from a foreign-script spelling.</param>
public sealed record MecariPronPart(string Pron, bool HasAccent, bool PhraseStart, int AccentType, bool Foreign);

/// <summary>
/// A morpheme, shaped like MeCab's <c>mecab_node_t</c> (and MeCab.DotNet's
/// <c>MeCabNode</c>). Nodes form a doubly linked list from the BOS node to the
/// EOS node.
/// <para>
/// <see cref="Feature"/> uses the IPADIC layout
/// (<c>品詞,品詞細分類1,品詞細分類2,品詞細分類3,活用型,活用形,原形,読み,発音</c>), but Mecari
/// does not predict parts of speech or lemmas: those fields are <c>*</c>.
/// 読み and 発音 are Mecari's prediction in katakana. With a readings model
/// (<c>mecari_readings*</c>) both are the reading (トウキョウ); with a
/// pronunciation model (<c>mecari_prons*</c>) both are the pronunciation
/// (トーキョー). Unknown words have 7 fields, as in MeCab.
/// </para>
/// </summary>
public sealed class MeCabNode
{
    internal MeCabNode() { }

    // ---- mecab_node_t ------------------------------------------------------

    public MeCabNode? Prev { get; internal set; }
    public MeCabNode? Next { get; internal set; }

    /// <summary>The surface as written in the input (not normalized).</summary>
    public string Surface { get; internal set; } = "";

    /// <summary>CSV features, IPADIC layout (see the class summary).</summary>
    public string Feature { get; internal set; } = "";

    /// <summary>Length of the surface in UTF-8 bytes, as in MeCab.</summary>
    public int Length { get; internal set; }

    /// <summary>Length including the preceding whitespace, in UTF-8 bytes.</summary>
    public int RLength { get; internal set; }

    /// <summary>UTF-8 byte offset of the surface in the input.</summary>
    public int BPos { get; internal set; }

    /// <summary>UTF-8 byte offset just after the surface.</summary>
    public int EPos { get; internal set; }

    public MeCabNodeStat Stat { get; internal set; }

    /// <summary>Always true: Mecari returns the best path only.</summary>
    public bool IsBest => true;

    // Not computed by Mecari; kept for source compatibility.
    public ushort PosId => 0;
    public byte CharType => 0;
    public float Alpha => 0;
    public float Beta => 0;
    public float Prob => 0;
    public short WCost => 0;
    public long Cost => 0;

    /// <summary>The <paramref name="index"/>-th CSV field of <see cref="Feature"/>, or null.</summary>
    public string? GetFeatureAt(int index)
    {
        string[] fields = Feature.Split(',');
        return index >= 0 && index < fields.Length ? fields[index] : null;
    }

    // ---- IPADIC field names (as in NMeCab's MeCabIpaDicNode) ----------------

    public string? PartsOfSpeech => GetFeatureAt(0);
    public string? PartsOfSpeechSection1 => GetFeatureAt(1);
    public string? PartsOfSpeechSection2 => GetFeatureAt(2);
    public string? PartsOfSpeechSection3 => GetFeatureAt(3);
    public string? ConjugatedForm => GetFeatureAt(4);
    public string? Inflection => GetFeatureAt(5);
    public string? OriginalForm => GetFeatureAt(6);

    /// <summary>読み (katakana), or null for unknown words.</summary>
    public string? Reading => GetFeatureAt(7);

    /// <summary>発音 (katakana), or null for unknown words.</summary>
    public string? Pronunciation => GetFeatureAt(8);

    // ---- Mecari extras ------------------------------------------------------

    /// <summary>The surface after input normalization (e.g. Ｇｏｏｇｌｅ → Google).</summary>
    public string NormalizedSurface { get; internal set; } = "";

    /// <summary>Pronunciation parts with pitch accents (empty for BOS/EOS).</summary>
    public IReadOnlyList<MecariPronPart> Prons { get; internal set; } = [];

    /// <summary>The whole pronunciation in hiragana (parts concatenated; special values skipped).</summary>
    public string Pron { get; internal set; } = "";

    /// <summary>
    /// Pronunciation with accent marks in Mecari's notation: <c>^</c> starts an
    /// accent phrase and <c>!</c> follows the mora where the pitch falls,
    /// e.g. <c>^とーきょ!ー</c>. Parts are separated by a space. Without pitch
    /// accents this equals the pronunciation.
    /// </summary>
    public string AccentedPron { get; internal set; } = "";

    /// <summary>Whether any part has a pitch accent (<c>*_pitch</c> models).</summary>
    public bool HasAccent => Prons.Any(p => p.HasAccent);

    /// <summary>Whether the token starts an accent phrase.</summary>
    public bool PhraseStart => Prons.Count > 0 && Prons[0].PhraseStart;

    /// <summary>Accent type of the first part (0 = flat), or null without pitch accents.</summary>
    public int? AccentType => Prons.Count > 0 && Prons[0].HasAccent ? Prons[0].AccentType : null;

    /// <summary>Read out as a number, date, amount of money, ... (Mecari's semiotic class).</summary>
    public bool IsSemiotic { get; internal set; }

    public override string ToString() => Stat switch
    {
        MeCabNodeStat.Bos => "BOS",
        MeCabNodeStat.Eos => "EOS",
        _ => $"{Surface}\t{Feature}",
    };
}
