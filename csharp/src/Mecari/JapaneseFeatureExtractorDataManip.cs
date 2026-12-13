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

// C# port of mecari/japanese_feature_extractor_data_manip.h/.cc.

using Google.FlatBuffers;
using Google.Protobuf.Collections;
using Mecari.Deps.Abseil;
using Mecari.Deps.Marisa;
using Subako.Nlp.Flatbuffers;
using Fbs = global::mecari;
using Proto = Mecari.Fbsproto;

namespace Mecari;

public static class JapaneseFeatureExtractorDataManip
{
    private static VectorOffset BuildTrie(FlatBufferBuilder fbb, RepeatedField<string> strings)
    {
        var trie = new Trie();
        var keyset = new Keyset();
        foreach (string str in strings) keyset.PushBack(str);
        trie.Build(keyset, NumTries.Min);
        using var output = new MemoryStream();
        trie.Write(output);
        // Marisa requires 8-byte alignment because it stores 64-bit
        // integers for vector lengths.
        return FlatbuffersBuild.CreateVectorFromVector(output.ToArray(), fbb, alignment: 8);
    }

    public static Offset<Fbs.JapaneseFeatureExtractorConfig> FromProto(
        FlatBufferBuilder fbb, Proto.JapaneseFeatureExtractorConfig proto)
    {
        VectorOffset trie = BuildTrie(fbb, proto.SalientDashTokens);
        return Fbs.JapaneseFeatureExtractorConfig.CreateJapaneseFeatureExtractorConfig(
            fbb, proto.LeftContextWidth, trie, proto.Version);
    }

    public static Offset<Fbs.JapaneseFeatureExtractorConfig> Copy(
        FlatBufferBuilder fbb, Fbs.JapaneseFeatureExtractorConfig? data)
    {
        Status.Check(data.HasValue);
        Fbs.JapaneseFeatureExtractorConfig d = data!.Value;
        ArraySegment<byte>? trie = d.GetSalientDashTokensTrieBytes();
        VectorOffset trieOffset = FlatbuffersBuild.CreateVectorFromVector(
            trie.HasValue ? (ReadOnlySpan<byte>)trie.Value : default, fbb, alignment: 8);
        return Fbs.JapaneseFeatureExtractorConfig.CreateJapaneseFeatureExtractorConfig(
            fbb, d.LeftContextWidth, trieOffset, d.Version);
    }
}
