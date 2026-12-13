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

// C# port of the parts of gloop/strings/bytestream.h used by the CSV parser:
// strings::ByteSource and strings::ArrayByteSource.

namespace Mecari.Deps.Csv;

/// <summary>A source of bytes read in fragments (strings::ByteSource).</summary>
public interface IByteSource
{
    /// <summary>Returns the number of bytes left to read from the source.</summary>
    long Available { get; }

    /// <summary>
    /// Returns a fragment of the next bytes in the source (may be longer than
    /// <see cref="Available"/>; it is empty iff Available == 0). The fragment
    /// stays valid until the next <see cref="Skip"/>.
    /// </summary>
    ReadOnlyMemory<byte> Peek();

    /// <summary>Skips the next n bytes. REQUIRES: n &lt;= Available.</summary>
    void Skip(long n);
}

/// <summary>A byte source over a contiguous buffer (strings::ArrayByteSource).</summary>
public sealed class ArrayByteSource : IByteSource
{
    private ReadOnlyMemory<byte> _input;

    public ArrayByteSource(ReadOnlyMemory<byte> input)
    {
        _input = input;
    }

    public long Available => _input.Length;

    public ReadOnlyMemory<byte> Peek() => _input;

    public void Skip(long n) => _input = _input[checked((int)n)..];
}
