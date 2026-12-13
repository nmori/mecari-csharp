using System.Text;
using MeCab;
using Mecari.Deps.Testing;
using static MeCab.MeCabApi;

namespace Mecari.MeCabCompat.Tests;

public class MeCabParamTest
{
    [Fact]
    public void ParsesMeCabArguments()
    {
        MeCabParam p = MeCabParam.Parse("-Owakati -d \"C:/my models\" -r /etc/mecabrc --all-morphs");
        Assert.Equal("wakati", p.OutputFormatType);
        Assert.Equal("C:/my models", p.DicDir);

        p = MeCabParam.Parse(["-O", "yomi", "--dicdir=dir", "--model=x.bin.xz"]);
        Assert.Equal("yomi", p.OutputFormatType);
        Assert.Equal("dir", p.DicDir);
        Assert.Equal("x.bin.xz", p.ModelPath);

        Assert.Equal("", MeCabParam.Parse((string?)null).OutputFormatType);
    }

    [Fact]
    public void RejectsUnsupportedArguments()
    {
        Assert.Throws<ArgumentException>(() => MeCabParam.Parse("-N2"));
        Assert.Throws<ArgumentException>(() => MeCabParam.Parse("-Ochasen"));
        Assert.Throws<ArgumentException>(() => MeCabParam.Parse("-d"));
    }
}

public class MeCabTaggerTest
{
    private static string ModelsDir()
    {
        string dir = RepoPaths.ModelsDir;
        Assert.SkipUnless(File.Exists(Path.Combine(dir, "mecari_readings_pitch.bin.xz")) &&
                          File.Exists(Path.Combine(dir, "mecari_prons_pitch.bin.xz")),
                          "models not downloaded");
        return dir;
    }

    private static string Model(string id) => Path.Combine(ModelsDir(), id + ".bin.xz");

    [Fact]
    public void DefaultOutputLooksLikeMeCab()
    {
        using MeCabTagger tagger = MeCabTagger.Create($"-d \"{ModelsDir()}\"");
        Assert.Equal("mecari_readings_pitch", tagger.ModelId);
        string output = tagger.Parse("東京都に行きました。");
        Assert.Equal(
            "東京\t*,*,*,*,*,*,*,トウキョウ,トウキョウ\n" +
            "都\t*,*,*,*,*,*,*,ト,ト\n" +
            "に\t*,*,*,*,*,*,*,ニ,ニ\n" +
            "行き\t*,*,*,*,*,*,*,イキ,イキ\n" +
            "まし\t*,*,*,*,*,*,*,マシ,マシ\n" +
            "た\t*,*,*,*,*,*,*,タ,タ\n" +
            "。\t*,*,*,*,*,*,*,。,。\n" +
            "EOS\n",
            output);
    }

    [Fact]
    public void WakatiYomiAndMecariFormats()
    {
        string m = Model("mecari_prons_pitch");
        Assert.Equal("東京 都 に 行き まし た 。 \n", MeCabTagger.Create($"-Owakati -m \"{m}\"").Parse("東京都に行きました。"));
        Assert.Equal("トーキョートニイキマシタ。\n", MeCabTagger.Create($"-Oyomi -m \"{m}\"").Parse("東京都に行きました。"));
        string mecari = MeCabTagger.Create($"-Omecari -m \"{m}\"").Parse("東京都に行きました。");
        Assert.StartsWith("東京\t^とーきょ!ー\n都\tと\n", mecari);
        Assert.EndsWith("EOS\n", mecari);
    }

    [Fact]
    public void EachLineEndsWithEos()
    {
        using MeCabTagger tagger = MeCabTagger.Create($"-m \"{Model("mecari_readings")}\"");
        string output = tagger.Parse("今日は。\r\n\n明日。");
        Assert.Equal(2, output.Split('\n').Count(l => l == "EOS"));
    }

