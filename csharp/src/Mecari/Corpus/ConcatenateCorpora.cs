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


// C# port of mecari/corpus/concatenate_corpora.h/.cc.

using Mecari.Deps.Abseil;

namespace Mecari.Corpus;

public static class ConcatenateCorporaUtil
{
    /// <summary>Adds sentences from the given <paramref name="corpora"/> to <paramref name="corpus"/>.</summary>
    public static void ConcatenateCorpora(IReadOnlyList<TrainingCorpus> corpora, TrainingCorpus corpus)
    {
        int totalSize = 0;
        foreach (TrainingCorpus result in corpora) totalSize += result.Sentences.Count;
        var outSentences = corpus.Sentences;
        outSentences.Capacity = Math.Max(outSentences.Capacity, outSentences.Count + totalSize);
        foreach (TrainingCorpus result in corpora)
        {
            ProtoUtil.ExtractAndAppendElements(result.Sentences, outSentences);
        }
    }

    /// <summary>
    /// Adds sentences from the given <paramref name="corpora"/> to <paramref name="corpus"/>.
    /// If any element of <paramref name="corpora"/> contains an error (C++
    /// <c>absl::StatusOr</c>), throws that error before modifying <paramref name="corpus"/>.
    /// </summary>
    public static void ConcatenateCorpora(
        IReadOnlyList<(TrainingCorpus? Value, StatusException? Error)> corpora, TrainingCorpus corpus)
    {
        int totalSize = 0;
        foreach (var (value, error) in corpora)
        {
            if (error is not null) throw error;
            totalSize += value!.Sentences.Count;
        }
        var outSentences = corpus.Sentences;
        outSentences.Capacity = Math.Max(outSentences.Capacity, outSentences.Count + totalSize);
        foreach (var (value, _) in corpora)
        {
            ProtoUtil.ExtractAndAppendElements(value!.Sentences, outSentences);
        }
    }
}
