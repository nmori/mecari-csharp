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

// Known-answer tests for the xxHash wrappers. Expected values were computed
// with the reference xxHash library (python-xxhash: xxh32_intdigest,
// xxh3_64_intdigest).

using System.Text;
using Mecari.Deps.XxHash;

namespace Mecari.Deps.Tests.XxHash;

public class XxHashTest
{
    private static byte[] Repeated256()
    {
        var b = new byte[768];
        for (int i = 0; i < b.Length; i++) b[i] = (byte)(i % 256);
        return b;
    }

    public static TheoryData<byte[], uint, ulong> Vectors() => new()
    {
        { [], 0x02CC5D05u, 0x2D06800538D394C2UL },
        { "a"u8.ToArray(), 0x550D7456u, 0xE6C632B61E964E1FUL },
        { "abc"u8.ToArray(), 0x32D153FFu, 0x78AF5F94892F3950UL },
        { "Nobody inspects the spammish repetition"u8.ToArray(), 0xE2293B2Fu, 0x6CB00603B5CC47E9UL },
        { Repeated256(), 0xCDB946B1u, 0x4066A57F4496584AUL },
        { Encoding.UTF8.GetBytes("日本語のテキスト"), 0x7393FA36u, 0xAD03B3CD14C94ED1UL },
    };

    [Theory]
    [MemberData(nameof(Vectors))]
    public void KnownValues(byte[] data, uint xxh32, ulong xxh3)
    {
        Assert.Equal(xxh32, XxHashUtil.Hash32(data));
        Assert.Equal(xxh3, XxHashUtil.Hash3_64(data));
    }
}
