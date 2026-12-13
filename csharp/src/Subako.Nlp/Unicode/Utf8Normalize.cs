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

// C# port of subako_nlp/unicode/utf8_normalize.h/.cc.
//
// The C++ code calls icu::Normalizer2::normalizeUTF8 / isNormalizedUTF8. The
// ICU C API only offers UTF-16 normalization, so this port:
//  * treats ill-formed UTF-8 bytes as inert characters that are copied
//    unchanged (as ICU's UTF-8 normalizer does) and normalizes each
//    well-formed run separately through UTF-16;
//  * when edits are requested, splits each well-formed run into
//    normalization segments (boundaries where hasBoundaryAfter(previous) or
//    hasBoundaryBefore(next) holds) and records each segment either as
//    unchanged or as a single replacement. ICU records the same source/
//    destination mapping at segment granularity; only the internal split of
//    a multi-character changed segment may differ from ICU's.

using System.Text;
using Mecari.Deps.Abseil;
using Mecari.Deps.Icu;

namespace Subako.Nlp.Unicode;

/// <summary>UTF-8 Unicode normalization (port of <c>utf8_normalize.h</c>).</summary>
public static class Utf8Normalize
{
    /// <summary>Determines whether an input UTF-8 string is in Unicode Normal Form C.</summary>
    public static bool Utf8IsNFCNormalized(ReadOnlySpan<byte> input) => IsNormalized(Normalizer2.Nfc, input);

    /// <summary>Normalizes an input UTF-8 string to Unicode Normal Form C, in place.</summary>
    public static void Utf8NormalizeToNFC(ref byte[] input) => input = Utf8NormalizeToNFC(input);

    /// <summary>
    /// Normalizes an input UTF-8 string to Unicode Normal Form D, in place.
    /// Characters are decomposed by canonical equivalence.
    /// </summary>
    public static void Utf8NormalizeToNFD(ref byte[] input) => input = Normalize(Normalizer2.Nfd, input, null);

    /// <summary>
    /// Normalizes an input UTF-8 string to Unicode Normal Form C, providing the
    /// alignments between the input and the output in <paramref name="edits"/>
    /// (reset first). Characters are decomposed and then re-composed by
    /// canonical equivalence.
    /// </summary>
    public static byte[] Utf8NormalizeToNFC(ReadOnlySpan<byte> input, IcuEdits? edits = null) =>
        Normalize(Normalizer2.Nfc, input, edits);

    /// <summary>
    /// Normalizes an input UTF-8 string to Unicode Normal Form KC.
    /// If edits is given, sets it to reflect mapping from input to output.
    /// </summary>
    public static byte[] Utf8NormalizeToNFKC(ReadOnlySpan<byte> input, IcuEdits? edits = null) =>
        Normalize(Normalizer2.Nfkc, input, edits);

    private static bool IsNormalized(Normalizer2 normalizer, ReadOnlySpan<byte> input)
    {
        // Note: the C++ implementation always uses the NFC normalizer here.
        _ = normalizer;
        int i = 0;
        while (i < input.Length)
        {
            int runEnd = WellFormedRunEnd(input, i);
            if (runEnd == i)
            {
                ++i;  // Ill-formed byte: inert.
                continue;
            }
            string run = Encoding.UTF8.GetString(input[i..runEnd]);
            if (!Normalizer2.Nfc.IsNormalized(run)) return false;
            i = runEnd;
        }
        return true;
    }

    private static byte[] Normalize(Normalizer2 normalizer, ReadOnlySpan<byte> input, IcuEdits? edits)
    {
        edits?.Reset();
        var output = new List<byte>(input.Length);
        int i = 0;
        while (i < input.Length)
        {
            int runEnd = WellFormedRunEnd(input, i);
            if (runEnd == i)
            {
                // Ill-formed byte: inert, copied unchanged.
                output.Add(input[i]);
                edits?.AddUnchanged(1);
                ++i;
                continue;
            }
            ReadOnlySpan<byte> run = input[i..runEnd];
            if (edits is null)
            {
                string normalized = normalizer.Normalize(Encoding.UTF8.GetString(run));
                output.AddRange(Encoding.UTF8.GetBytes(normalized));
            }
            else
            {
                NormalizeRunWithEdits(normalizer, run, output, edits);
            }
            i = runEnd;
        }
        if (edits != null)
        {
            UErrorCode errorCode = UErrorCode.ZeroError;
            edits.CopyErrorTo(ref errorCode);
            if (errorCode != UErrorCode.ZeroError)
            {
                throw Status.InvalidArgument("Unicode error: " + Icu.ErrorName(errorCode));
            }
        }
        return output.ToArray();
    }

    private static void NormalizeRunWithEdits(Normalizer2 normalizer, ReadOnlySpan<byte> run, List<byte> output,
                                              IcuEdits edits)
    {
        string text = Encoding.UTF8.GetString(run);
        // Fast path: the whole run is already normalized.
        if (normalizer.IsNormalized(text))
        {
            for (int k = 0; k < run.Length; ++k) output.Add(run[k]);
            edits.AddUnchanged(run.Length);
            return;
        }

        int segStart = 0;  // byte offset
        int pos = 0;
        int prev = -1;
        while (pos < run.Length)
        {
            Utf8Decode.DecodeUtf8(run[pos..], out int c, out int len);
            if (prev >= 0 && (normalizer.HasBoundaryAfter(prev) || normalizer.HasBoundaryBefore(c)))
            {
                EmitSegment(normalizer, run[segStart..pos], output, edits);
                segStart = pos;
            }
            prev = c;
            pos += len;
        }
        EmitSegment(normalizer, run[segStart..], output, edits);
    }

    private static void EmitSegment(Normalizer2 normalizer, ReadOnlySpan<byte> segment, List<byte> output,
                                    IcuEdits edits)
    {
        string text = Encoding.UTF8.GetString(segment);
        if (normalizer.SpanQuickCheckYes(text) == text.Length)
        {
            for (int k = 0; k < segment.Length; ++k) output.Add(segment[k]);
            edits.AddUnchanged(segment.Length);
            return;
        }
        byte[] normalized = Encoding.UTF8.GetBytes(normalizer.Normalize(text));
        if (segment.SequenceEqual(normalized))
        {
            output.AddRange(normalized);
            edits.AddUnchanged(segment.Length);
            return;
        }
        output.AddRange(normalized);
        edits.AddReplace(segment.Length, normalized.Length);
    }

    // Returns the end of the maximal well-formed UTF-8 run starting at start.
    private static int WellFormedRunEnd(ReadOnlySpan<byte> input, int start)
    {
        int i = start;
        while (i < input.Length)
        {
            if (!Utf8Decode.DecodeUtf8(input[i..], out _, out int len)) break;
            i += len;
        }
        return i;
    }
}
