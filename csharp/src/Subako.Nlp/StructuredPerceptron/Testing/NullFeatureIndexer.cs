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

// C# port of subako_nlp/structured_perceptron/testing/null_feature_indexer.h.

using Mecari.Deps.Abseil;
using FeatureIndexerHashFunction = global::subako_nlp.FeatureIndexerHashFunction;

namespace Subako.Nlp.StructuredPerceptron.Testing;

public sealed class NullFeatureIndexer : BaseFeatureIndexer
{
    public NullFeatureIndexer() : base(FeatureIndexerHashFunction.FARMHASH32)
    {
    }

    public override StatusException? StatusError => null;

    public override uint IdFromFingerprint(uint fp) => IndexedFloatFeature.InvalidIndex;

    public override int Size => 0;

    public override float Dot(ReadOnlySpan<IndexedFloatFeature> fv) => 0;

    public override float GetWeight(uint index) => 0;
}
