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

// C# port of the logic of
// mecari/semiotic/time_zone_data/build_time_zone_data_main.cc, run lazily at
// runtime on the embedded source files (C++ genrule `time_zone_data_ja_jp_bin`).

using System.Text;
using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Deps.Collections;
using Mecari.Deps.Marisa;
using Mecari.Internal;
using Mecari.PitchAccent;
using Subako.Nlp.Flatbuffers;
using Fbs = global::mecari;

namespace Mecari.Semiotic;

public static class TimeZoneDataBuilder
{
    public const string TimeZonesPath = "mecari/semiotic/time_zone_data/time_zones.txt";
    public const string TimeZonePronsJaJpPath = "mecari/semiotic/time_zone_data/time_zone_prons_ja_jp.tsv";

    /// <summary>Builds <c>time_zone_data_ja_jp.bin</c> from the embedded source files.</summary>
    public static byte[] BuildJaJp() =>
        Build([SemioticResources.Get(TimeZonesPath)], [SemioticResources.Get(TimeZonePronsJaJpPath)]);

    // Parses a 2-column TSV file.
    // The TSV file may contain #-comments.
    // Initial # can be escaped as \#.
    private static void AddMappingsFromTsvFile(ReadOnlyMemory<byte> file,
                                               Dictionary<string, (string Pron, string Spelling)> output)
    {
        int lineNum = 0;
        foreach (ReadOnlyMemory<byte> lineBuffer in SemioticResources.ReadLines(file))
        {
            ++lineNum;
            ReadOnlySpan<byte> line = lineBuffer.Span;
            if (line.IsEmpty || line[0] == '#') continue;
            if (line.StartsWith("\\#"u8)) line = line[1..];
            List<string> fields = SplitSkipEmpty(line, (byte)'\t');
            if (fields.Count != 2 && fields.Count != 3)
            {
                throw Status.InvalidArgument(
                    $"Expected 2 or 3 fields in {lineNum}\n{Internal.AbslStrings.Utf8SafeCHexEscape(lineBuffer.Span)}");
            }
            output.TryGetValue(fields[0], out (string Pron, string Spelling) value);
            value.Pron = fields[1];
            if (fields.Count == 3) value.Spelling = fields[2];
            value.Spelling ??= "";
            output[fields[0]] = value;
        }
    }

    // Loads newline-separated strings from a text file.
    // The text file may contain #-comments.
    // Initial # can be escaped as \#.
    private static void AddStringsFromTxtFile(ReadOnlyMemory<byte> file, List<byte[]> output)
    {
        foreach (ReadOnlyMemory<byte> lineBuffer in SemioticResources.ReadLines(file))
        {
            ReadOnlySpan<byte> line = lineBuffer.Span;
            if (line.IsEmpty || line[0] == '#') continue;
            if (line.StartsWith("\\#"u8)) line = line[1..];
            output.Add(line.ToArray());
        }
    }

    internal static List<string> SplitSkipEmpty(ReadOnlySpan<byte> line, byte delimiter)
    {
        var result = new List<string>();
        foreach (Range r in line.Split(delimiter))
        {
            ReadOnlySpan<byte> field = line[r];
            if (!field.IsEmpty) result.Add(Encoding.UTF8.GetString(field));
        }
        return result;
    }

    // C++ `ValidatePron` (shared with the monetary data builder): the pron must
    // parse with the pitch accent annotation parser, with in-bounds lexical
    // accents and at most one lexical accent per part.
    internal static void ValidatePron(string pronStr)
    {
        byte[] pron = Encoding.UTF8.GetBytes(pronStr);
        var parsed = new List<PronAndLexAccents>(4);
        JapanesePitchAccentAnnotationParser.ParsePronWithLexicalAccents(pron, parsed);
        foreach (PronAndLexAccents part in parsed)
        {
            try
            {
                JapanesePitchAccentAnnotationParser.ValidateLexicalAccentBounds(part);
            }
            catch (StatusException e)
            {
                throw new StatusException(e.Code, $"{e.Message} for {AbslStrings.Utf8SafeCHexEscape(pron)}", e);
            }
            if (part.Accents.Count > 1)
            {
                throw Status.InvalidArgument(
                    $"More than one lexical accent for: {AbslStrings.Utf8SafeCHexEscape(pron)}");
            }
        }
    }

