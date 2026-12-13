namespace MeCab;

/// <summary>
/// Tagger options, in the spirit of MeCab's command-line arguments.
/// <see cref="Parse(string?)"/> understands the MeCab arguments that make
/// sense for Mecari:
/// <list type="bullet">
/// <item><c>-d DIR</c>, <c>--dicdir=DIR</c>: directory with the Mecari models (or a model file).</item>
/// <item><c>-m FILE</c>, <c>--model=FILE</c> (Mecari only): the model file to use.</item>
/// <item><c>-O TYPE</c>, <c>-OTYPE</c>, <c>--output-format-type=TYPE</c>: <c>wakati</c>, <c>yomi</c>,
/// <c>mecari</c> (surface and accent-marked pronunciation), or empty for the default format.</item>
/// <item><c>-r</c>/<c>--rcfile</c>, <c>-u</c>/<c>--userdic</c>, <c>-l</c>/<c>--lattice-level</c>,
/// <c>-a</c>/<c>--all-morphs</c>, <c>-p</c>/<c>--partial</c>, <c>-t</c>/<c>--theta</c>,
/// <c>-c</c>/<c>--cost-factor</c>, <c>-C</c>/<c>--allocate-sentence</c>: accepted and ignored.</item>
/// </list>
/// Other arguments (e.g. <c>-N</c>, <c>-F</c> node formats) throw <see cref="ArgumentException"/>.
/// </summary>
public sealed class MeCabParam
{
    /// <summary>Directory containing <c>mecari_*.bin.xz</c> (MeCab's dicdir). A model file also works.</summary>
    public string? DicDir { get; set; }

    /// <summary>Model file. Takes precedence over <see cref="DicDir"/>.</summary>
    public string? ModelPath { get; set; }

    /// <summary><c>""</c> (default), <c>"wakati"</c>, <c>"yomi"</c> or <c>"mecari"</c>.</summary>
    public string OutputFormatType { get; set; } = "";

    private static readonly HashSet<string> IgnoredWithValue =
        ["-r", "--rcfile", "-u", "--userdic", "-l", "--lattice-level", "-t", "--theta", "-c", "--cost-factor"];

    private static readonly HashSet<string> IgnoredFlags =
        ["-a", "--all-morphs", "-p", "--partial", "-C", "--allocate-sentence", "-P", "--dump-config"];

    private static readonly HashSet<string> KnownFormats = ["", "wakati", "yomi", "mecari"];

    /// <summary>Parses a MeCab argument string such as <c>"-Owakati -d /path/to/models"</c>.</summary>
    public static MeCabParam Parse(string? arg) =>
        Parse(string.IsNullOrWhiteSpace(arg) ? [] : SplitArgs(arg));

    /// <summary>Parses MeCab arguments (argv without the program name).</summary>
    public static MeCabParam Parse(IReadOnlyList<string> args)
    {
        var p = new MeCabParam();
        for (int i = 0; i < args.Count; i++)
        {
            string a = args[i];
            string? NextValue()
            {
                if (i + 1 >= args.Count) throw new ArgumentException($"option '{a}' requires an argument");
                return args[++i];
            }

            (string name, string? inline) = SplitInline(a);
            switch (name)
            {
                case "-d":
                case "--dicdir":
                    p.DicDir = inline ?? NextValue();
                    break;
                case "-m":
                case "--model":
                    p.ModelPath = inline ?? NextValue();
                    break;
                case "-O":
                case "--output-format-type":
                    p.OutputFormatType = inline ?? NextValue() ?? "";
                    break;
                default:
                    if (IgnoredWithValue.Contains(name))
                    {
                        if (inline is null) NextValue();
                    }
                    else if (!IgnoredFlags.Contains(name))
                    {
                        throw new ArgumentException($"unrecognized option '{a}' (Mecari's MeCab compatibility layer)");
                    }
                    break;
            }
        }
        if (!KnownFormats.Contains(p.OutputFormatType))
        {
            throw new ArgumentException(
                $"unknown output format type '{p.OutputFormatType}' (supported: wakati, yomi, mecari, or default)");
        }
        return p;
    }

    // "--name=value" → (name, value); "-Ovalue" / "-dvalue" → ("-O", value).
    private static (string Name, string? Inline) SplitInline(string a)
    {
        if (a.StartsWith("--", StringComparison.Ordinal))
        {
            int eq = a.IndexOf('=');
            return eq < 0 ? (a, null) : (a[..eq], a[(eq + 1)..]);
        }
        if (a.Length > 2 && a[0] == '-' && a[1] != '-') return (a[..2], a[2..]);
        return (a, null);
    }

    // Splits like a shell: whitespace-separated, "double" or 'single' quotes group.
    internal static List<string> SplitArgs(string s)
    {
        var result = new List<string>();
        var current = new System.Text.StringBuilder();
        bool inToken = false;
        char quote = '\0';
        foreach (char c in s)
        {
            if (quote != '\0')
            {
                if (c == quote) quote = '\0';
                else current.Append(c);
            }
            else if (c is '"' or '\'')
            {
                quote = c;
                inToken = true;
            }
            else if (char.IsWhiteSpace(c))
            {
                if (inToken) result.Add(current.ToString());
                current.Clear();
                inToken = false;
            }
            else
            {
                current.Append(c);
                inToken = true;
            }
        }
        if (inToken) result.Add(current.ToString());
        return result;
    }
}
