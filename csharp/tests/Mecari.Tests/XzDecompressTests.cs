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


// C# port of mecari/xz_decompress_test.cc.

using System.Text;

namespace Mecari.Tests;

public class XzDecompressTest
{
    private static readonly byte[] kCompressed =
    [
        253, 55, 122, 88, 90, 0, 0, 4, 230, 214, 180, 70, 2, 0, 33,
        1, 22, 0, 0, 0, 116, 47, 229, 163, 1, 0, 3, 116, 101, 115,
        116, 0, 165, 117, 12, 193, 167, 253, 21, 250, 0, 1, 28, 4, 111,
        44, 156, 193, 31, 182, 243, 125, 1, 0, 0, 0, 0, 4, 89, 90,
    ];

    [Fact]
    public void BasicTest()
    {
        const string kExpectedDecompressed = "test";

        byte[] decompressed = Xz.XzDecompress(kCompressed);
        Assert.Equal(kExpectedDecompressed, Encoding.UTF8.GetString(decompressed));
    }

    // Additional C# test: concatenated xz streams (LZMA_CONCATENATED).
    [Fact]
    public void ConcatenatedStreams()
    {
        byte[] doubled = [.. kCompressed, .. kCompressed];
        Assert.Equal("testtest", Encoding.UTF8.GetString(Xz.XzDecompress(doubled)));
    }

    // Additional C# test: the streaming API.
    [Fact]
    public void Streaming()
    {
        using var input = new MemoryStream(kCompressed);
        using Stream xz = Xz.OpenDecompressStream(input);
        using var reader = new StreamReader(xz, Encoding.UTF8);
        Assert.Equal("test", reader.ReadToEnd());
    }
}
