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

// C# port of subako_nlp/hamlex/builder/encoders/single_byte_encoder.h.

using System.Runtime.CompilerServices;

namespace Subako.Nlp.Hamlex.Builder.Encoders;

// Encodes a single byte directly. `T` must be a one-byte type (`byte`,
// `sbyte`, `bool` or an enum with such an underlying type).
public readonly struct SingleByteEncoder<T> : IValueEncoder<T>
    where T : unmanaged
{
    public void Encode(T value, List<byte> output)
    {
        if (Unsafe.SizeOf<T>() != 1)
        {
            throw new NotSupportedException("SingleByteEncoder requires a one-byte type");
        }
        output.Add(Unsafe.As<T, byte>(ref value));
    }
}
