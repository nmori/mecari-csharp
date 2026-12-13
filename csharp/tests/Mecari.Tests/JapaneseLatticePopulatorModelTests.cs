// Copyright 2026 Google LLC.
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

// Not in C++: loads the lattice populator resources from the released models
// and populates lattices of all four lattice types.

using System.Text;
using Mecari.Deps.Testing;
using Mecari.MecabMozc;
using Mecari.Semiotic;

namespace Mecari.Tests;

public class JapaneseLatticePopulatorModelTest
{
    public static TheoryData<string> Models() =>
    [
        "mecari_readings.bin.xz", "mecari_readings_pitch.bin.xz", "mecari_prons.bin.xz",
        "mecari_prons_pitch.bin.xz", "mecari_tenji.bin.xz",
    ];

    private static OwnedJapaneseLatticePopulatorResources Load(string modelName, out string identifier)
    {
        string path = Path.Combine(RepoPaths.ModelsDir, modelName);
        Assert.SkipUnless(File.Exists(path), "model not downloaded");
        byte[] model = Xz.XzDecompress(File.ReadAllBytes(path));
        identifier = Encoding.ASCII.GetString(model, 4, 4);
        return JapaneseLatticePopulatorResourcesLoader.LoadJapaneseLatticePopulatorResourcesFromModelData(model);
    }

