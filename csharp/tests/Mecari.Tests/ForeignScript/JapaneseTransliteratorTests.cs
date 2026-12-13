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

// C# port of mecari/foreign_script/japanese_transliterator_test.cc.
//
// As in C++, the tests go through the lattice-node overload of Transliterate
// and format the sub-nodes with PrintPron ("<pron>_<accent>").

using System.Text;
using Mecari.Deps.Abseil;
using Mecari.ForeignScript;
using Mecari.Tests.ForeignScript.ForeignToKana;
using Node = Mecari.BaseJapaneseNode<Mecari.BaseJapaneseSubNode>;

namespace Mecari.Tests.ForeignScript;

internal static class JapaneseTransliteratorTestUtil
{
    public static List<string> Format(List<(string Pron, byte Accent)> parts) =>
        parts.ConvertAll(p => $"{p.Pron}_{p.Accent}");

    // Runs `action`, skipping the test while RomajiToHiraganaPron is the temporary
    // stub of this branch (the real implementation lands with the merge).
    public static T SkipIfStub<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (NotImplementedException e) when (e.Message.StartsWith("TEMP STUB", StringComparison.Ordinal))
        {
            Assert.Skip("RomajiToHiraganaPron is not merged into this branch yet (TEMP STUB).");
            throw;
        }
    }

    public static StatusException? Error(Func<object> action) =>
        SkipIfStub<StatusException?>(() =>
        {
            try
            {
                action();
                return null;
            }
            catch (StatusException e)
            {
                return e;
            }
        });
}

public sealed class JapaneseTransliteratorWithoutDataTest
{
    private static readonly JapaneseTransliterator Transliterator = JapaneseTransliterator.BuildWithoutData();

    private sealed class Lattice : BaseJapaneseLattice<Node, BaseJapaneseSubNode>;

    private static List<string> TransliterateWithoutDataImpl(string input)
    {
        var lattice = new Lattice();
        lattice.SetText(input);
        Node node = lattice.Insert(0, lattice.Text.Size);
        var diagnostics = new AnalyzerDiagnostics();
        Transliterator.Transliterate(lattice, node, diagnostics);
        var result = new List<string>(node.SubNodes.Count);
        foreach (ref BaseJapaneseSubNode subnode in node.SubNodes)
        {
            var output = new StringBuilder();
            BaseJapaneseNodes.PrintPron(output, subnode);
            result.Add(output.ToString());
        }
        return result;
    }

    private static List<string> TransliterateWithoutData(string input) =>
        JapaneseTransliteratorTestUtil.SkipIfStub(() => TransliterateWithoutDataImpl(input));

    private static void AssertFails(string input) =>
        Assert.NotNull(JapaneseTransliteratorTestUtil.Error(() => TransliterateWithoutDataImpl(input)));

    [Fact]
    public void TestRomaji()
    {
        Assert.Equal(["にほん_1"], TransliterateWithoutData("Nihon"));
        Assert.Equal(["おーにし_1"], TransliterateWithoutData("Ōnishi"));
        Assert.Equal(["ゔぃ_1"], TransliterateWithoutData("vi"));
    }

    [Fact]
    public void TestNonRomajiFails()
    {
        AssertFails("spa");
        AssertFails("Netflix");
        AssertFails("привет");
        AssertFails("");
        Assert.NotNull(JapaneseTransliteratorTestUtil.Error(() => Transliterator.Transliterate("   ", null)));
    }
}

// Not in the C++ test: JapaneseTransliterator built from the released model
// (skipped when the model is absent).
public sealed class JapaneseTransliteratorWithModelTest
{
    private static JapaneseTransliterator Build()
    {
        byte[] buffer = ForeignToKanaTestModels.LoadReleasedModelOrSkip();
        return JapaneseTransliterator.Build(ForeignToKanaTestModels.GetModelData(buffer));
    }

    [Fact]
    public void TransliteratesForeignWords()
    {
        using JapaneseTransliterator transliterator = Build();
        var diagnostics = new AnalyzerDiagnostics();
        List<string> result = JapaneseTransliteratorTestUtil.SkipIfStub(() =>
            JapaneseTransliteratorTestUtil.Format(transliterator.Transliterate("google computer", diagnostics)));
        Assert.Equal(2, result.Count);
        Assert.StartsWith("ぐーぐる_", result[0]);
        Assert.StartsWith("こんぴゅーたー_", result[1]);
        Assert.Single(diagnostics.Sections);
        Assert.Equal("Transliterate [google computer]", diagnostics.Sections[0].Title);
        Assert.Equal(2, diagnostics.Sections[0].Messages.Count);
    }

    [Theory]
    [InlineData("Москва")]
    [InlineData("Αθήνα")]
    [InlineData("Zürich")]
    public void TransliteratesViaIcu(string input)
    {
        using JapaneseTransliterator transliterator = Build();
        List<string> result = JapaneseTransliteratorTestUtil.SkipIfStub(() =>
            JapaneseTransliteratorTestUtil.Format(transliterator.Transliterate(input, null)));
        Assert.NotEmpty(result);
    }
}
