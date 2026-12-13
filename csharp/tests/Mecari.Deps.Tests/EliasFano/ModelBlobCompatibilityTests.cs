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

// Not in C++: compatibility with Elias-Fano blobs produced by the C++ encoder
// in the released models. Every flatbuffer byte vector that holds a complete
// version 3 Elias-Fano encoding is decoded with all decoder APIs, then
// re-encoded with Encoder2 and compared byte for byte.

using Mecari.Deps.EliasFano;
using Mecari.Deps.Testing;

namespace Mecari.Deps.Tests.EliasFano;

public class ModelBlobCompatibilityTest
{
    [Theory]
    [InlineData("mecari_pron_aligner.bin", 1)]
    [InlineData("mecari_foreign_to_kana.bin", 2)]
    public void DecodesAndReencodesIdentically(string modelName, int expectedBlobs)
    {
        string path = Path.Combine(RepoPaths.ModelsDir, modelName);
        Assert.SkipUnless(File.Exists(path), "model not downloaded");
        byte[] data = File.ReadAllBytes(path);
        int found = 0;
        // A flatbuffer byte vector is a 4-byte aligned uint32 length followed by
        // the bytes.
        for (int p = 0; p + 8 < data.Length; p += 4)
        {
            uint len = BitConverter.ToUInt32(data, p);
            if (len < 16 || len > data.Length - p - 4) continue;
            if (data[p + 4] != 3) continue;  // version 3
            var blob = new ArraySegment<byte>(data, p + 4, (int)len);
            if (Coding.EncodedSize(blob) != len) continue;
            found++;

            var opts = Options.Decode(blob);
            var dec = Decoder.Make(blob);
            var values = dec.ToList();
            Assert.Equal((int)opts.Size, values.Count);
            for (int i = 1; i < values.Count; i++) Assert.True(values[i - 1] <= values[i]);
            var fdec = ForwardDecoder.Make(blob);
            for (int i = 0; i < values.Count; i++, fdec.Next()) Assert.Equal(values[i], fdec.Value);
            Assert.True(fdec.Done);
            for (int i = 0; i < values.Count; i += 97)
            {
                Assert.Equal(values[i], dec.IteratorAt((uint)i).Value);
                Assert.True(dec.Exists(values[i]));
                Assert.Equal(values[i], values[(int)dec.LowerBound(values[i])]);
            }

            var enc = new Encoder2((Options.Index)opts.IndexBits);
            Assert.True(enc.Append(values.ToArray()));
            Assert.Equal(blob.ToArray(), enc.Finalize());
        }
        Assert.Equal(expectedBlobs, found);
    }
}
