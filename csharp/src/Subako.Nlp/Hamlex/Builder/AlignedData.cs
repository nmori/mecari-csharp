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

// C# port of subako_nlp/hamlex/builder/aligned_data.h.
//
// The data of a .NET `byte[]` starts at an 8-byte aligned address on 64-bit
// runtimes, so a copy into a new array provides the alignment that C++
// requests with an aligned `operator new`.

namespace Subako.Nlp.Hamlex.Builder;

public sealed class AlignedData
{
    private readonly byte[] _data;

    public AlignedData(ReadOnlySpan<byte> str)
    {
        _data = str.ToArray();
    }

    public ReadOnlyMemory<byte> Data => _data;
}
