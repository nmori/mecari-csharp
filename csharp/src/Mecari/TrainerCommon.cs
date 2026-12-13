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

// C# port of mecari/trainer_common.h.

using FeatureIndexerHashFunction = global::subako_nlp.FeatureIndexerHashFunction;

namespace Mecari;

public static class TrainerCommon
{
    public const FeatureIndexerHashFunction TrainerHashFunction = FeatureIndexerHashFunction.FARMHASH32;

    // C++ `strings::SimpleItoaWithCommas` (for training logs).
    internal static string ItoaWithCommas(long value) =>
        value.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
}

// Transient data shared by all structured learning instances.
public sealed class TrainerSharedTransientBuffer
{
    [ThreadStatic]
    private static HashSet<JapaneseNodeMecari>? t_nodesetBuffer;

    // Returns the (cleared) thread-local node set (C++ `nodeset_buffer()`,
    // compared by reference like C++ pointers).
    public HashSet<JapaneseNodeMecari> NodesetBuffer()
    {
        HashSet<JapaneseNodeMecari> buffer = t_nodesetBuffer ??= new HashSet<JapaneseNodeMecari>(
            ReferenceEqualityComparer.Instance);
        buffer.Clear();
        return buffer;
    }
}
