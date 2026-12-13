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


// C# port of mecari/japanese_analyzer_file_loader.h.
//
// Universal Mecari analyzer file loader.
//
// NOTE: Do not use this function in production runtime code.
// It depends on all the Mecari analyzer types and an xz decompressor.
//
// C++ `AnyJapaneseAnalyzer` (`std::variant`) is the `AnyJapaneseAnalyzer`
// class; C++ `LoadJapaneseAnalyzer(buffer, fn)` with a generic lambda `fn` is
// `LoadJapaneseAnalyzer(buffer, IJapaneseAnalyzerVisitor<TResult>)` (C#
// lambdas cannot be generic). Errors throw `StatusException`.

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Internal;
using Mecari.MecabMozc;
using Fbs = global::mecari;

namespace Mecari;

/// <summary>
/// C++ generic lambda <c>[](auto analyzer) {...}</c> passed to
/// <c>LoadJapaneseAnalyzer</c> / <c>std::visit</c>. Create lattices with
/// <c>analyzer.NewLattice()</c>.
/// </summary>
public interface IJapaneseAnalyzerVisitor<out TResult>
{
    TResult Visit<TLattice, TNode, TSubNode>(BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> analyzer)
        where TLattice : BaseJapaneseLattice<TNode, TSubNode>
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNodeWithAccent;
}

/// <summary>
/// C++ <c>std::variant&lt;JapaneseAnalyzerPopulatorOnly, JapaneseAnalyzerMecab,
/// JapaneseAnalyzerLinearPronOnly, JapaneseAnalyzerLinear&gt;</c>. Owns (and
/// disposes) the analyzer.
/// </summary>
public sealed class AnyJapaneseAnalyzer : IDisposable
{
    public AnyJapaneseAnalyzer(JapaneseAnalyzerPopulatorOnly analyzer) => Analyzer = analyzer;

    public AnyJapaneseAnalyzer(JapaneseAnalyzerMecab analyzer) => Analyzer = analyzer;

    public AnyJapaneseAnalyzer(JapaneseAnalyzerLinearPronOnly analyzer) => Analyzer = analyzer;

    public AnyJapaneseAnalyzer(JapaneseAnalyzerLinear analyzer) => Analyzer = analyzer;

    /// <summary>
    /// The analyzer: a <see cref="JapaneseAnalyzerPopulatorOnly"/>,
    /// <see cref="JapaneseAnalyzerMecab"/>, <see cref="JapaneseAnalyzerLinearPronOnly"/>
    /// or <see cref="JapaneseAnalyzerLinear"/>.
    /// </summary>
    public IDisposable Analyzer { get; }

    /// <summary>The variant index (C++ <c>std::variant::index()</c>).</summary>
    public int Index => Analyzer switch
    {
        JapaneseAnalyzerPopulatorOnly => 0,
        JapaneseAnalyzerMecab => 1,
        JapaneseAnalyzerLinearPronOnly => 2,
        _ => 3,
    };

    /// <summary>C++ <c>std::visit(fn, analyzer)</c> with a generic lambda.</summary>
    public TResult Visit<TResult>(IJapaneseAnalyzerVisitor<TResult> visitor) => Analyzer switch
    {
        JapaneseAnalyzerPopulatorOnly a => visitor.Visit(a),
        JapaneseAnalyzerMecab a => visitor.Visit(a),
        JapaneseAnalyzerLinearPronOnly a => visitor.Visit(a),
        JapaneseAnalyzerLinear a => visitor.Visit(a),
        _ => throw new InvalidOperationException(),
    };

    /// <summary>C++ <c>std::visit(absl::Overload{...}, analyzer)</c>.</summary>
    public TResult Match<TResult>(Func<JapaneseAnalyzerPopulatorOnly, TResult> populatorOnly,
                                  Func<JapaneseAnalyzerMecab, TResult> mecab,
                                  Func<JapaneseAnalyzerLinearPronOnly, TResult> linearPronOnly,
                                  Func<JapaneseAnalyzerLinear, TResult> linear) => Analyzer switch
    {
        JapaneseAnalyzerPopulatorOnly a => populatorOnly(a),
        JapaneseAnalyzerMecab a => mecab(a),
        JapaneseAnalyzerLinearPronOnly a => linearPronOnly(a),
        JapaneseAnalyzerLinear a => linear(a),
        _ => throw new InvalidOperationException(),
    };

    public PronType PronType => Visit(PronTypeVisitor.Instance);

