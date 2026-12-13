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

// C# port of mecari/foreign_script/foreign_to_kana/hiragana_to_romaji_data.h/.cc.
//
// The C++ build embeds `hiragana_to_romaji_data.bin`, built by
// build_short_string_prefix_map_data (without --inverse) from hiragana_to_romaji.tsv.
// Here the same bytes are built lazily from the embedded TSV.

using Google.FlatBuffers;
using Fbs = global::mecari.foreign_to_kana;

namespace Mecari.ForeignScript.ForeignToKana;

public static class HiraganaToRomajiData
{
    private static readonly Lazy<byte[]> DataBin =
        new(() => BuildShortStringPrefixMapData.Build(EmbeddedData.HiraganaToRomajiTsv, inverse: false));

    private static readonly Lazy<ShortStringPrefixMap> Data = new(() =>
        ShortStringPrefixMap.Create(
            Fbs.ShortStringPrefixMapDataFb.GetRootAsShortStringPrefixMapDataFb(new ByteBuffer(DataBin.Value))));

    // The bytes of `hiragana_to_romaji_data.bin`.
    public static ReadOnlyMemory<byte> EmbeddedBinary => DataBin.Value;

    // Returns the HiraganaToRomajiData singleton backed by the embedded binary.
    public static ShortStringPrefixMap GetEmbeddedHiraganaToRomajiData() => Data.Value;
}
