// Copyright (c) 2010-2025, Susumu Yata
// All rights reserved.
//
// Redistribution and use in source and binary forms, with or without
// modification, are permitted provided that the following conditions are met:
//
// - Redistributions of source code must retain the above copyright notice,
//   this list of conditions and the following disclaimer.
// - Redistributions in binary form must reproduce the above copyright notice,
//   this list of conditions and the following disclaimer in the documentation
//   and/or other materials provided with the distribution.
//
// THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
// AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
// IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE
// ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE
// LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR
// CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF
// SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS
// INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN
// CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE)
// ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE
// POSSIBILITY OF SUCH DAMAGE.
//
// marisa-trie is dual licensed under BSD-2-Clause OR LGPL-2.1-or-later; this
// port is distributed under the BSD-2-Clause option.

// C# port of marisa-trie 0.3.1 tests/io-test.cc.
//
// The C++ file-descriptor and FILE* variants map to Stream in C#.

using Mecari.Deps.Marisa;
using Mecari.Deps.Marisa.Grimoire;

namespace Mecari.Deps.Tests.Marisa;

public sealed class IoTest : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"marisa-io-test-{Guid.NewGuid():N}.dat");

    public void Dispose()
    {
        if (File.Exists(_path))
        {
            File.Delete(_path);
        }
    }

    [Fact]
    public void TestFilename()
    {
        {
            using var writer = new Writer();
            writer.Open(_path);

            writer.Write(123U);
            writer.Write(234U);

            double[] values = [3.45, 4.56];
            writer.Write<double>(values);
        }

        {
            using var reader = new Reader();
            reader.Open(_path);

            Assert.Equal(123U, reader.Read<uint>());
            Assert.Equal(234U, reader.Read<uint>());

            var values = new double[2];
            reader.Read<double>(values);
            Assert.Equal(3.45, values[0]);
            Assert.Equal(4.56, values[1]);

            Assert.Throws<MarisaException>(() => reader.Read<byte>());
        }

        foreach (MapFlags flags in new[] { MapFlags.None, MapFlags.Populate })
        {
            using var mapper = new Mapper();
            mapper.Open(_path, flags);

            Assert.Equal(123U, mapper.Map<uint>());
            Assert.Equal(234U, mapper.Map<uint>());

            MappedRegion region = mapper.MapArray<double>(2);
            ReadOnlySpan<double> values = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, double>(
                System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpan(ref region.GetReference(), 16));
            Assert.Equal(3.45, values[0]);
            Assert.Equal(4.56, values[1]);

            Assert.Throws<MarisaException>(() => mapper.Map<byte>());
        }

        {
            using var writer = new Writer();
            writer.Open(_path);
        }

        {
            using var reader = new Reader();
            reader.Open(_path);

            Assert.Throws<MarisaException>(() => reader.Read<byte>());
        }
    }

    [Fact]
    public void TestFd()
    {
        // File descriptors are represented by FileStream.
        using (var stream = new FileStream(_path, FileMode.Create, FileAccess.Write))
        {
            using var writer = new Writer();
            writer.Open(stream);

            writer.Write(234U);

            double[] values = [34.5, 67.8];
            writer.Write<double>(values);
        }

        using (var stream = new FileStream(_path, FileMode.Open, FileAccess.Read))
        {
            using var reader = new Reader();
            reader.Open(stream);

            Assert.Equal(234U, reader.Read<uint>());

            var values = new double[2];
            reader.Read<double>(values);
            Assert.Equal(34.5, values[0]);
            Assert.Equal(67.8, values[1]);

            Assert.Throws<MarisaException>(() => reader.Read<byte>());
        }
    }

    [Fact]
    public void TestStream()
    {
        var stream = new MemoryStream();

        {
            using var writer = new Writer();
            writer.Open(stream);

            writer.Write(12U);

            double[] values = [3.4, 5.6];
            writer.Write<double>(values);
        }

        stream.Position = 0;
        {
            using var reader = new Reader();
            reader.Open(stream);

            Assert.Equal(12U, reader.Read<uint>());

            var values = new double[2];
            reader.Read<double>(values);
            Assert.Equal(3.4, values[0]);
            Assert.Equal(5.6, values[1]);

            Assert.Throws<MarisaException>(() => reader.Read<byte>());
        }
    }

    [Fact]
    public void TestMapUnalignedMemory()
    {
        // Mapping works on unaligned slices of a larger buffer.
        var buffer = new byte[3 + 12];
        BitConverter.TryWriteBytes(buffer.AsSpan(3), 0x12345678U);
        BitConverter.TryWriteBytes(buffer.AsSpan(7), 0x0102030405060708UL);

        using var mapper = new Mapper();
        mapper.Open(buffer.AsMemory(3));
        Assert.Equal(0x12345678U, mapper.Map<uint>());
        Assert.Equal(0x0102030405060708UL, mapper.Map<ulong>());
        Assert.Throws<MarisaException>(() => mapper.Map<byte>());
    }
}
