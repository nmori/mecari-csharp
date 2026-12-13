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

// C# port of subako_nlp/unicode/utf8_encode_test.cc.

using Subako.Nlp.Unicode;

namespace Subako.Nlp.Tests.Unicode;

public class Utf8EncodeTest
{
    [Fact]
    public void EncodeUtf8Test()
    {
        var buf = new byte[16];
        for (int cp = 1; cp <= Utf8Decode.MaxCodePoint; ++cp)
        {
            if (!Utf8Decode.IsValidCodePoint(cp)) continue;
            int mblen = Utf8Encode.UnsafeEncodeUtf8(cp, buf);
            int c = Utf8Decode.DecodeUtf8(buf.AsSpan(0, 16), out int mblen2);
            Assert.Equal(mblen, mblen2);
            Assert.Equal(cp, c);
        }

        Assert.Equal(1, Utf8Encode.UnsafeEncodeUtf8(0, buf));
        Assert.Equal(0, buf[0]);

        // non UCS4
        int len;
        Assert.False(Utf8Encode.EncodeUtf8(0x7000000, buf, out len));
        Assert.Equal(3, len);
        Assert.Equal(Utf8Decode.ReplacementCharacter, Utf8Decode.DecodeUtf8(buf.AsSpan(0, 16), out len));
        Assert.Equal(3, len);

        Assert.False(Utf8Encode.EncodeUtf8(0x8000001, buf, out len));
        Assert.Equal(3, len);
        Assert.Equal(Utf8Decode.ReplacementCharacter, Utf8Decode.DecodeUtf8(buf.AsSpan(0, 16), out len));
        Assert.Equal(3, len);
    }
}
