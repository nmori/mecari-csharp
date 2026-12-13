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

// C# port of subako_nlp/text_lattice/viterbi_decoder.h.
//
// Scorers: `TextLatticeScorer<TNode>` delegates (C++ `Scorer` /
// `ScorerRef`), or any `ITextLatticeScorer<TNode>` struct through the generic
// overloads (inlined by the JIT; use this for hot scorers).
//
// The A* agenda reproduces libc++'s `std::priority_queue` (`push_heap` =
// sift-up, `pop_heap` = Floyd sift-down + sift-up, LLVM >= 15), so the order in
// which hypotheses with equal `fx` are popped (N-best tie order) matches the
// C++ build (Mecari builds with Clang / libc++).

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Subako.Nlp.TextLattice;

// Scoring function used for Viterbi search.
// It receives two adjacent nodes and returns bigram score.
public delegate float TextLatticeScorer<in TNode>(TNode lnode, TNode rnode);

// A path constraint for `DecodeWithPathConstraint`.
public delegate bool TextLatticePathConstraint<TNode>(ReadOnlySpan<TNode> path);

// The transition function of `DecodeWithConstrainedSearch`: returns false to
// prune `lnode` (C++: returns std::nullopt), otherwise sets `newState`.
public delegate bool TextLatticeConstrainedSearchTransition<TNode, TState>(
    TNode lnode, TextLatticeViterbiPathToEnd<TNode, TState> pathToEnd, out TState newState)
    where TNode : class;

/// <summary>A bigram scorer (struct implementations are inlined).</summary>
public interface ITextLatticeScorer<in TNode>
{
    float Score(TNode lnode, TNode rnode);
}

/// <summary>Adapts a <see cref="TextLatticeScorer{TNode}"/> delegate.</summary>
public readonly struct DelegateTextLatticeScorer<TNode>(TextLatticeScorer<TNode> scorer) : ITextLatticeScorer<TNode>
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float Score(TNode lnode, TNode rnode) => scorer(lnode, rnode);
}

/// <summary>A node with a score (C++: the <c>score()</c> method used by <c>NodeScorePropertyScorer</c>).</summary>
public interface ITextLatticeScoredNode
{
    float GetScore();
}

/// <summary>
/// Constraint states must define <c>IsClosedSetEligible</c> to indicate whether
/// the state is Markovian and can be safely deduplicated in the closed set.
/// States are compared with <c>EqualityComparer&lt;TState&gt;.Default</c>
/// (implement <c>IEquatable&lt;TState&gt;</c>).
/// </summary>
public interface ITextLatticeConstraintState
{
    bool IsClosedSetEligible { get; }
}

// A link on the path to EOS used by TextLatticeViterbiPathToEnd.
public class TextLatticeViterbiPathLink<TNode, TState>
    where TNode : class
{
    public TNode Node = null!;
    public TextLatticeViterbiPathLink<TNode, TState>? Next;
    public TState ConstraintState = default!;
}

// The path from the current search frontier towards EOS.
// Enumerating traverses nodes in left-to-right (forward) text order.
public readonly struct TextLatticeViterbiPathToEnd<TNode, TState>
    where TNode : class
{
    private readonly TextLatticeViterbiPathLink<TNode, TState>? _top;

    public TextLatticeViterbiPathToEnd(TextLatticeViterbiPathLink<TNode, TState>? top = null)
    {
        _top = top;
    }

    public readonly struct PathState(TNode node, TState state)
    {
        public TNode Node { get; } = node;

        public TState State { get; } = state;
    }

    public bool IsEmpty => _top == null;

    /// <summary>The first element (C++: <c>*path_to_end.begin()</c>). Requires non-empty.</summary>
    public PathState Front => new(_top!.Node, _top.ConstraintState);

    public Enumerator GetEnumerator() => new(_top);

    public struct Enumerator
    {
        private TextLatticeViterbiPathLink<TNode, TState>? _next;
        private TextLatticeViterbiPathLink<TNode, TState>? _current;

        internal Enumerator(TextLatticeViterbiPathLink<TNode, TState>? top)
        {
            _next = top;
            _current = null;
        }

        public readonly PathState Current => new(_current!.Node, _current.ConstraintState);

        public bool MoveNext()
        {
            if (_next == null)
            {
                return false;
            }
            _current = _next;
            _next = _next.Next;
            return true;
        }
    }
}

