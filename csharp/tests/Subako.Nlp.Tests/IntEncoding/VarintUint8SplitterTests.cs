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

// C# port of subako_nlp/int_encoding/varint_uint8_splitter_test.cc.

using Subako.Nlp.IntEncoding;

namespace Subako.Nlp.Tests.IntEncoding;

public class VarintUint8SplitterTest
{
    [Fact]
    public void Basic()
    {
        var first = new List<byte>();
        for (uint i = 100; i < 200; ++i)
        {
            IntEncode.EncodeVarint32(first, i);
        }

        var second = new List<byte>();
        for (uint i = 17000; i < 17100; ++i)
        {
            IntEncode.EncodeVarint32(second, i);
        }

        var third = new List<byte>();
        for (uint i = 1 << 28; i < (1 << 28) + 4; ++i)
        {
            IntEncode.EncodeVarint32(third, i);
        }

        byte[] kSeparator = [0];
        byte[] joined = [.. first, .. kSeparator, .. second, .. kSeparator, .. third, .. kSeparator, .. kSeparator];
        List<byte[]> pieces = new VarintUint8Splitter(joined, 0).ToList();
        Assert.Equal(5, pieces.Count);
        Assert.Equal(first.ToArray(), pieces[0]);
        Assert.Equal(second.ToArray(), pieces[1]);
        Assert.Equal(third.ToArray(), pieces[2]);
        Assert.Empty(pieces[3]);
        Assert.Empty(pieces[4]);
    }

    [Fact]
    public void FindUint8InVarintArray()
    {
        // 0x80 0x00 is a two-byte varint (0), so its 0x00 is not a separator.
        byte[] encoded = [0x80, 0x00, 0x05, 0x00];
        Assert.Equal(3, VarintUint8Splitter.FindUint8InVarintArray(encoded, 0));
        Assert.Equal(2, VarintUint8Splitter.FindUint8InVarintArray(encoded, 5));
        Assert.Equal(-1, VarintUint8Splitter.FindUint8InVarintArray(encoded, 7));
    }
}
