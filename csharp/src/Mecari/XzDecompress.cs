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


// C# port of mecari/xz_decompress.h/.cc (liblzma replaced by SharpCompress).

using Mecari.Deps.Abseil;
using SharpCompress.Compressors.Xz;

namespace Mecari;

/// <summary>xz (LZMA2) decompression.</summary>
public static class Xz
{
    /// <summary>
    /// Decompresses the xz data in <paramref name="compressed"/>. Like
    /// <c>lzma_stream_decoder(..., LZMA_CONCATENATED)</c>, concatenated xz
    /// streams (optionally separated by stream padding) are decoded in sequence.
    /// Throws an Unknown <see cref="StatusException"/> on failure.
    /// </summary>
    public static byte[] XzDecompress(ReadOnlySpan<byte> compressed, int bufferSize = 64 * 1024)
    {
        using var input = new MemoryStream(compressed.ToArray(), writable: false);
        using var output = new MemoryStream(compressed.Length * 4);
        XzDecompress(input, output, bufferSize);
        return output.ToArray();
    }

    /// <summary>
    /// Streaming variant: decompresses <paramref name="input"/> into
    /// <paramref name="output"/> chunk by chunk.
    /// </summary>
    public static void XzDecompress(Stream input, Stream output, int bufferSize = 64 * 1024)
    {
        var buffer = new byte[bufferSize];
        bool first = true;
        while (true)
        {
            if (!first)
            {
                // Concatenated streams: skip stream padding (NUL bytes) and stop at EOF.
                if (!input.CanSeek) break;
                while (input.Position < input.Length && PeekByte(input) == 0) input.ReadByte();
                if (input.Position >= input.Length) break;
            }
            first = false;
            try
            {
                using var xz = new XZStream(new NonClosingStream(input));
                int n;
                while ((n = xz.Read(buffer, 0, buffer.Length)) > 0)
                {
                    output.Write(buffer, 0, n);
                }
            }
            catch (Exception e) when (e is not StatusException and not OutOfMemoryException)
            {
                throw new StatusException(StatusCode.Unknown,
                    "Decompression failed (end of stream not reached)", e);
            }
            if (!input.CanSeek) break;
        }
    }

    /// <summary>
    /// Returns a read-only stream that decompresses <paramref name="input"/>
    /// incrementally (single xz stream), for callers that consume the
    /// decompressed data as it arrives.
    /// </summary>
    public static Stream OpenDecompressStream(Stream input, bool leaveOpen = false) =>
        new XZStream(leaveOpen ? new NonClosingStream(input) : input);

    private static int PeekByte(Stream s)
    {
        long pos = s.Position;
        int b = s.ReadByte();
        s.Position = pos;
        return b;
    }

    private sealed class NonClosingStream(Stream inner) : Stream
    {
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => false;
        public override long Length => inner.Length;

        public override long Position
        {
            get => inner.Position;
            set => inner.Position = value;
        }

        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override int Read(Span<byte> buffer) => inner.Read(buffer);
        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
