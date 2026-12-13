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


// C# port of mecari/pron_converter/convert_to_tenji_reading.h/.cc
// (C++ namespace mecari).

using System.Text;
using Subako.Nlp.Unicode;

namespace Mecari.PronConverter;

public static class ConvertToTenjiReadingUtil
{
    /// <summary>
    /// Converts a reading + pron to a Tenji reading.
    ///
    /// In Tenji, only certain long vowels are represented as choonpu (ー).
    /// Particles は and へ, but not を, are represented as prons in Tenji.
    /// Everything else is represented as readings.
    ///
    /// If the reading is empty, returns the pron.
    /// If the pron is empty, returns the reading.
    /// If the reading and pron are not the same length, returns the reading.
    ///
    /// Examples:
    ///   ConvertToTenjiReading("とうきょう", "とーきょー") => "とーきょー"
    ///   ConvertToTenjiReading("へいせい", "へーせー") => "へいせい"
    ///
    /// Throws <c>StatusException</c> (InvalidArgument) on invalid UTF-8.
    /// </summary>
    public static byte[] ConvertToTenjiReading(ReadOnlySpan<byte> reading, ReadOnlySpan<byte> pron)
    {
        var result = new List<byte>();
        if (reading.IsEmpty)
        {
            return pron.ToArray();
        }
        else if (pron.IsEmpty)
        {
            return reading.ToArray();
        }
        else if (reading.Length != pron.Length)
        {
            return reading.ToArray();
        }

        ReadOnlySpan<byte> originalReading = reading;

        VowelType prevVowelType = VowelType.None;
        while (!reading.IsEmpty)
        {
            Utf8Decode.ConsumeFirstUtf8CodePoint(ref reading, out ReadOnlySpan<byte> rUtf8, out int r);
            Utf8Decode.ConsumeFirstUtf8CodePoint(ref pron, out ReadOnlySpan<byte> pUtf8, out int p);
            if (pron.Length != reading.Length)
            {
                return originalReading.ToArray();
            }

            // Only certain types of long vowels are represented as "ー" in Tenji.
            // Particles は and へ (but not を) are represented as prons in Tenji.
            if ((r == 'う' && p == 'ー' &&
                 (prevVowelType == VowelType.O || prevVowelType == VowelType.U)) ||
                (r == 'は' && p == 'わ') || (r == 'へ' && p == 'え'))
            {
                result.AddRange(pUtf8);
            }
            else
            {
                result.AddRange(rUtf8);
            }
            prevVowelType = JapaneseUtil.GetHiraganaVowelType(r);
        }
        return [.. result];
    }

    /// <inheritdoc cref="ConvertToTenjiReading(ReadOnlySpan{byte}, ReadOnlySpan{byte})"/>
    public static string ConvertToTenjiReading(string reading, string pron) =>
        Encoding.UTF8.GetString(ConvertToTenjiReading(Encoding.UTF8.GetBytes(reading), Encoding.UTF8.GetBytes(pron)));

    /// <summary>Returns true if <paramref name="surface"/> contains archaic kana ゐ, ゑ, ヰ, or ヱ.</summary>
    public static bool HasArchaicWiWe(ReadOnlySpan<byte> surface) =>
        surface.IndexOf("ゐ"u8) >= 0 || surface.IndexOf("ゑ"u8) >= 0 ||
        surface.IndexOf("ヰ"u8) >= 0 || surface.IndexOf("ヱ"u8) >= 0;

    /// <summary>
    /// Preserves the archaic prons of ゐ and ゑ.
    /// This is useful for Tenji, where we want to preserve the original reading
    /// to allow users to distinguish between ゐ and い, and ゑ and え.
    /// </summary>
    public static void PreserveArchaicWiWe(PronAlignerData pronAlignerData, ArraySegment<byte> surface,
                                           ref byte[] pron)
    {
        if (!HasArchaicWiWe(surface))
        {
            return;
        }
        PronAlignment alignment = PronAligner.GetPronAlignment(surface, pron, pronAlignerData);
        PronExceptions.RewriteAlignmentWithExceptions(alignment);
        var result = new List<byte>();
        foreach ((ArraySegment<byte> partSurfaceSeg, ArraySegment<byte> partPronSeg) in alignment)
        {
            ReadOnlySpan<byte> partSurface = partSurfaceSeg;
            ReadOnlySpan<byte> partPron = partPronSeg;
            if ((partSurface.SequenceEqual("ゐ"u8) || partSurface.SequenceEqual("ヰ"u8)) &&
                partPron.SequenceEqual("い"u8))
            {
                result.AddRange("ゐ"u8);
            }
            else if ((partSurface.SequenceEqual("ゑ"u8) || partSurface.SequenceEqual("ヱ"u8)) &&
                     partPron.SequenceEqual("え"u8))
            {
                result.AddRange("ゑ"u8);
            }
            else
            {
                result.AddRange(partPron);
            }
        }
        pron = [.. result];
    }

    /// <inheritdoc cref="PreserveArchaicWiWe(PronAlignerData, ArraySegment{byte}, ref byte[])"/>
    public static void PreserveArchaicWiWe(PronAlignerData pronAlignerData, string surface, ref string pron)
    {
        byte[] p = Encoding.UTF8.GetBytes(pron);
        PreserveArchaicWiWe(pronAlignerData, Encoding.UTF8.GetBytes(surface), ref p);
        pron = Encoding.UTF8.GetString(p);
    }
}
