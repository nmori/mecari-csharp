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

// C# port of mecari/foreign_script/icu_transliterator_to_latin.h/.cc.

using System.Buffers;
using System.Text;
using Mecari.Deps.Abseil;
using Mecari.Deps.Icu;

namespace Mecari.ForeignScript;

/// <summary>
/// Transliterates text in any script to a set of Latin characters using ICU.
/// Owns native ICU objects: dispose instances that are not kept for the process
/// lifetime (the finalizer of <see cref="Transliterator"/> is not safe to rely on).
/// </summary>
public sealed class IcuTransliteratorToLatin : IDisposable
{
    private readonly UnicodeSet _outputSet;
    private readonly Transliterator _transliterator;

    private IcuTransliteratorToLatin(UnicodeSet outputSet, Transliterator transliterator)
    {
        _outputSet = outputSet;
        _transliterator = transliterator;
    }

    /// <summary>Releases the native ICU objects.</summary>
    public void Dispose()
    {
        _transliterator.Dispose();
        _outputSet.Dispose();
    }

    private static UnicodeSet BuildUnicodeSet(string supportedLatinSet)
    {
        if (!UnicodeSet.TryCreate(supportedLatinSet, out UnicodeSet? result, out UErrorCode errorCode))
        {
            throw Status.Internal(
                $"Failed to initialize icu::UnicodeSet from {supportedLatinSet}: {Icu.ErrorName(errorCode)}");
        }
        result!.Add(' ');  // Always allow spaces.
        result.Freeze();
        return result;
    }

    private static string IcuToLatinTransliteratorId(string supportedLatinSet)
    {
        // See https://unicode-org.github.io/icu/userguide/transforms/general
        return "Latin; [^" + supportedLatinSet + "] Latin-ASCII; Lower";
    }

    private static Transliterator BuildIcuTransliterator(string id)
    {
        if (!Transliterator.TryCreateInstance(id, UTransDirection.Forward, out Transliterator? result,
                                              out UErrorCode errorCode, out int parseErrorOffset))
        {
            if (errorCode == UErrorCode.InvalidId)
            {
                throw Status.InvalidArgument($"Failed to initialize icu::Transliterator, id \"{id}\" not found.");
            }
            throw Status.Internal(
                $"Failed to initialize icu::Transliterator at offset {parseErrorOffset} for id \"{id}\": " +
                Icu.ErrorName(errorCode));
        }
        return result!;
    }

    private static byte[] RemoveNotInSet(UnicodeSet unicodeSet, ReadOnlySpan<byte> utf8Text)
    {
        var result = new List<byte>(utf8Text.Length);
        int length = utf8Text.Length;
        for (int offset = 0; offset < length;)
        {
            int prevOffset = offset;
            OperationStatus status = Rune.DecodeFromUtf8(utf8Text[offset..], out Rune rune, out int consumed);
            offset += consumed;
            if (status != OperationStatus.Done)
            {
                throw Status.Internal($"Invalid UTF8 at byte {offset}");
            }
            if (unicodeSet.Contains(rune.Value))
            {
                result.AddRange(utf8Text[prevOffset..offset]);
            }
        }
        return [.. result];
    }

    // Creates an instance of the transliterator.
    // Construction is expensive. Constructed instances are thread-safe.
    //
    // Arguments:
    // * supportedLatinSet: output character class, e.g. "[a-z]".
    //   See UnicodeSet constructor for more details on the format.
    public static IcuTransliteratorToLatin Build(string supportedLatinSet)
    {
        UnicodeSet outputSet = BuildUnicodeSet(supportedLatinSet.Length == 0 ? "[a-z]" : supportedLatinSet);
        try
        {
            Transliterator icuTransliterator = BuildIcuTransliterator(IcuToLatinTransliteratorId(supportedLatinSet));
            return new IcuTransliteratorToLatin(outputSet, icuTransliterator);
        }
        catch
        {
            outputSet.Dispose();
            throw;
        }
    }

    // Transliterates the input to the target latin set.
    // Appends results to the given `output` list.
    public void Transliterate(ReadOnlySpan<byte> input, List<byte[]> output)
    {
        string unistr = Encoding.UTF8.GetString(input);

        ReadOnlySpan<byte> result;
        if (_outputSet.ContainsAll(unistr))
        {
            result = input;
        }
        else
        {
            string transliterated = _transliterator.Transliterate(unistr);
            result = Encoding.UTF8.GetBytes(transliterated);
        }

        // The transliteration output may contain spaces. For example, for input
        // in Han with no spaces between the logograms, a space is inserted
        // between each logogram.
        foreach (Range wordRange in result.Split((byte)' '))
        {
            ReadOnlySpan<byte> word = result[wordRange];
            if (word.IsEmpty) continue;
            byte[] clean = RemoveNotInSet(_outputSet, word);
            if (clean.Length == 0) continue;
            output.Add(clean);
        }
    }

    // String convenience overload.
    public List<string> Transliterate(string input)
    {
        var output = new List<byte[]>();
        Transliterate(Encoding.UTF8.GetBytes(input), output);
        return output.ConvertAll(Encoding.UTF8.GetString);
    }
}
