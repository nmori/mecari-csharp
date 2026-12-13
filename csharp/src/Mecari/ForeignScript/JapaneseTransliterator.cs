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

// C# port of mecari/foreign_script/japanese_transliterator.h/.cc.
//
// The C++ lattice-node overload (template `Transliterate(LatticeT*, node,
// diagnostics)`) is the generic `Transliterate(lattice, node, diagnostics)`;
// `TryTransliterate` returns false instead of throwing (C++ callers test
// `.ok()`).

using System.Text;
using Mecari.Deps.Abseil;
using Mecari.ForeignScript.ForeignToKana;
using Fbs = global::mecari.foreign_to_kana;

namespace Mecari.ForeignScript;

/// <summary>
/// Transliterates foreign-script words to Hiragana pronunciations. Owns native ICU
/// objects: dispose instances that are not kept for the process lifetime.
/// </summary>
public class JapaneseTransliterator : IDisposable
{
    // Output set for the ICU transliterator is what the en->ja transliterator can
    // handle.
    private const string SupportedRomajiLatinSet = "[a-zA-ZāēīōūĀĒĪŌŪ']";

    private static readonly string[] OptionalGraphemes =
    [
        "ā", "ą", "à", "â", "ä", "ē", "ê", "ę", "è", "é", "ë", "ě", "ù", "û",
        "ü", "î", "ī", "ū", "ů", "ï", "ö", "ô", "ō", "ý", "ç", "č", "ć", "ř",
        "š", "ť", "ñ", "ň", "ń", "ś", "ł", "ź", "ż", "ž",
        // Same, but uppercase:
        "Ā", "Ą", "À", "Â", "Ä", "Ē", "Ê", "Ę", "È", "É", "Ë", "Ě", "Ù", "Û",
        "Ü", "Î", "Ī", "Ū", "Ů", "Ï", "Ö", "Ô", "Ō", "Ý", "Ç", "Č", "Ć", "Ř",
        "Š", "Ť", "Ñ", "Ň", "Ń", "Ś", "Ł", "Ź", "Ż", "Ž",
    ];

    private IcuTransliteratorToLatin _icuTransliteratorToLatin = null!;
    private ForeignToKanaConverter? _foreignToKanaConverter;

    protected JapaneseTransliterator()
    {
    }

