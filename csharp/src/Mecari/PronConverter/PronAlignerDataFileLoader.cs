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


// C# port of mecari/pron_converter/pron_aligner_data_file_loader.h/.cc.

using Mecari.Deps.Abseil;

namespace Mecari.PronConverter;

/// <summary>
/// Owns <see cref="PronAlignerData"/> together with its backing FlatBuffer
/// byte buffer.
/// </summary>
public sealed class OwnedPronAlignerData
{
    private readonly byte[] _buffer;

    private OwnedPronAlignerData(byte[] buffer, PronAlignerData data)
    {
        _buffer = buffer;
        Data = data;
    }

    public PronAlignerData Data { get; }

    /// <summary>The backing FlatBuffer bytes.</summary>
    public ReadOnlyMemory<byte> Buffer => _buffer;

    /// <summary>Throws <see cref="StatusException"/> on invalid data.</summary>
    public static OwnedPronAlignerData Build(byte[]? buffer)
    {
        if (buffer is null)
        {
            throw Status.InvalidArgument("PronAlignerData buffer is null");
        }
        PronAlignerData data = PronAlignerData.FromFlatBuffer(buffer);
        return new OwnedPronAlignerData(buffer, data);
    }
}

public static class PronAlignerDataFileLoader
{
    /// <summary>
    /// Loads <see cref="PronAlignerData"/> from a FlatBuffer file.
    /// Throws <see cref="StatusException"/> on failure.
    /// </summary>
    public static OwnedPronAlignerData LoadPronAlignerDataFromFile(string filename)
    {
        byte[] buf;
        using (ReadableFile input = Filesystem.NewReadableFileAsStatusOr(filename, isBinary: true))
        {
            Status.RetCheck(input.ReadAll(out buf));
        }
        return OwnedPronAlignerData.Build(buf);
    }
}
