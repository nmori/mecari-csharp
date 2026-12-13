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

// C# port of mecari/base_japanese_lattice_mecari.h.

using Subako.Nlp.StructuredPerceptron;

namespace Mecari;

// Base class for Mecari Japanese lattices with linear node scorer support.
// Manages optional debug feature vectors on the lattice to avoid storing
// debug pointers in every lattice node.
//
// C++ `subako_nlp::DebugFeatureVector` is `List<DebugFeature>`.
public class BaseJapaneseLatticeMecari<TNode, TSubNode> : BaseJapaneseLattice<TNode, TSubNode>
    where TNode : BaseJapaneseNode<TSubNode>
    where TSubNode : struct, IJapaneseSubNode
{
    // Created on first use (null when debugging is disabled).
    private Dictionary<TNode, List<DebugFeature>>? _debugFeatureVectors;

    public BaseJapaneseLatticeMecari(bool debug = false)
        : base(debug)
    {
    }

    // C++ `debug_feature_vector(node)` (const) and `find_debug_feature_vector`.
    // Returns null if there is none.
    public List<DebugFeature>? DebugFeatureVector(TNode node)
    {
        if (_debugFeatureVectors == null) return null;
        return _debugFeatureVectors.TryGetValue(node, out List<DebugFeature>? result) ? result : null;
    }

    public List<DebugFeature>? FindDebugFeatureVector(TNode node) => DebugFeatureVector(node);

    // Returns the debug feature vector of `node`, creating it if necessary.
    public List<DebugFeature> MutableDebugFeatureVector(TNode node)
    {
        _debugFeatureVectors ??= new Dictionary<TNode, List<DebugFeature>>(ReferenceEqualityComparer.Instance);
        if (!_debugFeatureVectors.TryGetValue(node, out List<DebugFeature>? result))
        {
            result = [];
            _debugFeatureVectors.Add(node, result);
        }
        return result;
    }

    public override void ClearData()
    {
        base.ClearData();
        _debugFeatureVectors?.Clear();
    }
}
