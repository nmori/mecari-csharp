namespace MeCab;

// The API of MeCab's official SWIG binding (mecab-*/csharp, also used by the
// Python/Ruby/Java bindings): lowerCamel / snake_case members on Tagger and
// Node. Code written against it can switch to Mecari by referencing this
// assembly; see MeCabNode for what the features contain.

#pragma warning disable IDE1006 // Naming: members follow MeCab's SWIG binding.

/// <summary>MeCab SWIG-binding style tagger: <c>new Tagger("-Owakati").parse(text)</c>.</summary>
public class Tagger : IDisposable
{
    private readonly MeCabTagger _tagger;

    public Tagger() : this("") { }

    public Tagger(string arg) => _tagger = MeCabTagger.Create(arg);

    public Tagger(string[] argv) => _tagger = MeCabTagger.Create(argv);

    /// <summary>The underlying <see cref="MeCabTagger"/>.</summary>
    public MeCabTagger Inner => _tagger;

    public string parse(string str) => _tagger.Parse(str);

    public Node parseToNode(string str) => new(_tagger.ParseToNode(str));

    /// <summary>As MeCab: the n-best output. Mecari returns the best result only.</summary>
    public string parseNBest(uint n, string str) => _tagger.Parse(str);

    public string version() => MeCabTagger.Version;

    public static string version_() => MeCabTagger.Version;

    public string what() => "";

    public void Dispose()
    {
        _tagger.Dispose();
        GC.SuppressFinalize(this);
    }
}

/// <summary>MeCab SWIG-binding style node (<c>node.surface</c>, <c>node.feature</c>, <c>node.next</c>).</summary>
public class Node
{
    internal Node(MeCabNode node) => Inner = node;

    /// <summary>The underlying <see cref="MeCabNode"/> (with Mecari's accent information).</summary>
    public MeCabNode Inner { get; }

    public Node? prev => Inner.Prev is { } p ? new Node(p) : null;
    public Node? next => Inner.Next is { } n ? new Node(n) : null;
    public string surface => Inner.Surface;
    public string feature => Inner.Feature;
    public uint length => (uint)Inner.Length;
    public uint rlength => (uint)Inner.RLength;
    public uint id => 0;
    public ushort rcAttr => 0;
    public ushort lcAttr => 0;
    public ushort posid => Inner.PosId;
    public byte char_type => Inner.CharType;
    public byte stat => (byte)Inner.Stat;
    public byte isbest => 1;
    public float alpha => Inner.Alpha;
    public float beta => Inner.Beta;
    public float prob => Inner.Prob;
    public short wcost => Inner.WCost;
    public long cost => Inner.Cost;

    public override string ToString() => Inner.ToString();
}

/// <summary>MeCab node status constants, as in the SWIG binding.</summary>
public static class MeCabConstants
{
    public const int MECAB_NOR_NODE = 0;
    public const int MECAB_UNK_NODE = 1;
    public const int MECAB_BOS_NODE = 2;
    public const int MECAB_EOS_NODE = 3;
    public const int MECAB_EON_NODE = 4;
}
