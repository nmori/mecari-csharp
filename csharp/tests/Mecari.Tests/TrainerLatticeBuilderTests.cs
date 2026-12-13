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

// Not in C++ (trainer_lattice_builder.h is exercised by trainer_test.cc with a
// real analyzer): checks the C# work distribution and result ordering of the
// parallel builder with a trivial builder.

using System.Collections.Concurrent;
using Subako.Nlp.Mallocator;

namespace Mecari.Tests;

public class TrainerLatticeBuilderTest
{
    private sealed class FakeBuilder(object? analyzer)
        : BaseTrainerLatticeBuilder<object?, JapaneseLatticeMecari, JapaneseNodeMecari>(
            analyzer, JapaneseLatticeMecari.CreateAllocator)
    {
        public override void Build(AnnotatedSentence sentence, JapaneseLatticeMecari lattice,
                                   TextDictionary unknownTokens)
        {
            base.Build(sentence, lattice, unknownTokens);
            lattice.SetText(sentence.Tokens[0].Surface);
            unknownTokens.Entries.Add(new Token { Surface = sentence.Tokens[0].Surface });
        }
    }

    [Fact]
    public void BuilderOwnsNeverDeleteAllocator()
    {
        var builder = new FakeBuilder(null);
        Assert.Equal(MAllocatorMode.NeverDelete, builder.Allocator.Mode);
        var lattice = new JapaneseLatticeMecari();
        builder.Build(new AnnotatedSentence { Tokens = { new Token { Surface = "あ" } } }, lattice,
                      new TextDictionary());
        Assert.Same(builder.Allocator, lattice.MutableAllocator());
    }

    [Fact]
    public void ParallelBuilderVisitsEachSentenceOnceInOrder()
    {
        var corpus = new TrainingCorpus();
        for (int i = 0; i < 50; ++i)
        {
            corpus.Sentences.Add(new AnnotatedSentence { Tokens = { new Token { Surface = "s" + i } } });
        }
        var parallel = new BaseParallelTrainerLatticeBuilder<FakeBuilder, JapaneseLatticeMecari>(
            3, () => new FakeBuilder(null));
        Assert.Equal(3, parallel.Builders.Count);
        Assert.Equal(3, parallel.Allocators.Count);

        var seen = new ConcurrentDictionary<int, (string Text, int ShardId, MAllocator Allocator)>();
        var unknownTokens = new TextDictionary();
        parallel.Build(corpus, unknownTokens, (i, lattice, shardId) =>
        {
            Assert.True(seen.TryAdd(i, (lattice.Text.ToString(), shardId, lattice.MutableAllocator())));
        });

        Assert.Equal(50, seen.Count);
        for (int i = 0; i < 50; ++i)
        {
            Assert.Equal("s" + i, seen[i].Text);
            Assert.InRange(seen[i].ShardId, 0, 2);
            Assert.Same(parallel.Allocators[seen[i].ShardId], seen[i].Allocator);
            Assert.Equal("s" + i, unknownTokens.Entries[i].Surface);
        }

        // Empty corpus.
        parallel.Build(new TrainingCorpus(), unknownTokens, (_, _, _) => Assert.Fail("unexpected"));
        Assert.Equal(50, unknownTokens.Entries.Count);
    }
}
