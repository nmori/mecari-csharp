using System.Collections.Concurrent;
using System.Text;
using Mecari.WebDemo;

namespace MeCab;

/// <summary>
/// A MeCab-style tagger backed by Mecari: <c>Create</c>, <c>Parse</c>,
/// <c>ParseToNode</c>, <c>ParseToNodes</c>, like MeCab.DotNet's
/// <c>MeCabTagger</c>. Unlike MeCab, a tagger is thread-safe, and models are
/// shared between taggers (creating a second tagger for the same model is cheap).
/// <para>
/// Output differs from MeCab in what is predicted: no parts of speech or
/// lemmas (those feature fields are <c>*</c>), but readings/pronunciations and,
/// with <c>*_pitch</c> models, pitch accents (<see cref="MeCabNode.Prons"/>,
/// <see cref="MeCabNode.AccentedPron"/>). Segmentation follows Mecari's model
/// and can differ from IPADIC.
/// </para>
/// </summary>
public sealed class MeCabTagger : IDisposable
{
    /// <summary>Model files tried, in order, when only a directory is given.</summary>
    public static readonly IReadOnlyList<string> DefaultModelFiles =
    [
        "mecari_readings_pitch.bin.xz",
        "mecari_readings.bin.xz",
        "mecari_prons_pitch.bin.xz",
        "mecari_prons.bin.xz",
        "mecari_tenji.bin.xz",
    ];

    private static readonly ConcurrentDictionary<string, Lazy<MecariWebDemoEngine>> Engines =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly MecariWebDemoEngine _engine;
    private bool _disposed;

    private MeCabTagger(MeCabParam param)
    {
        Param = param;
        ModelPath = ResolveModelPath(param);
        ModelId = ModelIdFromPath(ModelPath);
        string key = Path.GetFullPath(ModelPath);
        _engine = Engines.GetOrAdd(key, path => new Lazy<MecariWebDemoEngine>(() =>
        {
            var engine = new MecariWebDemoEngine();
            engine.LoadModelFile(ModelIdFromPath(path), path);
            return engine;
        })).Value;
    }

    /// <summary>Creates a tagger from MeCab-style arguments, e.g. <c>"-Owakati"</c> or <c>"-d models"</c>.</summary>
    public static MeCabTagger Create(string? arg = null) => new(MeCabParam.Parse(arg));

    /// <summary>Creates a tagger from MeCab-style argv (without the program name).</summary>
    public static MeCabTagger Create(string[] args) => new(MeCabParam.Parse(args));

    public static MeCabTagger Create(MeCabParam param) => new(param);

    /// <summary>Version string, as <c>mecab_version()</c>.</summary>
    public static string Version => "0.996 (Mecari C# MeCab compatibility layer)";

    public MeCabParam Param { get; }

    /// <summary>The Mecari model file in use.</summary>
    public string ModelPath { get; }

    /// <summary>The model's name, e.g. <c>mecari_readings_pitch</c>.</summary>
    public string ModelId { get; }

    /// <summary>Output format used by <see cref="Parse"/> (<c>-O</c>).</summary>
    public string OutputFormatType
    {
        get => Param.OutputFormatType;
        set => Param.OutputFormatType = value ?? "";
    }

