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

// C# port of subako_nlp/text_lattice/viterbi_decoder_node_data.h.

namespace Subako.Nlp.TextLattice;

/// <summary>
/// The Node data used by TextLatticeViterbiDecoder.
///
/// C++ implements this as a mixin template
/// (`TextLatticeViterbiDecoderNodeData<Base>`); in C# it is a class in the
/// single inheritance chain (TextLatticeNode -> this -> client node). The
/// prev-constraints storage of C++'s `TextLatticeNodeWithPrevConstraints`
/// lives in TextLatticeNode, so a C++
/// `TextLatticeNodeWithPrevConstraints<TextLatticeViterbiDecoderNodeData<>>`
/// is just a class deriving from this one.
/// </summary>
public class TextLatticeViterbiDecoderNodeData : TextLatticeNode
{
    public float BacktraceScore;
    public TextLatticeViterbiDecoderNodeData? Prev;

    public TextLatticeViterbiDecoderNodeData()
    {
    }

    // Test-only.
    public TextLatticeViterbiDecoderNodeData(ReadOnlyMemory<byte> surface, int begin = 0, int end = 0)
        : base(surface, begin, end)
    {
    }

    // Test-only.
    public TextLatticeViterbiDecoderNodeData(ReadOnlyMemory<byte> surface, int surfaceUtf8Offset, int begin, int end)
        : base(surface, surfaceUtf8Offset, begin, end)
    {
    }

    public override void Clear()
    {
        base.Clear();
        BacktraceScore = 0.0f;
        Prev = null;
    }
}
