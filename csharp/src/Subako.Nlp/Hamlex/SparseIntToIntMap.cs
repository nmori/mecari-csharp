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

// C# port of subako_nlp/hamlex/sparse_int_to_int_map.h/.cc.

using Mecari.Deps.EliasFano;
using Subako.Nlp.Hamlex.Decoders;
using SparseIntToIntMapFb = global::subako_nlp.hamlex.SparseIntToIntMapFb;

namespace Subako.Nlp.Hamlex;

// A sparse integer-to-integer map, encoded as an Elias-Fano array of keys
// and a `ShrunkArray` of values.
public sealed class SparseIntToIntMap
{
    private readonly Decoder _keyDecoder;
    private readonly ShrunkArrayElementDecoder _valueDecoder;

    private SparseIntToIntMap(Decoder keyDecoder, ShrunkArrayElementDecoder valueDecoder)
    {
        _keyDecoder = keyDecoder;
        _valueDecoder = valueDecoder;
    }

    // `fb` must outlive the result. Throws a `StatusException` on invalid
    // data.
    public static SparseIntToIntMap From(SparseIntToIntMapFb fb)
    {
        Decoder keyDecoder = Decoder.Make(FbBytes.Get(fb.GetKeysBytes()));
        return new SparseIntToIntMap(keyDecoder, new ShrunkArrayElementDecoder(fb.Values!.Value));
    }

    // Returns the value for `key`, or null if there is none.
    public ulong? this[ulong key]
    {
        get
        {
            uint index = _keyDecoder.LowerBound(key);
            if (index >= _keyDecoder.Size || _keyDecoder.IteratorAt(index).Value != key)
            {
                return null;
            }
            return _valueDecoder[index];
        }
    }

    public int Size => (int)_keyDecoder.Size;
}