    /// <summary>
    /// Analyzes <paramref name="sentence"/> and formats it like <c>mecab</c>:
    /// <list type="bullet">
    /// <item>default: <c>surface\tfeature</c> per morpheme, then <c>EOS</c>;</item>
    /// <item><c>wakati</c>: surfaces separated by spaces;</item>
    /// <item><c>yomi</c>: the readings (katakana) concatenated;</item>
    /// <item><c>mecari</c>: <c>surface\taccent-marked pronunciation</c> per morpheme, then <c>EOS</c>.</item>
    /// </list>
    /// Each input line is analyzed separately and ends its own block, as with
    /// the <c>mecab</c> command.
    /// </summary>
    public string Parse(string sentence)
    {
        var sb = new StringBuilder();
        foreach (List<MeCabNode> line in AnalyzeLines(sentence))
        {
            switch (Param.OutputFormatType)
            {
                case "wakati":
                    foreach (MeCabNode n in line) sb.Append(n.Surface).Append(' ');
                    sb.Append('\n');
                    break;
                case "yomi":
                    foreach (MeCabNode n in line) sb.Append(n.Reading ?? n.Surface);
                    sb.Append('\n');
                    break;
                case "mecari":
                    foreach (MeCabNode n in line) sb.Append(n.Surface).Append('\t').Append(n.AccentedPron).Append('\n');
                    sb.Append("EOS\n");
                    break;
                default:
                    foreach (MeCabNode n in line) sb.Append(n.Surface).Append('\t').Append(n.Feature).Append('\n');
                    sb.Append("EOS\n");
                    break;
            }
        }
        return sb.ToString();
    }

    /// <summary>
    /// Analyzes <paramref name="sentence"/> and returns the BOS node; follow
    /// <see cref="MeCabNode.Next"/> to the EOS node (like <c>parseToNode</c>).
    /// </summary>
    public MeCabNode ParseToNode(string sentence)
    {
        var bos = new MeCabNode { Stat = MeCabNodeStat.Bos, Feature = BosEosFeature };
        MeCabNode last = bos;
        int end = 0;
        foreach (List<MeCabNode> line in AnalyzeLines(sentence))
        {
            foreach (MeCabNode n in line)
            {
                last.Next = n;
                n.Prev = last;
                last = n;
                end = n.EPos;
            }
        }
        var eos = new MeCabNode
        {
            Stat = MeCabNodeStat.Eos,
            Feature = BosEosFeature,
            BPos = end,
            EPos = end,
            Prev = last,
        };
        last.Next = eos;
        return bos;
    }

    /// <summary>All nodes from BOS to EOS (like MeCab.DotNet's <c>ParseToNodes</c>).</summary>
    public IEnumerable<MeCabNode> ParseToNodes(string sentence)
    {
        for (MeCabNode? n = ParseToNode(sentence); n is not null; n = n.Next) yield return n;
    }

    /// <summary>The morphemes without BOS/EOS (like NMeCab's <c>Parse</c>).</summary>
    public MeCabNode[] ParseToArray(string sentence) =>
        ParseToNodes(sentence).Where(n => n.Stat is MeCabNodeStat.Nor or MeCabNodeStat.Unk).ToArray();

    public void Dispose()
    {
        // Models are shared between taggers and kept for the process lifetime.
        _disposed = true;
    }

    // ---- Analysis -------------------------------------------------------------

    internal const string BosEosFeature = "BOS/EOS,*,*,*,*,*,*,*,*";
    private const string UnknownFeature = "*,*,*,*,*,*,*";

    private List<List<MeCabNode>> AnalyzeLines(string sentence)
    {
        ArgumentNullException.ThrowIfNull(sentence);
        ObjectDisposedException.ThrowIf(_disposed, this);
        var lines = new List<List<MeCabNode>>();
        int lineStart = 0; // UTF-8 byte offset of the line in the input
        foreach (string rawLine in sentence.Split('\n'))
        {
            string line = rawLine.EndsWith('\r') ? rawLine[..^1] : rawLine;
            if (line.Trim().Length > 0) lines.Add(AnalyzeLine(line, lineStart));
            lineStart += Encoding.UTF8.GetByteCount(rawLine) + 1;
        }
        return lines;
    }