// Test diagnostics: the C++ tests count live constraint-state objects (one per
// pooled hypothesis slot plus closed-set entries); in C# this is observed
// through the pool capacity and closed set size of the last search.
internal static class TextLatticeViterbiDecoderDiagnostics
{
    [ThreadStatic]
    internal static int LastHypothesisPoolCapacity;

    [ThreadStatic]
    internal static int LastClosedSetSize;
}

/// <summary>
/// Finds the maximum score path in a lattice using the given scoring function.
/// </summary>
public sealed class TextLatticeViterbiDecoder<TNode> : ITextLatticeDecoder<TNode>
    where TNode : TextLatticeViterbiDecoderNodeData
{
    // Upper bound on the number of hypotheses `DecodeWithConstrainedSearch`
    // allocates before giving up and returning an empty path.
    public const int MaxConstrainedSearchHypotheses = 1_000_000;

    private const int MaxAgendaSize = 100000;
    private const int MinAgendaSize = 512;

    private static long s_lastConstrainedSearchWarningTicks = long.MinValue;

    private readonly TextLatticeScorer<TNode> _scorer;

    public static float DefaultScorer(TNode lnode, TNode rnode) => 1;

    public static float NodeScorePropertyScorer<TScoredNode>(TScoredNode lnode, TScoredNode rnode)
        where TScoredNode : TNode, ITextLatticeScoredNode => rnode.GetScore();

    public TextLatticeViterbiDecoder(TextLatticeScorer<TNode>? scorer = null)
    {
        _scorer = scorer ?? DefaultScorer;
    }

    public List<TNode> Decode(ReadOnlyTextLattice<TNode> lattice) => Decode(lattice, _scorer);

    public List<List<TNode>> NBest(ReadOnlyTextLattice<TNode> lattice, int nbestSize) =>
        NBest(lattice, nbestSize, _scorer);

    public static List<TNode> Decode(ReadOnlyTextLattice<TNode> lattice, TextLatticeScorer<TNode> scorer) =>
        Decode(lattice, new DelegateTextLatticeScorer<TNode>(scorer));

    public static List<TNode> Decode<TScorer>(ReadOnlyTextLattice<TNode> lattice, TScorer scorer)
        where TScorer : ITextLatticeScorer<TNode>
    {
        // Compute partial best paths at each node, in order of their end index.
        foreach (TNode rnode in lattice.EachEndNode())
        {
            FindBestPredecessor(lattice, rnode, ref scorer);
        }
        FindBestPredecessor(lattice, lattice.EosNode, ref scorer);

        // Backtrace.
        var results = new List<TNode>();
        for (TextLatticeViterbiDecoderNodeData? node = lattice.EosNode.Prev;
             node != null && node.Prev != null; node = node.Prev)
        {
            results.Add(Unsafe.As<TNode>(node));
        }

        if (results.Count == 0 || !ReferenceEquals(results[^1].Prev, lattice.BosNode))
        {
            return [];
        }

        results.Reverse();

        return results;
    }

    public static List<List<TNode>> NBest(ReadOnlyTextLattice<TNode> lattice, int nbestSize,
                                          TextLatticeScorer<TNode> scorer) =>
        NBest(lattice, nbestSize, new DelegateTextLatticeScorer<TNode>(scorer));

    public static List<List<TNode>> NBest<TScorer>(ReadOnlyTextLattice<TNode> lattice, int nbestSize,
                                                   TScorer scorer)
        where TScorer : ITextLatticeScorer<TNode>
    {
        if (nbestSize <= 1)
        {
            return [Decode(lattice, scorer)];
        }

        HashSet<TNode> unreachableNodes = TextLatticeAlgorithms.UnreachableNodes(lattice);
        if (unreachableNodes.Contains(lattice.EosNode))
        {
            return [];
        }

        foreach (TNode rnode in lattice.EachEndNode())
        {
            if (unreachableNodes.Contains(rnode))
            {
                continue;
            }
            FindBestPredecessor(lattice, rnode, ref scorer);
        }
        FindBestPredecessor(lattice, lattice.EosNode, ref scorer);

        var pool = new HypothesisPool<NoState>();
        var agenda = new Agenda<NoState>();
        var results = new List<List<TNode>>();

        Hypothesis<NoState> eos = pool.Allocate();
        eos.Node = lattice.EosNode;
        eos.Next = null;
        eos.Fx = lattice.EosNode.BacktraceScore;
        eos.Gx = lattice.EosNode.BacktraceScore;
        agenda.Push(eos);

        TNode bos = lattice.BosNode;
        while (!agenda.IsEmpty)
        {
            Hypothesis<NoState> top = agenda.Top;
            agenda.Pop();
            TNode node = top.Node;

            // Reaches to BOS
            if (ReferenceEquals(node, bos))
            {
                var path = new List<TNode>();
                results.Add(path);
                for (TextLatticeViterbiPathLink<TNode, NoState> n = top.Next!; n.Next != null; n = n.Next)
                {
                    path.Add(n.Node);
                }
                pool.Release(top);
                if (results.Count == nbestSize)
                {
                    break;
                }
                continue;
            }

            // Expands new node ending at node.Begin
            foreach (TNode lnode in lattice.EndNodes(node.Begin))
            {
                if (!lattice.IsNodeAllowed(lnode) || !lattice.HasEdge(lnode, node) ||
                    unreachableNodes.Contains(lnode))
                {
                    continue;
                }
                Hypothesis<NoState> hyp = pool.Allocate();
                hyp.Node = lnode;
                hyp.Gx = scorer.Score(lnode, node) + top.Gx;  // just adds node score.
                hyp.Fx = lnode.BacktraceScore + hyp.Gx;  // BacktraceScore is h(node).
                hyp.Next = top;
                ++top.RefCount;
                agenda.Push(hyp);
            }

            pool.Release(top);

            // When the input is too long or contains duplicated phrases,
            // `agenda` will get extremely big. Here we avoid this case by
            // dynamically shrinking the agenda.
            if (agenda.Count >= MaxAgendaSize)
            {
                Console.Error.WriteLine("WARNING: Too big agenda. shrinking");
                // Keeps the top `MinAgendaSize` hypothesis.
                var newAgenda = new Agenda<NoState>();
                int size = Math.Min(MinAgendaSize, nbestSize * 10);
                for (int i = 0; i < size && !agenda.IsEmpty; ++i)
                {
                    newAgenda.Push(agenda.Top);
                    agenda.Pop();
                }
                while (!agenda.IsEmpty)
                {
                    pool.Release(agenda.Top);
                    agenda.Pop();
                }
                agenda = newAgenda;
            }
        }

        return results;
    }

    // A constrained A* search that prunes hypotheses incrementally.
    //
    // `TState` represents the constraint state threaded through the search.
    // The search expands nodes right-to-left (from EOS toward BOS), so
    // `transition` is called with each new left-side node as it is added to a
    // partial hypothesis.
    //
    // `transition(lnode, pathToEnd, out newState)` returns true and the updated
    // constraint state if `lnode` is compatible with the current search path,
    // or false to prune that branch entirely. `pathToEnd` is a
    // `TextLatticeViterbiPathToEnd` yielding the suffix path from the search
    // frontier toward EOS in left-to-right text order; the current constraint
    // state can be inspected via `pathToEnd.Front.State`.
    // `isSatisfied(state)` is called when BOS is reached to confirm the
    // constraint is fully met.
    //
    // Unlike `DecodeWithPathConstraint`, this performs a single A* pass with no
    // `maxTries` limit: invalid hypotheses are pruned at expansion time rather
    // than at path-completion time.
    public static List<TNode> DecodeWithConstrainedSearch<TState>(
        ReadOnlyTextLattice<TNode> lattice, TextLatticeScorer<TNode> scorer, TState initialState,
        TextLatticeConstrainedSearchTransition<TNode, TState> transition, Func<TState, bool> isSatisfied)
        where TState : ITextLatticeConstraintState =>
        DecodeWithConstrainedSearch(lattice, new DelegateTextLatticeScorer<TNode>(scorer), initialState,
                                    transition, isSatisfied);

    public static List<TNode> DecodeWithConstrainedSearch<TState, TScorer>(
        ReadOnlyTextLattice<TNode> lattice, TScorer scorer, TState initialState,
        TextLatticeConstrainedSearchTransition<TNode, TState> transition, Func<TState, bool> isSatisfied)
        where TState : ITextLatticeConstraintState
        where TScorer : ITextLatticeScorer<TNode>
    {
        TextLatticeViterbiDecoderDiagnostics.LastHypothesisPoolCapacity = 0;
        TextLatticeViterbiDecoderDiagnostics.LastClosedSetSize = 0;

        HashSet<TNode> unreachableNodes = TextLatticeAlgorithms.UnreachableNodes(lattice);
        if (unreachableNodes.Contains(lattice.EosNode))
        {
            return [];
        }

        foreach (TNode rnode in lattice.EachEndNode())
        {
            if (unreachableNodes.Contains(rnode))
            {
                continue;
            }
            FindBestPredecessor(lattice, rnode, ref scorer);
        }
        FindBestPredecessor(lattice, lattice.EosNode, ref scorer);

        var pool = new HypothesisPool<TState>();
        var agenda = new Agenda<TState>();
        int numAllocated = 0;
        // Expand each (node, state) pair at most once. For Markovian constraint
        // states, how a hypothesis can be extended toward BOS depends only on its
        // node and state, and hypotheses on the same node share h(x), so the first
        // one popped has the best g(x) and later ones cannot lead to a better path.
        var closed = new HashSet<(TNode, TState)>(ClosedSetComparer<TState>.Instance);
        try
        {
            Hypothesis<TState> eos = pool.Allocate();
            ++numAllocated;
            eos.Node = lattice.EosNode;
            eos.Fx = lattice.EosNode.BacktraceScore;
            eos.Gx = lattice.EosNode.BacktraceScore;
            eos.ConstraintState = initialState;
            agenda.Push(eos);

            TNode bos = lattice.BosNode;
            while (!agenda.IsEmpty)
            {
                Hypothesis<TState> top = agenda.Top;
                agenda.Pop();
                TNode node = top.Node;

                if (top.ConstraintState.IsClosedSetEligible)
                {
                    if (!closed.Add((node, top.ConstraintState)))
                    {
                        pool.Release(top);
                        continue;
                    }
                }

                if (ReferenceEquals(node, bos))
                {
                    if (isSatisfied(top.ConstraintState))
                    {
                        var path = new List<TNode>();
                        for (TextLatticeViterbiPathLink<TNode, TState> n = top.Next!; n.Next != null; n = n.Next)
                        {
                            path.Add(n.Node);
                        }
                        return path;
                    }
                    pool.Release(top);
                    continue;
                }

                foreach (TNode lnode in lattice.EndNodes(node.Begin))
                {
                    if (!lattice.IsNodeAllowed(lnode) || !lattice.HasEdge(lnode, node) ||
                        unreachableNodes.Contains(lnode))
                    {
                        continue;
                    }
                    // Without this cap an unsatisfiable constraint can enumerate an
                    // exponential number of paths.
                    if (numAllocated >= MaxConstrainedSearchHypotheses)
                    {
                        WarnConstrainedSearchExceeded();
                        pool.Release(top);
                        return [];
                    }
                    if (!transition(lnode, new TextLatticeViterbiPathToEnd<TNode, TState>(top), out TState newState))
                    {
                        continue;
                    }
                    if (newState.IsClosedSetEligible && closed.Contains((lnode, newState)))
                    {
                        continue;
                    }
                    ++numAllocated;
                    Hypothesis<TState> hyp = pool.Allocate();
                    hyp.Node = lnode;
                    hyp.Gx = scorer.Score(lnode, node) + top.Gx;
                    hyp.Fx = lnode.BacktraceScore + hyp.Gx;
                    hyp.Next = top;
                    ++top.RefCount;
                    hyp.ConstraintState = newState;
                    agenda.Push(hyp);
                }

                pool.Release(top);

                if (agenda.Count >= MaxAgendaSize)
                {
                    // Keep the best hypotheses and release the rest.
                    var newAgenda = new Agenda<TState>();
                    for (int i = 0; i < MinAgendaSize && !agenda.IsEmpty; ++i)
                    {
                        newAgenda.Push(agenda.Top);
                        agenda.Pop();
                    }
                    while (!agenda.IsEmpty)
                    {
                        pool.Release(agenda.Top);
                        agenda.Pop();
                    }
                    agenda = newAgenda;
                }
            }

            return [];
        }
        finally
        {
            TextLatticeViterbiDecoderDiagnostics.LastClosedSetSize = closed.Count;
        }
    }

    public static List<TNode> DecodeWithPathConstraint(
        ReadOnlyTextLattice<TNode> lattice, TextLatticeScorer<TNode> scorer,
        TextLatticePathConstraint<TNode> pathConstraint, int maxTries) =>
        DecodeWithPathConstraint(lattice, new DelegateTextLatticeScorer<TNode>(scorer), pathConstraint, maxTries);

    public static List<TNode> DecodeWithPathConstraint<TScorer>(
        ReadOnlyTextLattice<TNode> lattice, TScorer scorer,
        TextLatticePathConstraint<TNode> pathConstraint, int maxTries)
        where TScorer : ITextLatticeScorer<TNode>
    {
        if (maxTries == 0)
        {
            return [];
        }

        HashSet<TNode> unreachableNodes = TextLatticeAlgorithms.UnreachableNodes(lattice);
        if (unreachableNodes.Contains(lattice.EosNode))
        {
            return [];
        }

        foreach (TNode rnode in lattice.EachEndNode())
        {
            if (unreachableNodes.Contains(rnode))
            {
                continue;
            }
            FindBestPredecessor(lattice, rnode, ref scorer);
        }
        FindBestPredecessor(lattice, lattice.EosNode, ref scorer);

        // Uses A* search to enumerate N-bests, and stop when the path constraint
        // is satisfied.
        //
        // Given a lattice, enumerates hypotheses (paths) from EOS.
        // At each partial path x, compute f(x) as follows
        //   f(x) = g(x) + h(x).
        // g(x): the sum of scores from  EOS to the left-most node in x.
        // h(x): a heuristic that estimates the largest score from x to BOS.
        // f(x): the priority to pop a new hypothesis from the priority queue.
        //
        // As left-to-right Viterbi search can tell the *exact* value of h(x),
        // we can obtain the exact n-best results with A*.
        var pool = new HypothesisPool<NoState>();
        var agenda = new Agenda<NoState>();

        Hypothesis<NoState> eos = pool.Allocate();
        eos.Node = lattice.EosNode;
        eos.Next = null;
        eos.Fx = lattice.EosNode.BacktraceScore;
        eos.Gx = lattice.EosNode.BacktraceScore;
        agenda.Push(eos);

        TNode bos = lattice.BosNode;
        int tries = 0;
        while (!agenda.IsEmpty)
        {
            Hypothesis<NoState> top = agenda.Top;
            agenda.Pop();
            TNode node = top.Node;

            if (ReferenceEquals(node, bos))
            {
                var path = new List<TNode>();
                for (TextLatticeViterbiPathLink<TNode, NoState> n = top.Next!; n.Next != null; n = n.Next)
                {
                    path.Add(n.Node);
                }
                if (pathConstraint(CollectionsMarshal.AsSpan(path)))
                {
                    return path;
                }
                pool.Release(top);
                ++tries;
                if (tries >= maxTries)
                {
                    break;
                }
                continue;
            }

            foreach (TNode lnode in lattice.EndNodes(node.Begin))
            {
                if (!lattice.IsNodeAllowed(lnode) || !lattice.HasEdge(lnode, node) ||
                    unreachableNodes.Contains(lnode))
                {
                    continue;
                }
                Hypothesis<NoState> hyp = pool.Allocate();
                hyp.Node = lnode;
                hyp.Gx = scorer.Score(lnode, node) + top.Gx;
                hyp.Fx = lnode.BacktraceScore + hyp.Gx;
                hyp.Next = top;
                ++top.RefCount;
                agenda.Push(hyp);
            }

            pool.Release(top);

            if (agenda.Count >= MaxAgendaSize)
            {
                var newAgenda = new Agenda<NoState>();
                const int size = MinAgendaSize;
                for (int i = 0; i < size && !agenda.IsEmpty; ++i)
                {
                    newAgenda.Push(agenda.Top);
                    agenda.Pop();
                }
                while (!agenda.IsEmpty)
                {
                    pool.Release(agenda.Top);
                    agenda.Pop();
                }
                agenda = newAgenda;
            }
        }

        return [];
    }

    private static void FindBestPredecessor<TScorer>(ReadOnlyTextLattice<TNode> lattice, TNode rnode,
                                                     ref TScorer scorer)
        where TScorer : ITextLatticeScorer<TNode>
    {
        rnode.Prev = null;
        if (!lattice.IsNodeAllowed(rnode))
        {
            return;
        }

        // Find the best predecessor for this node.
        float bestScore = 0.0f;
        TNode? bestNode = null;
        TNode bos = lattice.BosNode;
        foreach (TNode lnode in lattice.PrevNodes(rnode))
        {
            bool isReachable = lnode.Prev != null || ReferenceEquals(lnode, bos);
            if (!lattice.IsNodeAllowed(lnode) || !isReachable)
            {
                continue;
            }

            float score = lnode.BacktraceScore + scorer.Score(lnode, rnode);
            if (bestNode == null || score > bestScore)
            {
                bestScore = score;
                bestNode = lnode;
            }
        }

        // If no valid predecessor was found, this node is unreachable. We
        // signal this by leaving the prev pointer null.
        if (bestNode != null)
        {
            rnode.Prev = bestNode;
            rnode.BacktraceScore = bestScore;
        }
    }

    private static void WarnConstrainedSearchExceeded()
    {
        // LOG_EVERY_N_SEC(WARNING, 10)
        long now = Environment.TickCount64;
        long last = Interlocked.Read(ref s_lastConstrainedSearchWarningTicks);
        if (last != long.MinValue && now - last < 10_000)
        {
            return;
        }
        if (Interlocked.CompareExchange(ref s_lastConstrainedSearchWarningTicks, now, last) == last)
        {
            Console.Error.WriteLine(
                $"WARNING: Constrained search exceeded {MaxConstrainedSearchHypotheses} hypotheses; giving up.");
        }
    }

    private readonly struct NoState : ITextLatticeConstraintState
    {
        public bool IsClosedSetEligible => false;
    }

    // Hypotheses form paths linked towards EOS. Hypotheses use
    // intrusive reference counting and a recycled pool allocator:
    // - Each hypothesis in the agenda holds 1 ref_count.
    // - Each hypothesis pointing via `Next` holds 1 ref_count on `Next`.
    // - When a hypothesis is popped and yields no surviving expansions (dead-end
    //   or failed terminal check), its ref_count drops to 0 and cascades along
    //   the path, immediately recycling dead hypotheses to the pool freelist.
    private sealed class Hypothesis<TState> : TextLatticeViterbiPathLink<TNode, TState>
    {
        public uint RefCount;
        public float Fx;
        public float Gx;
    }

    private sealed class HypothesisPool<TState>
    {
        private const int ChunkSize = 1024;

        private readonly List<Hypothesis<TState>[]> _chunks = [];
        private int _currentChunkUsed = ChunkSize;
        private readonly List<Hypothesis<TState>> _freelist = [];

        public Hypothesis<TState> Allocate()
        {
            if (_freelist.Count != 0)
            {
                Hypothesis<TState> h = _freelist[^1];
                _freelist.RemoveAt(_freelist.Count - 1);
                h.RefCount = 1;
                h.Next = null;
                return h;
            }
            if (_currentChunkUsed == ChunkSize)
            {
                var chunk = new Hypothesis<TState>[ChunkSize];
                for (int i = 0; i < ChunkSize; ++i)
                {
                    chunk[i] = new Hypothesis<TState>();
                }
                _chunks.Add(chunk);
                _currentChunkUsed = 0;
                TextLatticeViterbiDecoderDiagnostics.LastHypothesisPoolCapacity = _chunks.Count * ChunkSize;
            }
            Hypothesis<TState> result = _chunks[^1][_currentChunkUsed++];
            result.RefCount = 1;
            result.Next = null;
            return result;
        }

        public void Release(Hypothesis<TState>? h)
        {
            while (h != null && --h.RefCount == 0)
            {
                var next = Unsafe.As<Hypothesis<TState>?>(h.Next);
                h.ConstraintState = default!;
                h.Next = null;
                _freelist.Add(h);
                h = next;
            }
        }
    }

    // std::priority_queue<Hypothesis*, std::vector<Hypothesis*>, HypothesisCompare>
    // with libc++'s heap algorithms. HypothesisCompare: h1.Fx < h2.Fx.
    private sealed class Agenda<TState>
    {
        private Hypothesis<TState>[] _heap = new Hypothesis<TState>[16];
        private int _count;

        public int Count => _count;

        public bool IsEmpty => _count == 0;

        public Hypothesis<TState> Top => _heap[0];

        public void Push(Hypothesis<TState> h)
        {
            if (_count == _heap.Length)
            {
                Array.Resize(ref _heap, _heap.Length * 2);
            }
            _heap[_count++] = h;
            SiftUp(_count);
        }

        public void Pop()
        {
            Debug.Assert(_count > 0);
            PopHeap(_count);
            --_count;
            _heap[_count] = null!;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool Less(Hypothesis<TState> h1, Hypothesis<TState> h2) => h1.Fx < h2.Fx;

        // libc++ std::__sift_up(first, first + len, comp, len): sifts up the
        // element at index `len - 1`.
        private void SiftUp(int len)
        {
            Hypothesis<TState>[] heap = _heap;
            if (len > 1)
            {
                int last = len - 1;
                len = (len - 2) / 2;
                int ptr = len;
                if (Less(heap[ptr], heap[last]))
                {
                    Hypothesis<TState> t = heap[last];
                    do
                    {
                        heap[last] = heap[ptr];
                        last = ptr;
                        if (len == 0)
                        {
                            break;
                        }
                        len = (len - 1) / 2;
                        ptr = len;
                    } while (Less(heap[ptr], t));
                    heap[last] = t;
                }
            }
        }

        // libc++ std::__floyd_sift_down: moves the hole at the root down to a
        // leaf, always following the larger child (the left one on ties).
        private int FloydSiftDown(int len)
        {
            Debug.Assert(len >= 2);
            Hypothesis<TState>[] heap = _heap;
            int hole = 0;
            int child = 0;
            while (true)
            {
                child = 2 * child + 1;
                if (child + 1 < len && Less(heap[child], heap[child + 1]))
                {
                    // right-child exists and is greater than left-child
                    ++child;
                }
                // swap hole with its largest child
                heap[hole] = heap[child];
                hole = child;
                // if hole is now a leaf, we're done
                if (child > (len - 2) / 2)
                {
                    return hole;
                }
            }
        }

        // libc++ std::__pop_heap: moves the top to index `len - 1`.
        private void PopHeap(int len)
        {
            Hypothesis<TState>[] heap = _heap;
            if (len > 1)
            {
                Hypothesis<TState> top = heap[0];
                int hole = FloydSiftDown(len);
                int last = len - 1;
                if (hole == last)
                {
                    heap[hole] = top;
                }
                else
                {
                    heap[hole] = heap[last];
                    ++hole;
                    heap[last] = top;
                    SiftUp(hole);
                }
            }
        }
    }

    private sealed class ClosedSetComparer<TState> : IEqualityComparer<(TNode Node, TState State)>
    {
        public static readonly ClosedSetComparer<TState> Instance = new();

        public bool Equals((TNode Node, TState State) x, (TNode Node, TState State) y) =>
            ReferenceEquals(x.Node, y.Node) && EqualityComparer<TState>.Default.Equals(x.State, y.State);

        public int GetHashCode((TNode Node, TState State) obj) =>
            HashCode.Combine(RuntimeHelpers.GetHashCode(obj.Node),
                             obj.State is null ? 0 : EqualityComparer<TState>.Default.GetHashCode(obj.State));
    }
}
