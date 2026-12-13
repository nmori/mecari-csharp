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

// Thin wrappers for the xxHash functions used by Subako NLP
// (subako_nlp/structured_perceptron/feature_indexer.h):
//   XXH32(data, size, /*seed=*/0)  -> XxHashUtil.Hash32
//   XXH3_64bits(data, size)        -> XxHashUtil.Hash3_64
// Implemented with System.IO.Hashing, which is bit-compatible with the
// reference xxHash library.

using System.IO.Hashing;

namespace Mecari.Deps.XxHash;

public static class XxHashUtil
{
    /// <summary>XXH32(data, size, 0).</summary>
    public static uint Hash32(ReadOnlySpan<byte> data) => XxHash32.HashToUInt32(data, seed: 0);

    /// <summary>XXH3_64bits(data, size) (seed 0, default secret).</summary>
    public static ulong Hash3_64(ReadOnlySpan<byte> data) => XxHash3.HashToUInt64(data);
}
