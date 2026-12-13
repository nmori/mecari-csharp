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

// C# port of mecari/trainer_lattice_builder.h.
//
// C++ templates on `AnalyzerT` / `LatticeBuilderT`:
// * `BaseTrainerLatticeBuilder<TAnalyzer, TLattice, TNode>` (C++
//   `BaseTrainerLatticeBuilder<AnalyzerT>`; `TLattice` = C++
//   `AnalyzerT::lattice_type`). The analyzer is only stored, so `TAnalyzer` is
//   unconstrained. The lattice allocator (C++ `LatticeT::allocator_type`
//   constructed with `NEVER_DELETE`) is created by the factory passed to the
//   constructor, e.g. `JapaneseLatticeMecari.CreateAllocator` (called with
//   `MAllocatorMode.NeverDelete`). Derived builders override `Build` and call
//   `base.Build` first (C++ hides `Build` in the derived class).
// * `BaseParallelTrainerLatticeBuilder<TBuilder, TLattice>` (C++
//   `BaseParallelTrainerLatticeBuilder<LatticeBuilderT>`): the builders are
//   created by a factory (C++ forwards the constructor arguments). The C++
//   fiber channel + bundle is a shared work counter + one long-running task per
//   worker; sentences are handed out in index order, as from the C++ channel.

using System.Runtime.ExceptionServices;
using Subako.Nlp.Mallocator;
using Subako.Nlp.TextLattice;

namespace Mecari;

/// <summary>
/// What <see cref="BaseParallelTrainerLatticeBuilder{TBuilder, TLattice}"/>
/// needs from a lattice builder (the C++ template's implicit interface).
/// </summary>
public interface ITrainerLatticeBuilder<in TLattice>
{
    /// <summary>Builds a lattice. Throws <see cref="Mecari.Deps.Abseil.StatusException"/> on error.</summary>
    void Build(AnnotatedSentence sentence, TLattice lattice, TextDictionary unknownTokens);

    /// <summary>The allocator owned by this builder (C++ <c>allocator()</c>).</summary>
    MAllocator Allocator { get; }
}

// Builds lattices. Owns the allocator.
public class BaseTrainerLatticeBuilder<TAnalyzer, TLattice, TNode> : ITrainerLatticeBuilder<TLattice>
    where TLattice : TextLattice<TNode>
    where TNode : TextLatticeNode
{
    private readonly MAllocator _allocator;
    private readonly TAnalyzer _analyzer;

    // `createAllocator` is the lattice's allocator factory (C++
    // `AllocatorT(NEVER_DELETE)`), e.g. `JapaneseLatticeMecari.CreateAllocator`.
    public BaseTrainerLatticeBuilder(TAnalyzer analyzer, Func<MAllocatorMode, MAllocator> createAllocator)
    {
        _allocator = createAllocator(MAllocatorMode.NeverDelete);
        _analyzer = analyzer;
    }

    // Builds a lattice. The builder must outlive the lattice.
    //
    // `unknownTokens` stores the UNK tokens that are added to the lattice to
    // keep lattice consistent.
    public virtual void Build(AnnotatedSentence sentence, TLattice lattice, TextDictionary unknownTokens)
    {
        lattice.SetAllocator(_allocator);
    }

    public MAllocator Allocator => _allocator;

    protected TAnalyzer Analyzer => _analyzer;
}

// Builds lattices in parallel.
// Each builder owns its allocator.
public sealed class BaseParallelTrainerLatticeBuilder<TBuilder, TLattice>
    where TBuilder : ITrainerLatticeBuilder<TLattice>
    where TLattice : new()
{
    private readonly List<TBuilder> _builders;
    private readonly List<MAllocator> _allocators;

    // Creates `numThreads` builders with `createBuilder` (C++ constructs each
    // builder from `(analyzer, args...)`).
    public BaseParallelTrainerLatticeBuilder(int numThreads, Func<TBuilder> createBuilder)
    {
        _builders = new List<TBuilder>(numThreads);
        _allocators = new List<MAllocator>(numThreads);
        for (int i = 0; i < numThreads; ++i)
        {
            TBuilder builder = createBuilder();
            _builders.Add(builder);
            _allocators.Add(builder.Allocator);
        }
    }

    // Constructs and populates lattices in parallel.
    // The builder must outlive the lattices.
    //
    // `func(i, lattice, shardId)` receives the lattice of sentence `i` built by
    // the builder `shardId`; it is called concurrently from the workers. The
    // unknown tokens of all lattices are appended to `unknownTokens` in
    // sentence order. An exception thrown by a builder or `func` (C++
    // `CHECK_OK` failure) is rethrown after all workers stopped.
    public void Build(TrainingCorpus corpus, TextDictionary unknownTokens, Action<int, TLattice, int> func)
    {
        int totalSize = corpus.Sentences.Count;
        var latticesUnknownTokens = new TextDictionary[totalSize];
        for (int i = 0; i < totalSize; ++i) latticesUnknownTokens[i] = new TextDictionary();
        if (totalSize == 0) return;
        {
            int numWorkers = Math.Min(_builders.Count, totalSize);
            int next = -1;
            var tasks = new Task[numWorkers];
            for (int workerI = 0; workerI < numWorkers; ++workerI)
            {
                int shardId = workerI;
                tasks[workerI] = Task.Factory.StartNew(() =>
                {
                    int i;
                    while ((i = Interlocked.Increment(ref next)) < totalSize)
                    {
                        var lattice = new TLattice();
                        _builders[shardId].Build(corpus.Sentences[i], lattice, latticesUnknownTokens[i]);
                        func(i, lattice, shardId);
                    }
                }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            }
            try
            {
                Task.WaitAll(tasks);
            }
            catch (AggregateException e)
            {
                ExceptionDispatchInfo.Capture(e.Flatten().InnerExceptions[0]).Throw();
            }
        }

        foreach (TextDictionary latticeUnknownTokens in latticesUnknownTokens)
        {
            unknownTokens.Entries.AddRange(latticeUnknownTokens.Entries);
        }
    }

    public IReadOnlyList<TBuilder> Builders => _builders;

    public IReadOnlyList<MAllocator> Allocators => _allocators;
}