    public void Dispose() => Analyzer.Dispose();

    private sealed class PronTypeVisitor : IJapaneseAnalyzerVisitor<PronType>
    {
        public static readonly PronTypeVisitor Instance = new();

        public PronType Visit<TLattice, TNode, TSubNode>(BaseJapaneseAnalyzer<TLattice, TNode, TSubNode> analyzer)
            where TLattice : BaseJapaneseLattice<TNode, TSubNode>
            where TNode : BaseJapaneseNode<TSubNode>
            where TSubNode : struct, IJapaneseSubNodeWithAccent => analyzer.PronType;
    }
}

public static class JapaneseAnalyzerFileLoader
{
    // Load any supported Japanese Analyzer from the buffer and invoke the given
    // visitor with it. The analyzer is disposed after the visitor returns.
    public static TResult LoadJapaneseAnalyzer<TResult>(byte[] buffer, IJapaneseAnalyzerVisitor<TResult> fn)
    {
        using AnyJapaneseAnalyzer analyzer = LoadJapaneseAnalyzer(buffer);
        return analyzer.Visit(fn);
    }

    public static TResult LoadJapaneseAnalyzer<TResult>(string path, IJapaneseAnalyzerVisitor<TResult> fn) =>
        LoadJapaneseAnalyzer(ReadModelFile(path), fn);

    // Load any supported Japanese Analyzer from the buffer (kept alive by the
    // analyzer).
    public static AnyJapaneseAnalyzer LoadJapaneseAnalyzer(byte[] buffer)
    {
        if (buffer.Length < 4) throw Status.InvalidArgument("Data buffer too small");
        ReadOnlySpan<byte> id = ModelIdentifiers.GetBufferIdentifier(buffer);
        var bb = new ByteBuffer(buffer);
        if (id.SequenceEqual("MJC0"u8))
        {
            OwnedJapaneseAnalyzerMecabResources resources = OwnedJapaneseAnalyzerMecabResources.Build(
                Fbs.JapaneseAnalyzerMecabData.GetRootAsJapaneseAnalyzerMecabData(bb), buffer);
            return new AnyJapaneseAnalyzer(new JapaneseAnalyzerMecab(resources));
        }
        else if (id.SequenceEqual("MJLL"u8))
        {
            OwnedJapaneseAnalyzerLinearResources resources = OwnedJapaneseAnalyzerLinearResources.Build(
                Fbs.JapaneseAnalyzerWithLinearNodeAndAccentScorerData
                    .GetRootAsJapaneseAnalyzerWithLinearNodeAndAccentScorerData(bb),
                buffer);
            return new AnyJapaneseAnalyzer(new JapaneseAnalyzerLinear(resources));
        }
        else if (id.SequenceEqual("MJL0"u8))
        {
            OwnedJapaneseAnalyzerLinearPronOnlyResources resources = OwnedJapaneseAnalyzerLinearPronOnlyResources.Build(
                Fbs.JapaneseAnalyzerWithLinearNodeScorerData.GetRootAsJapaneseAnalyzerWithLinearNodeScorerData(bb),
                buffer);
            return new AnyJapaneseAnalyzer(new JapaneseAnalyzerLinearPronOnly(resources));
        }
        else if (id.SequenceEqual("MJ00"u8))
        {
            OwnedJapaneseLatticePopulatorResources resources = OwnedJapaneseLatticePopulatorResources.Build(
                Fbs.JapaneseAnalyzerBaseData.GetRootAsJapaneseAnalyzerBaseData(bb)
                    .GetLatticePopulatorAsJapaneseLatticePopulatorData() ??
                throw Status.InvalidArgument("Missing lattice_populator"),
                buffer);
            return new AnyJapaneseAnalyzer(new JapaneseAnalyzerPopulatorOnly(resources));
        }
        throw Status.InvalidArgument("Unknown model identifier: " + AbslStrings.CHexEscape(id));
    }

    public static AnyJapaneseAnalyzer LoadJapaneseAnalyzer(string path) => LoadJapaneseAnalyzer(ReadModelFile(path));

    // Reads a model file, decompressing `.xz` files.
    internal static byte[] ReadModelFile(string path)
    {
        byte[] buffer = Filesystem.GetBinaryContents(path);
        if (path.EndsWith(".xz", StringComparison.Ordinal))
        {
            buffer = Xz.XzDecompress(buffer);
        }
        return buffer;
    }
}
