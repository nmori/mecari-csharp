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

// C# port of mecari/testing/path_constraint_testing.h.

using Subako.Nlp.TextLattice;

namespace Mecari.Tests.Testing;

public static class PathConstraintTesting
{
    // Simulates right-to-left A* search on a given path to verify if it matches
    // the SentencePathConstraint. Used in unit tests.
    public static bool MatchesPathConstraint<TNode, TSubNode>(IReadOnlyList<TNode> path,
                                                              SentencePathConstraint constraint)
        where TNode : BaseJapaneseNode<TSubNode>
        where TSubNode : struct, IJapaneseSubNode
    {
        var state = new PathConstraintSearchState(constraint.TokensInfo.Count, 0);
        var transition = new PathConstraintTransition<TNode, TSubNode>(constraint);

        var top = new TextLatticeViterbiPathLink<TNode, PathConstraintSearchState>
        {
            Node = null!,
            Next = null,
            ConstraintState = state,
        };

        for (int i = path.Count - 1; i >= 0; --i)
        {
            if (!transition.Transition(
                    path[i], new TextLatticeViterbiPathToEnd<TNode, PathConstraintSearchState>(top),
                    out PathConstraintSearchState nextState))
            {
                return false;
            }
            state = nextState;
            top = new TextLatticeViterbiPathLink<TNode, PathConstraintSearchState>
            {
                Node = path[i],
                Next = top,
                ConstraintState = state,
            };
        }
        return PathConstraint.IsPathConstraintSatisfied(state);
    }
}
