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

// C# port of mecari/japanese_node_debug.h/.cc.

using System.Text;
using Mecari.PitchAccent;

namespace Mecari;

public static class JapaneseNodeDebug
{
    public static void AppendSubNodeAccentDebugString<TSubNode>(in TSubNode subnode, JapaneseAccentLabel? accent,
                                                                StringBuilder output)
        where TSubNode : struct, IJapaneseSubNode =>
        AppendSubNode(output, subnode.Pron, accent);

    public static string SubNodeAccentDebugString<TSubNode>(in TSubNode subnode, JapaneseAccentLabel? accent)
        where TSubNode : struct, IJapaneseSubNode
    {
        var result = new StringBuilder();
        AppendSubNodeAccentDebugString(subnode, accent, result);
        return result.ToString();
    }

    public static string NodeOracleAccentsDebugString<TSubNode>(BaseJapaneseNode<TSubNode> node)
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        var result = new StringBuilder();
        bool first = true;
        foreach (ref TSubNode subnode in node.SubNodes)
        {
            if (!first) result.Append(' ');
            first = false;
            AppendSubNode(result, subnode.Pron, subnode.OracleAccent);
        }
        return result.ToString();
    }

    public static string NodeAccentsDebugString<TSubNode>(BaseJapaneseNode<TSubNode> node)
        where TSubNode : struct, IJapaneseSubNodeWithAccent
    {
        var result = new StringBuilder();
        bool first = true;
        foreach (ref TSubNode subnode in node.SubNodes)
        {
            if (!first) result.Append(' ');
            first = false;
            AppendSubNode(result, subnode.Pron, subnode.Accent);
        }
        return result.ToString();
    }

    // C++ `node_debug_internal::AppendSubNode`.
    internal static void AppendSubNode(StringBuilder output, ReadOnlyMemory<byte> subnodePron,
                                       JapaneseAccentLabel? accent)
    {
        if (accent.HasValue && accent.Value.PhraseStart) output.Append('^');
        if (accent.HasValue && accent.Value.Type > 0)
        {
            List<ReadOnlyMemory<byte>> moras =
                JapaneseMoras.SplitIntoMoras(subnodePron, NonMoraHandling.YieldNonMoraAsIndividualCodePoints);
            if (accent.Value.Type > moras.Count)
            {
                Console.Error.WriteLine(
                    $"ERROR: Invalid accent type {accent.Value.Type} for a pron with {moras.Count} moras: " +
                    string.Join(" ", moras.Select(m => Encoding.UTF8.GetString(m.Span))));
                output.Append(Encoding.UTF8.GetString(subnodePron.Span));
                return;
            }
            for (int i = 0; i < accent.Value.Type; ++i) output.Append(Encoding.UTF8.GetString(moras[i].Span));
            output.Append('!');
            for (int i = accent.Value.Type; i < moras.Count; ++i)
            {
                output.Append(Encoding.UTF8.GetString(moras[i].Span));
            }
        }
        else
        {
            output.Append(Encoding.UTF8.GetString(subnodePron.Span));
        }
    }
}