    private List<MeCabNode> AnalyzeLine(string line, int lineStart)
    {
        WebDemoAnalysisResult result = _engine.Analyze(ModelId, line);
        var nodes = new List<MeCabNode>(result.Tokens.Count);
        foreach (WebDemoToken token in result.Tokens)
        {
            var prons = token.PronParts
                .Select(p => new MecariPronPart(p.Pronunciation, p.HasAccent, p.PhraseStart, p.AccentType,
                                                p.IsForeignScript))
                .ToList();
            int wsBytes = Encoding.UTF8.GetByteCount(token.LeadingWhitespace);
            var node = new MeCabNode
            {
                Surface = token.Surface,
                NormalizedSurface = token.NormalizedSurface,
                BPos = lineStart + token.OrigByteBegin,
                EPos = lineStart + token.OrigByteEnd,
                Length = token.OrigByteEnd - token.OrigByteBegin,
                RLength = token.OrigByteEnd - token.OrigByteBegin + wsBytes,
                Prons = prons,
                IsSemiotic = token.IsSemiotic,
            };
            FillPronunciation(node);
            nodes.Add(node);
        }
        return nodes;
    }

    private static void FillPronunciation(MeCabNode node)
    {
        var pron = new StringBuilder();
        var accented = new StringBuilder();
        bool unknown = false;
        foreach (MecariPronPart part in node.Prons)
        {
            if (part.Pron is "*" or "")
            {
                unknown = true;
                continue;
            }
            if (MecariWebDemoEngine.IsSpecialPronunciation(part.Pron)) continue; // sil-*, ∅: no sound
            pron.Append(part.Pron);
            if (accented.Length > 0) accented.Append(' ');
            if (part.HasAccent && part.PhraseStart) accented.Append('^');
            List<string> moras = MecariWebDemoEngine.SplitIntoMorasForRuby(part.Pron);
            for (int i = 0; i < moras.Count; i++)
            {
                accented.Append(moras[i]);
                if (part.HasAccent && part.AccentType == i + 1) accented.Append('!');
            }
        }
        node.Pron = pron.ToString();
        node.AccentedPron = accented.ToString();

        if (unknown && pron.Length == 0)
        {
            node.Stat = MeCabNodeStat.Unk;
            node.Feature = UnknownFeature;
            return;
        }
        node.Stat = MeCabNodeStat.Nor;
        // Symbols (。、 etc.) have no pronunciation: like IPADIC, their reading is the surface.
        string reading = pron.Length > 0 ? MecariWebDemoEngine.ToKatakana(pron.ToString()) : node.Surface;
        node.Feature = $"*,*,*,*,*,*,*,{reading},{reading}";
    }

    // ---- Model lookup ---------------------------------------------------------

    private static string ModelIdFromPath(string path)
    {
        string name = Path.GetFileName(path);
        foreach (string ext in new[] { ".bin.xz", ".bin", ".xz" })
        {
            if (name.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) return name[..^ext.Length];
        }
        return name;
    }

    private static string ResolveModelPath(MeCabParam param)
    {
        if (!string.IsNullOrEmpty(param.ModelPath))
        {
            if (!File.Exists(param.ModelPath)) throw new FileNotFoundException("Mecari model not found", param.ModelPath);
            return param.ModelPath;
        }
        if (!string.IsNullOrEmpty(param.DicDir) && File.Exists(param.DicDir)) return param.DicDir;

        var dirs = new List<string>();
        if (!string.IsNullOrEmpty(param.DicDir)) dirs.Add(param.DicDir);
        else
        {
            string? env = Environment.GetEnvironmentVariable("MECARI_MODELS_DIR");
            if (!string.IsNullOrEmpty(env)) dirs.Add(env);
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                for (DirectoryInfo? d = new(start); d is not null; d = d.Parent)
                {
                    dirs.Add(Path.Combine(d.FullName, ".models"));
                    dirs.Add(Path.Combine(d.FullName, "csharp", ".models"));
                }
            }
        }
        foreach (string dir in dirs)
        {
            foreach (string file in DefaultModelFiles)
            {
                string path = Path.Combine(dir, file);
                if (File.Exists(path)) return path;
            }
        }
        throw new FileNotFoundException(
            "No Mecari model found. Pass -d <models directory> or -m <model file>, or set MECARI_MODELS_DIR. " +
            $"Looked for {string.Join(", ", DefaultModelFiles)} in: {string.Join("; ", dirs.Distinct().Take(6))}...");
    }
}