    private sealed class TimeZoneInfo
    {
        public List<string> PronParts { get; set; } = [];
        public List<string> Spellings { get; set; } = [];
    }

    /// <summary>
    /// C++ <c>Run()</c>: <paramref name="timeZones"/> and <paramref name="timeZoneProns"/>
    /// are the contents of the files given by <c>--time_zones</c> and
    /// <c>--time_zone_prons</c>. Returns the serialized <c>TimeZoneDataBuffer</c>.
    /// </summary>
    public static byte[] Build(IEnumerable<ReadOnlyMemory<byte>> timeZones,
                               IEnumerable<ReadOnlyMemory<byte>> timeZoneProns)
    {
        var timeZonesSurfaces = new List<byte[]>();
        foreach (ReadOnlyMemory<byte> file in timeZones) AddStringsFromTxtFile(file, timeZonesSurfaces);
        var timeZonesPronsMap = new Dictionary<string, (string Pron, string Spelling)>(StringComparer.Ordinal);
        foreach (ReadOnlyMemory<byte> file in timeZoneProns) AddMappingsFromTsvFile(file, timeZonesPronsMap);
        timeZonesSurfaces.Sort(ByteArrayComparer.Instance);

        var keyset = new Keyset();
        foreach (byte[] surface in timeZonesSurfaces) keyset.PushBack(surface);
        var trie = new Trie();
        trie.Build(keyset);

        var tzInfos = new TimeZoneInfo[keyset.NumKeys];
        for (int i = 0; i < tzInfos.Length; ++i) tzInfos[i] = new TimeZoneInfo();
        for (int i = 0; i < keyset.NumKeys; ++i)
        {
            string key = Encoding.UTF8.GetString(keyset[i].Span);
            if (!timeZonesPronsMap.TryGetValue(key, out (string Pron, string Spelling) pron)) continue;
            ValidatePron(pron.Pron);
            TimeZoneInfo info = tzInfos[keyset[i].Id];
            info.PronParts = [.. pron.Pron.Split(' ', StringSplitOptions.RemoveEmptyEntries)];
            info.Spellings = [.. pron.Spelling.Split(' ', StringSplitOptions.RemoveEmptyEntries)];
            if (info.Spellings.Count != 0)
            {
                Status.RetCheck(info.Spellings.Count == info.PronParts.Count, key);
            }
        }

        var fbb = new FlatBufferBuilder(1024);
        var entries = new Offset<Fbs.TimeZoneDataBufferEntry>[tzInfos.Length];
        for (int t = 0; t < tzInfos.Length; ++t)
        {
            TimeZoneInfo tzInfo = tzInfos[t];
            var pronOffsets = new StringOffset[tzInfo.PronParts.Count];
            for (int i = 0; i < pronOffsets.Length; ++i) pronOffsets[i] = fbb.CreateSharedString(tzInfo.PronParts[i]);
            var spellingOffsets = new StringOffset[tzInfo.Spellings.Count];
            for (int i = 0; i < spellingOffsets.Length; ++i)
            {
                spellingOffsets[i] = fbb.CreateSharedString(tzInfo.Spellings[i]);
            }
            VectorOffset pronVector = Fbs.TimeZoneDataBufferEntry.CreateVerbalizationVector(fbb, pronOffsets);
            VectorOffset spellingVector = Fbs.TimeZoneDataBufferEntry.CreateSpellingVector(fbb, spellingOffsets);
            entries[t] = Fbs.TimeZoneDataBufferEntry.CreateTimeZoneDataBufferEntry(fbb, pronVector, spellingVector);
        }

        // Marisa requires alignof(uint64_t) alignment, as it stores 64-bit
        // integers for vector lengths.
        byte[] trieIndexData = trie.ToArray();
        VectorOffset trieOffset = FlatbuffersBuild.CreateVectorFromVector(trieIndexData, fbb, alignment: 8);

        VectorOffset entriesOffset = Fbs.TimeZoneDataBuffer.CreateTimeZonesVector(fbb, entries);
        fbb.Finish(Fbs.TimeZoneDataBuffer.CreateTimeZoneDataBuffer(fbb, entriesOffset, trieOffset).Value);
        return fbb.SizedByteArray();
    }
}
