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

// C# port of gloop/util/coding/elias_fano/options_test.cc. The C++ suite is
// named `_` for the TESTs and `OptionsTest` for the fuzz test.

using Mecari.Deps.Abseil;
using Mecari.Deps.EliasFano;

namespace Mecari.Deps.Tests.EliasFano;

public class OptionsTest
{
    [Fact]
    public void Empty()
    {
        var o = new Options(0, 0);
        Assert.Equal(0, o.Width);
        Assert.Equal(0u, o.OneBits);
        Assert.Equal(0u, o.ZeroBits);
    }

    [Fact]
    public void Max()
    {
        var o = new Options(uint.MaxValue, uint.MaxValue);
        Assert.Equal(0, o.Width);
        Assert.Equal(uint.MaxValue, o.OneBits);
        Assert.Equal(uint.MaxValue, o.ZeroBits);
    }

    [Fact]
    public void WhenZerosWouldBeMoreThan2_32()
    {
        var o = new Options(uint.MaxValue, (ulong)uint.MaxValue + 1);
        Assert.Equal(1, o.Width);
        Assert.Equal(uint.MaxValue, o.OneBits);
        Assert.Equal(uint.MaxValue / 2 + 1, o.ZeroBits);
    }

    [Fact]
    public void Override()
    {
        var o = new Options(10, 128);
        o.OverrideWidth(1);
        Assert.Equal(1, o.Width);
        Assert.Equal(10u, o.OneBits);
        Assert.Equal(64u, o.ZeroBits);
    }

    // FUZZ_TEST(OptionsTest, Garbage): just test that it doesn't crash.
    // Decoding garbage either succeeds or reports a StatusException.
    [Fact]
    public void Garbage()
    {
        var rng = new Random(42);
        for (int trial = 0; trial < 20000; ++trial)
        {
            var input = new byte[rng.Next(0, 24)];
            rng.NextBytes(input);
            // Bias towards small varints so that decoding gets further.
            for (int i = 0; i < input.Length; ++i)
            {
                if (rng.Next(3) == 0) input[i] &= 0x7f;
                if (rng.Next(4) == 0) input[i] &= 0x07;
            }
            DecodeGarbage(input);
        }
        DecodeGarbage([]);
        DecodeGarbage([3, 3, 1, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0x01, 0]);
        DecodeGarbage([3, 3, 0xff, 0xff, 0xff, 0xff, 0x0f, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0x01, 57]);
    }

    private static void DecodeGarbage(byte[] input)
    {
        try
        {
            var o = Options.Decode(input);
            Assert.InRange(o.Width, Options.MinWidth, Options.MaxWidth);
        }
        catch (StatusException)
        {
            // Errors are fine.
        }
    }

    [Fact]
    public void EncodeDecodeRoundtrip()
    {
        var o = new Options(1000, 123456789).SetIndexes(Options.Index.Ones);
        var buf = new byte[Options.EncodingLength(o)];
        Assert.Equal(buf.Length, Options.Encode(o, buf));
        var d = Options.Decode(buf);
        Assert.Equal(o.DebugString(), d.DebugString());
        Assert.Equal("V=3 N=1000 M=123456789 #ones=1000 #zeros=1883 width=16 indexes=1", d.DebugString());
    }
}