    /// <summary>Releases the native ICU objects.</summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing) _icuTransliteratorToLatin?.Dispose();
    }

    public static JapaneseTransliterator Build(Fbs.ForeignToKanaModelData modelData)
    {
        var result = new JapaneseTransliterator
        {
            _foreignToKanaConverter = ForeignToKanaConverter.Create(modelData),
        };

        var vocabulary = result._foreignToKanaConverter.Vocabulary;
        var supportedSet = new StringBuilder("[a-zA-Z'");
        foreach (string grapheme in OptionalGraphemes)
        {
            if (!vocabulary.Lookup(grapheme).IsEmpty) supportedSet.Append(grapheme);
        }
        supportedSet.Append(']');
        result.InitIcuTransliterator(supportedSet.ToString());
        return result;
    }

    public static JapaneseTransliterator BuildWithoutData()
    {
        var result = new JapaneseTransliterator();
        result.InitIcuTransliterator(SupportedRomajiLatinSet);
        return result;
    }

    protected void InitIcuTransliterator(string supportedLatinSet) =>
        _icuTransliteratorToLatin = IcuTransliteratorToLatin.Build(supportedLatinSet);

    protected void TransliterateToLatin(ReadOnlySpan<byte> input, List<byte[]> output) =>
        _icuTransliteratorToLatin.Transliterate(input, output);

    /// <summary>
    /// Transliterates the space-separated words of <paramref name="surface"/> into a list of
    /// (hiragana pronunciation, lexical accent type) pairs. Throws <see cref="StatusException"/>
    /// on failure.
    /// </summary>
    public virtual List<(byte[] Pron, byte Accent)> Transliterate(ReadOnlySpan<byte> surface,
        AnalyzerDiagnostics? diagnostics)
    {
        // TODO: Use "Russian-Japanese" rule to translate Cyrillic
        // TODO: Support language hints
        AnalyzerDiagnostics.Section? diagnosticsSection = null;
        if (diagnostics != null)
        {
            diagnosticsSection = new AnalyzerDiagnostics.Section { Title = $"Transliterate [{Str(surface)}]" };
            diagnostics.Sections.Add(diagnosticsSection);
        }

        var pronParts = new List<(byte[] Pron, byte Accent)>();
        foreach (Range range in surface.Split((byte)' '))
        {
            ReadOnlySpan<byte> input = surface[range];
            if (input.IsEmpty) continue;
            TransliterateOne(input, pronParts, diagnosticsSection);
        }
        if (pronParts.Count == 0)
        {
            throw Status.InvalidArgument($"Failed to transliterate [{Str(surface)}]");
        }
        return pronParts;
    }

    /// <summary>
    /// Sets the transliteration of <paramref name="node"/>'s surface as its
    /// pronunciation (prons allocated from the lattice allocator) and marks it
    /// <see cref="JapaneseNodeAttribute.Aswd"/>. Throws <see cref="StatusException"/>
    /// on failure (the node is unchanged then).
    /// </summary>
    public void Transliterate<TNode, TSubNode>(BaseJapaneseLattice<TNode, TSubNode> lattice, TNode node,
                                               AnalyzerDiagnostics? diagnostics)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        List<(byte[] Pron, byte Accent)> pronParts = Transliterate(node.Surface.Span, diagnostics);
        if (pronParts.Count == 0)
        {
            throw Status.InvalidArgument($"Empty transliteration for node: {Str(node.Surface.Span)}");
        }
        node.SubNodes.Clear();
        node.SubNodes.Reserve(pronParts.Count);
        foreach ((byte[] partPron, byte accent) in pronParts)
        {
            ReadOnlyMemory<byte> pron = lattice.MutableAllocator().AllocateString(partPron);
            if (accent <= LexicalAccentTypes.MaxValue)
            {
                node.AddPron(pron, accent);
            }
            else
            {
                node.AddPron(pron);
            }
        }
        node.AddAttribute(JapaneseNodeAttribute.Aswd);
    }

    /// <summary>
    /// <see cref="Transliterate{TNode, TSubNode}(BaseJapaneseLattice{TNode, TSubNode}, TNode, AnalyzerDiagnostics?)"/>
    /// returning false instead of throwing <see cref="StatusException"/>.
    /// </summary>
    public bool TryTransliterate<TNode, TSubNode>(BaseJapaneseLattice<TNode, TSubNode> lattice, TNode node,
                                                  AnalyzerDiagnostics? diagnostics)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        try
        {
            Transliterate(lattice, node, diagnostics);
            return true;
        }
        catch (StatusException)
        {
            return false;
        }
    }

    /// <summary>String convenience overload of <see cref="Transliterate(ReadOnlySpan{byte}, AnalyzerDiagnostics?)"/>.</summary>
    public List<(string Pron, byte Accent)> Transliterate(string surface, AnalyzerDiagnostics? diagnostics = null) =>
        Transliterate(Encoding.UTF8.GetBytes(surface), diagnostics)
            .ConvertAll(p => (Encoding.UTF8.GetString(p.Pron), p.Accent));

    protected List<WordResult> MaybeConvert(ReadOnlySpan<byte> input)
    {
        if (_foreignToKanaConverter == null)
        {
            throw Status.Internal("ForeignToKanaConverterData is missing from this model.");
        }
        return _foreignToKanaConverter.Convert(input);
    }

    private static string Str(ReadOnlySpan<byte> s) => Encoding.UTF8.GetString(s);

    private static void AddOutput(byte[] hiragana, List<(byte[] Pron, byte Accent)> output)
    {
        uint accent = JapaneseUtil.DefaultForeignWordAccentType(hiragana);
        output.Add((hiragana, (byte)Math.Min(accent, byte.MaxValue)));
    }

    private static string LastPron(List<(byte[] Pron, byte Accent)> output) => Str(output[^1].Pron);

    protected void TransliterateOne(ReadOnlySpan<byte> input, List<(byte[] Pron, byte Accent)> output,
        AnalyzerDiagnostics.Section? diagnosticsSection)
    {
        void AppendDiagnostics(string message) => diagnosticsSection?.AddMessage(message);

        if (RomajiToHiraganaPron.Convert(input) is { } asRomaji)
        {
            AddOutput(asRomaji, output);
            AppendDiagnostics(
                $"Transliterated to Hiragana treating input as Romaji: [{Str(input)}] → [{LastPron(output)}]");
            return;
        }

        if (_foreignToKanaConverter == null)
        {
            // Model was built without data (BuildWithoutData). We only support
            // Romaji transliteration. Try ICU transliterator to Latin, and then
            // RomajiToHiraganaPron.
            var icuOutput = new List<byte[]>();
            try
            {
                TransliterateToLatin(input, icuOutput);
            }
            catch (StatusException e)
            {
                AppendDiagnostics($"Failed to transliterate [{Str(input)}] to Latin: {e.Message}");
                throw;
            }
            if (icuOutput.Count == 0)
            {
                AppendDiagnostics($"Empty output from IcuTransliteratorToLatin for [{Str(input)}]");
                throw Status.Internal($"Empty output from IcuTransliteratorToLatin for {Str(input)}");
            }
            foreach (byte[] transliterated in icuOutput)
            {
                if (transliterated.Length == 0) continue;
                if (RomajiToHiraganaPron.Convert(transliterated) is { } r)
                {
                    AddOutput(r, output);
                    AppendDiagnostics(
                        $"Transliterated to Hiragana treating ICU output as Romaji: [{Str(transliterated)}] → [{LastPron(output)}]");
                }
                else
                {
                    AppendDiagnostics($"Failed to transliterate to Hiragana: [{Str(transliterated)}]");
                    throw Status.InvalidArgument($"Failed to transliterate to Hiragana: [{Str(transliterated)}]");
                }
            }
            if (output.Count == 0)
            {
                throw Status.InvalidArgument($"Failed to transliterate [{Str(input)}]");
            }
            return;
        }

        List<WordResult> results = MaybeConvert(input);
        foreach (WordResult result in results)
        {
            if (result.Ok)
            {
                AddOutput(result.Hiragana!, output);
                AppendDiagnostics(
                    $"Transliterated to Hiragana via ForeignToKana: [{result.SurfaceString}] → [{LastPron(output)}]");
                continue;
            }

            // No coverage in the ForeignToKanaConverter, try again with the output
            // of the ICU transliterator.
            var icuOutput = new List<byte[]>();
            try
            {
                TransliterateToLatin(result.Surface, icuOutput);
            }
            catch (StatusException e)
            {
                AppendDiagnostics($"Failed to transliterate [{result.SurfaceString}] to Latin: {e.Message}");
                throw;
            }
            if (icuOutput.Count == 0)
            {
                AppendDiagnostics($"Empty output from IcuTransliteratorToLatin for [{result.SurfaceString}]");
                throw Status.Internal($"Empty output from IcuTransliteratorToLatin for {result.SurfaceString}");
            }
            foreach (byte[] transliterated in icuOutput)
            {
                if (transliterated.Length == 0) continue;
                if (RomajiToHiraganaPron.Convert(transliterated) is { } r)
                {
                    AddOutput(r, output);
                    AppendDiagnostics(
                        $"Transliterated to Hiragana treating ICU output as Romaji: [{Str(transliterated)}] → [{LastPron(output)}]");
                    continue;
                }

                List<WordResult>? secondResults = null;
                StatusException? secondError = null;
                try
                {
                    secondResults = MaybeConvert(transliterated);
                }
                catch (StatusException e)
                {
                    secondError = e;
                }

                if (secondResults != null)
                {
                    foreach (WordResult secondResult in secondResults)
                    {
                        if (secondResult.Ok)
                        {
                            AddOutput(secondResult.Hiragana!, output);
                            AppendDiagnostics(
                                $"Transliterated ICU output to Hiragana via ForeignToKana: [{Str(transliterated)}] → [{LastPron(output)}]");
                        }
                        else
                        {
                            string message =
                                $"Failed to transliterate ICU output to Hiragana: [{Str(transliterated)}] {secondResult.Error!.Message}";
                            AppendDiagnostics(message);
                            throw Status.Internal(message);
                        }
                    }
                }
                else
                {
                    AppendDiagnostics($"Failed to transliterate to Hiragana: [{Str(transliterated)}]");
                    throw Status.Internal(
                        $"Failed to transliterate ICU output to Hiragana: [{Str(transliterated)}] {secondError!.Message}");
                }
            }
        }
        if (output.Count == 0)
        {
            throw Status.InvalidArgument($"Failed to transliterate [{Str(input)}]");
        }
    }
}