    // Populates `text` like the analyzers do: nodes, post-processing, traversability.
    private static BaseJapaneseLattice<TNode, TSubNode> Populate<TNode, TSubNode>(
        BaseJapaneseLattice<TNode, TSubNode> lattice, JapaneseLatticePopulatorResources resources, string text)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        lattice.SetText(text);
        var populator = JapaneseLatticePopulator.Create(resources, lattice, new AnalyzerDiagnostics());
        populator.PopulateNodes();
        populator.PostProcess();
        populator.MakeTraversable();
        Assert.Empty(Subako.Nlp.TextLattice.TextLatticeAlgorithms.UnreachableNodes(lattice));
        return lattice;
    }

    private static int Pos<TNode, TSubNode>(BaseJapaneseLattice<TNode, TSubNode> lattice, string prefix)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode =>
        lattice.Utf8ToCodePointIndex(Encoding.UTF8.GetByteCount(prefix));

    // The concatenated prons of the nodes spanning [begin, end).
    private static List<string> Prons<TNode, TSubNode>(BaseJapaneseLattice<TNode, TSubNode> lattice, int begin,
                                                         int end)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        var result = new List<string>();
        foreach (TNode node in lattice.BeginNodes(begin))
        {
            if (node.End == end) result.Add(Encoding.UTF8.GetString(node.ConcatPron()));
        }
        return result;
    }

    private static void CheckSentences<TNode, TSubNode>(BaseJapaneseLattice<TNode, TSubNode> lattice,
                                                        JapaneseLatticePopulatorResources resources)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        bool readings = resources.PronType == PronType.Readings;
        {
            const string text = "東京都に行きました。";
            Populate(lattice, resources, text);
            Assert.Contains(readings ? "とうきょう" : "とーきょー", Prons(lattice, 0, 2));
            List<string> iki = Prons(lattice, Pos(lattice, "東京都に"), Pos(lattice, "東京都に行き"));
            Assert.Contains("いき", iki);
        }
        {
            const string text = "2026年12月13日の午後3時15分に1,234円を払った。";
            Populate(lattice, resources, text);
            int three = Pos(lattice, "2026年12月13日の午後");
            int ji = Pos(lattice, "2026年12月13日の午後3");
            // 3時: a number node さん followed by a 時 node じ (or a sandhi node).
            Assert.Contains("さん", Prons(lattice, three, ji));
            Assert.Contains("じ", Prons(lattice, ji, ji + 1));
            int moneyBegin = Pos(lattice, "2026年12月13日の午後3時15分に");
            int moneyEnd = Pos(lattice, "2026年12月13日の午後3時15分に1,234円");
            if (resources.PronType != PronType.Tenji)
            {
                bool hasMoney = false;
                foreach (TNode node in lattice.BeginNodes(moneyBegin))
                {
                    if (node.End == moneyEnd && node.SemioticType == JapaneseSemioticType.MONEY &&
                        Encoding.UTF8.GetString(node.ConcatPron()).StartsWith("せんにひゃく", StringComparison.Ordinal))
                    {
                        hasMoney = true;
                    }
                }
                Assert.True(hasMoney, lattice.DebugString());
            }
            Assert.NotEmpty(Prons(lattice, moneyBegin, Pos(lattice, "2026年12月13日の午後3時15分に1,234")));
        }
        {
            const string text = "GoogleのMecariは日本語の読みを予測します。";
            Populate(lattice, resources, text);
            // Google (dictionary or transliteration), Mecari (OOV: transliterated
            // and/or LSEQ). The Tenji model has no foreign_to_kana data (only
            // romaji transliteration) and no Latin dictionary entries.
            if (resources.PronType == PronType.Tenji)
            {
                Assert.Equal(["*"], Prons(lattice, 0, 6));
            }
            else
            {
                Assert.Contains(Prons(lattice, 0, 6), p => p.StartsWith("ぐ", StringComparison.Ordinal));
            }
            int mecari = Pos(lattice, "Googleの");
            bool foreign = false;
            foreach (TNode node in lattice.BeginNodes(mecari))
            {
                if (node.End == mecari + 6 && node.HasAttribute(JapaneseNodeAttribute.UnkNode) &&
                    (node.HasAttribute(JapaneseNodeAttribute.Aswd) || node.HasAttribute(JapaneseNodeAttribute.Lseq)))
                {
                    foreign = true;
                }
            }
            Assert.True(foreign, lattice.DebugString());
            Assert.Contains("にほん", Prons(lattice, Pos(lattice, "GoogleのMecariは"),
                                          Pos(lattice, "GoogleのMecariは日本")));
        }
    }

    [Theory]
    [MemberData(nameof(Models))]
    public void PopulatesModelLattice(string modelName)
    {
        using OwnedJapaneseLatticePopulatorResources owned = Load(modelName, out string identifier);
        JapaneseLatticePopulatorResources resources = owned.AsResources();
        Assert.NotNull(resources.Dictionary);
        Assert.NotNull(resources.SuffixWordVerbalizer);
        Assert.NotNull(resources.JapaneseTransliterator);
        Assert.Equal(modelName.Contains("readings") ? PronType.Readings
                     : modelName.Contains("tenji") ? PronType.Tenji
                     : PronType.Prons, resources.PronType);

        // The lattice type the model is for.
        switch (identifier)
        {
            case "MJLL":
                CheckSentences(new JapaneseLatticeMecari(), resources);
                break;
            case "MJL0":
                CheckSentences(new JapaneseLatticeMecariPronOnly(), resources);
                break;
            case "MJC0":
                CheckSentences(new JapaneseLatticeMecab(), resources);
                break;
            default:
                CheckSentences(new JapaneseLatticePopulatorOnly(), resources);
                break;
        }
    }

    // The populator is generic over all four lattice types.
    [Fact]
    public void PopulatesAllLatticeTypes()
    {
        using OwnedJapaneseLatticePopulatorResources owned = Load("mecari_prons.bin.xz", out _);
        JapaneseLatticePopulatorResources resources = owned.AsResources();
        CheckSentences(new JapaneseLatticeMecari(), resources);
        CheckSentences(new JapaneseLatticeMecariPronOnly(), resources);
        CheckSentences(new JapaneseLatticePopulatorOnly(), resources);
        CheckSentences(new JapaneseLatticeMecab(), resources);
    }

    [Fact]
    public void LoadsFromModelFile()
    {
        string path = Path.Combine(RepoPaths.ModelsDir, "mecari_tenji.bin.xz");
        Assert.SkipUnless(File.Exists(path), "model not downloaded");
        using OwnedJapaneseLatticePopulatorResources owned =
            JapaneseLatticePopulatorResourcesFileLoader.LoadJapaneseLatticePopulatorResourcesFromModelFile(path);
        Assert.Equal(PronType.Tenji, owned.PronType);
        Assert.NotNull(owned.Buffer);
    }

    [Fact]
    public void UnknownIdentifier()
    {
        var e = Assert.Throws<Mecari.Deps.Abseil.StatusException>(
            () => JapaneseLatticePopulatorResourcesLoader.LoadJapaneseLatticePopulatorResourcesFromModelData(
                new byte[] { 0, 0, 0, 0, (byte)'X', (byte)'Y', (byte)'Z', 1 }));
        Assert.Equal(Mecari.Deps.Abseil.StatusCode.InvalidArgument, e.Code);
        Assert.Equal("Unknown model identifier: XYZ\\x01", e.Message);
        e = Assert.Throws<Mecari.Deps.Abseil.StatusException>(
            () => JapaneseLatticePopulatorResourcesLoader.LoadJapaneseLatticePopulatorResourcesFromModelData(
                new byte[] { 0, 0 }));
        Assert.Equal("Data buffer too small", e.Message);
    }
}