    [Fact]
    public void NodesFormADoublyLinkedListWithByteOffsets()
    {
        using MeCabTagger tagger = MeCabTagger.Create($"-m \"{Model("mecari_prons_pitch")}\"");
        const string text = "ＧｏｏｇｌｅのMecari 東京";
        MeCabNode bos = tagger.ParseToNode(text);
        Assert.Equal(MeCabNodeStat.Bos, bos.Stat);
        Assert.Equal("BOS/EOS,*,*,*,*,*,*,*,*", bos.Feature);

        var nodes = new List<MeCabNode>();
        MeCabNode n = bos.Next!;
        for (; n.Stat != MeCabNodeStat.Eos; n = n.Next!)
        {
            Assert.Same(n, n.Prev!.Next);
            nodes.Add(n);
        }
        Assert.Same(nodes[^1], n.Prev);

        Assert.Equal(["Ｇｏｏｇｌｅ", "の", "Mecari", "東京"], nodes.Select(x => x.Surface));
        Assert.Equal("Google", nodes[0].NormalizedSurface);
        Assert.Equal("ぐーぐる", nodes[0].Pron);
        Assert.True(nodes[0].Prons[0].Foreign);
        Assert.Equal("グーグル", nodes[0].Reading);

        byte[] utf8 = Encoding.UTF8.GetBytes(text);
        foreach (MeCabNode x in nodes)
        {
            Assert.Equal(x.Surface, Encoding.UTF8.GetString(utf8, x.BPos, x.Length));
            Assert.Equal(x.EPos - x.BPos, x.Length);
        }
        MeCabNode tokyo = nodes[3];
        Assert.Equal(6, tokyo.Length);
        Assert.Equal(7, tokyo.RLength); // includes the preceding space
        // Same as `mecari-cli mecari_analyze`: 東京(と!ーきょー), not phrase-initial here.
        Assert.True(tokyo.HasAccent);
        Assert.Equal(1, tokyo.AccentType);
        Assert.False(tokyo.PhraseStart);
        Assert.Equal("と!ーきょー", tokyo.AccentedPron);
        Assert.Equal("^ぐーぐる", nodes[0].AccentedPron);
        Assert.Equal(utf8.Length, n.BPos);
    }

    [Fact]
    public void ParseToNodesAndArray()
    {
        using MeCabTagger tagger = MeCabTagger.Create($"-m \"{Model("mecari_readings_pitch")}\"");
        List<MeCabNode> all = tagger.ParseToNodes("3時15分に1,234円").ToList();
        Assert.Equal(MeCabNodeStat.Bos, all[0].Stat);
        Assert.Equal(MeCabNodeStat.Eos, all[^1].Stat);
        MeCabNode[] morphs = tagger.ParseToArray("3時15分に1,234円");
        Assert.Equal(all.Count - 2, morphs.Length);
        MeCabNode money = morphs.Single(x => x.Surface == "1,234");
        Assert.True(money.IsSemiotic);
        Assert.Equal("センニヒャクサンジュウヨ", money.Reading);
        Assert.Equal("*", money.PartsOfSpeech);
        Assert.Equal(money.Reading, money.Pronunciation);
    }

    [Fact]
    public void SwigStyleTagger()
    {
        using var tagger = new Tagger($"-m \"{Model("mecari_readings")}\"");
        Node? node = tagger.parseToNode("東京に行く");
        var surfaces = new List<string>();
        for (; node is not null; node = node.next)
        {
            if (node.stat is MeCabConstants.MECAB_BOS_NODE or MeCabConstants.MECAB_EOS_NODE) continue;
            surfaces.Add(node.surface);
            Assert.Equal(node.surface.Length * 3u, node.length);
        }
        Assert.Equal(["東京", "に", "行く"], surfaces);
        Assert.Contains("東京\t*,*,*,*,*,*,*,トウキョウ,トウキョウ", tagger.parse("東京に行く"));
    }

    [Fact]
    public void CApiFunctions()
    {
        MeCabTagger? mecab = mecab_new2($"-Owakati -m \"{Model("mecari_readings")}\"");
        Assert.NotNull(mecab);
        Assert.Equal("東京 に 行く \n", mecab_sparse_tostr(mecab!, "東京に行く"));
        Assert.Equal("東京", mecab_sparse_tonode(mecab!, "東京に行く")!.Next!.Surface);
        mecab_destroy(mecab);

        Assert.Null(mecab_new2("-N3"));
        Assert.Contains("-N3", mecab_strerror(null));
        Assert.NotNull(mecab_new(2, ["mecab", $"--model={Model("mecari_readings")}"]));
    }

    [Fact]
    public void TaggersAreThreadSafe()
    {
        using MeCabTagger tagger = MeCabTagger.Create($"-m \"{Model("mecari_readings")}\"");
        string expected = tagger.Parse("東京都に行きました。");
        Parallel.For(0, 32, _ => Assert.Equal(expected, tagger.Parse("東京都に行きました。")));
    }
}
