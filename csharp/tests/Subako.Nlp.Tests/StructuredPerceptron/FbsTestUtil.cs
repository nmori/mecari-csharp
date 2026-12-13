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

// Not in C++: test helpers for flatbuffers.

using Google.FlatBuffers;
using FeatureIndexerData = global::subako_nlp.FeatureIndexerData;

namespace Subako.Nlp.Tests.StructuredPerceptron;

internal static class FbsTestUtil
{
    // flatbuffers::GetTemporaryPointer: the table at `offset` in the builder
    // (valid until the builder grows).
    public static FeatureIndexerData GetTemporaryPointer(FlatBufferBuilder fbb, Offset<FeatureIndexerData> offset) =>
        new FeatureIndexerData().__assign(fbb.DataBuffer.Length - offset.Value, fbb.DataBuffer);

    // flatbuffers::GetRoot after Finish().
    public static FeatureIndexerData FinishAndGetRoot(FlatBufferBuilder fbb, Offset<FeatureIndexerData> offset)
    {
        fbb.Finish(offset.Value);
        var bb = new ByteBuffer(fbb.SizedByteArray());
        return FeatureIndexerData.GetRootAsFeatureIndexerData(bb);
    }
}
