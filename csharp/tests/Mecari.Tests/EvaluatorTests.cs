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

// C# port of mecari/evaluator_test.cc.

using Subako.Nlp.Testing;
using SubakoNlp.Evaluation;
using static Mecari.Tests.Testing.ParseTextProto;

namespace Mecari.Tests;

public class EvaluatorTest
{
    private static AnnotatedSentence MakeSentence(string[] surface)
    {
        var s = new AnnotatedSentence();
        foreach (string w in surface)
        {
            var token = new Token { Surface = w };
            token.PronParts.Add(new Token.Types.PronPart { Pron = w });
            s.Tokens.Add(token);
        }
        return s;
    }

    private static AnnotatedSentence MakeSentence(string[] surface, string[] pron)
    {
        Assert.Equal(surface.Length, pron.Length);
        var s = new AnnotatedSentence();
        for (int i = 0; i < surface.Length; ++i)
        {
            var token = new Token { Surface = surface[i] };
            token.PronParts.Add(new Token.Types.PronPart { Pron = pron[i] });
            s.Tokens.Add(token);
        }
        return s;
    }

    [Fact]
    public void BasicTest()
    {
        {
            var cmatrix =
                Evaluator.Evaluate(MakeSentence(["a", "b", "c"]), MakeSentence(["a", "b", "c"]));
            Assert.Equal(1, cmatrix.Exact);
            Assert.Equal(3, cmatrix.TruePositive);
            Assert.Equal(0, cmatrix.FalsePositive);
            Assert.Equal(0, cmatrix.FalseNegative);
            Assert.Equal(0, cmatrix.TrueNegative);
        }

        {
            var cmatrix =
                Evaluator.Evaluate(MakeSentence(["a", "b", "c"]), MakeSentence(["a", "bc"]));
            Assert.Equal(0, cmatrix.Exact);
            Assert.Equal(1, cmatrix.TruePositive);
            Assert.Equal(2 - 1, cmatrix.FalsePositive);
            Assert.Equal(3 - 1, cmatrix.FalseNegative);
            Assert.Equal(0, cmatrix.TrueNegative);
        }

        {
            var cmatrix =
                Evaluator.Evaluate(MakeSentence(["a", "bc"]), MakeSentence(["a", "b", "c"]));
            Assert.Equal(0, cmatrix.Exact);
            Assert.Equal(1, cmatrix.TruePositive);
            Assert.Equal(3 - 1, cmatrix.FalsePositive);
            Assert.Equal(2 - 1, cmatrix.FalseNegative);
            Assert.Equal(0, cmatrix.TrueNegative);
        }

        {
            var cmatrix =
                Evaluator.Evaluate(MakeSentence(["abc"]), MakeSentence(["a", "b", "c"]));
            Assert.Equal(0, cmatrix.Exact);
            Assert.Equal(0, cmatrix.TruePositive);
            Assert.Equal(3, cmatrix.FalsePositive);
            Assert.Equal(1, cmatrix.FalseNegative);
            Assert.Equal(0, cmatrix.TrueNegative);
        }

        {
            var cmatrix =
                Evaluator.Evaluate(MakeSentence(["a", "b", "c"]), MakeSentence(["abc"]));
            Assert.Equal(0, cmatrix.Exact);
            Assert.Equal(0, cmatrix.TruePositive);
            Assert.Equal(1, cmatrix.FalsePositive);
            Assert.Equal(3, cmatrix.FalseNegative);
            Assert.Equal(0, cmatrix.TrueNegative);
        }
    }

    [Fact]
    public void EvaluateAllTest()
    {
        static AnnotatedSentence SetAccent(AnnotatedSentence input, bool beginGroup, int type)
        {
            var s = input.Clone();
            var token = s.Tokens[0];
            token.PronParts[0].Accent ??= new Token.Types.PronPart.Types.Accent();
            token.PronParts[0].Accent.BeginGroup = beginGroup;
            token.PronParts[0].Accent.Type = (uint)type;
            return s;
        }

        var o = MakeSentence(["a"]);
        var p = MakeSentence(["a"]);

        {
            var cmatrix = Evaluator.Evaluate(o, p, EvaluationType.SegmentationPronAccent);
            Assert.Equal(0, cmatrix.Exact);  // No accent label in oracle.
            }

        {
            var cmatrix =
                Evaluator.Evaluate(SetAccent(o, true, 0), p, EvaluationType.SegmentationPronAccent);
            Assert.Equal(1, cmatrix.Exact);
        }

        {
            var cmatrix =
                Evaluator.Evaluate(o, SetAccent(p, true, 0), EvaluationType.SegmentationPronAccent);
            Assert.Equal(0, cmatrix.Exact);  // No accent label in oracle.
            }

        {
            var cmatrix =
                Evaluator.Evaluate(SetAccent(o, true, 2), p, EvaluationType.SegmentationPronAccent);
            Assert.Equal(1, cmatrix.Exact);
        }

        {
            var cmatrix =
                Evaluator.Evaluate(SetAccent(o, true, 2), SetAccent(p, true, 2),
                EvaluationType.SegmentationPronAccent);
            Assert.Equal(1, cmatrix.Exact);
        }

        {
            var cmatrix =
                Evaluator.Evaluate(SetAccent(o, true, 1), SetAccent(p, true, 2),
                EvaluationType.SegmentationPronAccent);
            Assert.Equal(0, cmatrix.Exact);
        }

        {
            var cmatrix =
                Evaluator.Evaluate(SetAccent(o, false, 2), SetAccent(p, true, 2),
                EvaluationType.SegmentationPronAccent);
            Assert.Equal(0, cmatrix.Exact);
        }

        {
            var cmatrix =
                Evaluator.Evaluate(SetAccent(o, false, 2), SetAccent(p, false, 2),
                EvaluationType.SegmentationPronAccent);
            Assert.Equal(1, cmatrix.Exact);
        }
    }

    [Fact]
    public void CompTest()
    {
        {
            var cmatrix = Evaluator.Evaluate(MakeSentence(["a"], ["test1"]),
                MakeSentence(["a"], ["test2"]), EvaluationType.Segmentation);
            Assert.Equal(1, cmatrix.Exact);
            Assert.Equal(1, cmatrix.TruePositive);
        }

        // Empty pron is ignored.
        {
            var cmatrix = Evaluator.Evaluate(MakeSentence(["a"], [""]),
                MakeSentence(["a"], ["test2"]), EvaluationType.Segmentation);
            Assert.Equal(1, cmatrix.Exact);
            Assert.Equal(1, cmatrix.TruePositive);
        }

        {
            var cmatrix = Evaluator.Evaluate(MakeSentence(["a"], ["test1"]),
                MakeSentence(["a"], [""]), EvaluationType.Segmentation);
            Assert.Equal(1, cmatrix.Exact);
            Assert.Equal(1, cmatrix.TruePositive);
        }

        // "*" pron is wildcard.
        {
            var cmatrix = Evaluator.Evaluate(MakeSentence(["a"], ["*"]),
                MakeSentence(["a"], ["test2"]), EvaluationType.Segmentation);
            Assert.Equal(1, cmatrix.Exact);
            Assert.Equal(1, cmatrix.TruePositive);
        }

        {
            var cmatrix = Evaluator.Evaluate(MakeSentence(["a"], ["test1"]),
                MakeSentence(["a"], ["*"]), EvaluationType.Segmentation);
            Assert.Equal(1, cmatrix.Exact);
            Assert.Equal(1, cmatrix.TruePositive);
        }

        {
            var cmatrix =
                Evaluator.Evaluate(MakeSentence(["a"], ["test1"]), MakeSentence(["a"], ["test2"]),
                EvaluationType.SegmentationPron);
            Assert.Equal(0, cmatrix.Exact);
            Assert.Equal(0, cmatrix.TruePositive);
        }
    }

    [Fact]
    public void EvaluatePronTest()
    {
        {
            var cmatrix =
                Evaluator.Evaluate(MakeSentence(["abc"]), MakeSentence(["abcd"]), EvaluationType.Pron1Gram);
            Assert.Equal(0, cmatrix.Exact);
            Assert.Equal(3, cmatrix.TruePositive);
            Assert.Equal(1, cmatrix.FalsePositive);
            Assert.Equal(0, cmatrix.FalseNegative);
            Assert.Equal(0, cmatrix.TrueNegative);
        }

        {
            var cmatrix =
                Evaluator.Evaluate(MakeSentence(["abc"]), MakeSentence(["abcd"]), EvaluationType.Pron2Gram);
            Assert.Equal(0, cmatrix.Exact);
            Assert.Equal(2, cmatrix.TruePositive);
            Assert.Equal(1, cmatrix.FalsePositive);
            Assert.Equal(0, cmatrix.FalseNegative);
            Assert.Equal(0, cmatrix.TrueNegative);
        }

        {
            var cmatrix =
                Evaluator.Evaluate(MakeSentence(["abc"]), MakeSentence(["abcd"]), EvaluationType.Pron3Gram);
            Assert.Equal(0, cmatrix.Exact);
            Assert.Equal(1, cmatrix.TruePositive);
            Assert.Equal(1, cmatrix.FalsePositive);
            Assert.Equal(0, cmatrix.FalseNegative);
            Assert.Equal(0, cmatrix.TrueNegative);
        }

        {
            var cmatrix =
                Evaluator.Evaluate(MakeSentence(["abc"]), MakeSentence(["abcd"]), EvaluationType.Pron4Gram);
            Assert.Equal(0, cmatrix.Exact);
            Assert.Equal(0, cmatrix.TruePositive);
            Assert.Equal(1, cmatrix.FalsePositive);
            Assert.Equal(0, cmatrix.FalseNegative);
            Assert.Equal(0, cmatrix.TrueNegative);
        }

        {
            var cmatrix =
                Evaluator.Evaluate(MakeSentence(["abcde"]), MakeSentence(["ace"]), EvaluationType.Pron1Gram);
            Assert.Equal(0, cmatrix.Exact);
            Assert.Equal(3, cmatrix.TruePositive);
            Assert.Equal(0, cmatrix.FalsePositive);
            Assert.Equal(2, cmatrix.FalseNegative);
            Assert.Equal(0, cmatrix.TrueNegative);
        }

        {
            var cmatrix =
                Evaluator.Evaluate(MakeSentence(["abcde"]), MakeSentence(["ace"]), EvaluationType.Pron2Gram);
            Assert.Equal(0, cmatrix.Exact);
            Assert.Equal(0, cmatrix.TruePositive);
            Assert.Equal(2, cmatrix.FalsePositive);
            Assert.Equal(4, cmatrix.FalseNegative);
            Assert.Equal(0, cmatrix.TrueNegative);
        }
    }

    [Fact]
    public void ConfusionMatrixTest()
    {
        var m = new ConfusionMatrix();
        m.Exact = 1;
        m.TruePositive = 2;
        m.FalseNegative = 3;
        m.FalsePositive = 4;
        m.TrueNegative = 5;

        m = new ConfusionMatrix();  // C# protobuf messages have no Clear().

        Assert.Equal(0, m.Exact);
        Assert.Equal(0, m.TruePositive);
        Assert.Equal(0, m.FalseNegative);
        Assert.Equal(0, m.FalsePositive);
        Assert.Equal(0, m.TrueNegative);
    }

    [Fact]
    public void PartialLiteralToken_SameSegmentation()
    {
        var oracle = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens { surface: "A" token_type: LITERAL }
            tokens {
            surface: "B"
            pron_parts { pron: "びー" }
            }
            """);
        var predicted = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens {
            surface: "A"
            pron_parts { pron: "えー" }
            }
            tokens {
            surface: "B"
            pron_parts { pron: "びー" }
            }
            """);
        var cmatrix = Evaluator.Evaluate(oracle, predicted);
        Assert.Equal(1, cmatrix.Exact);
        Assert.Equal(1, cmatrix.TruePositive);
        Assert.Equal(0, cmatrix.FalsePositive);
        Assert.Equal(0, cmatrix.FalseNegative);
        Assert.Equal(0, cmatrix.TrueNegative);
    }

    [Fact]
    public void PartialLiteralToken_DifferentSegmentation()
    {
        var oracle = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens { surface: "AB" token_type: LITERAL }
            tokens {
            surface: "C"
            pron_parts { pron: "しー" }
            }
            """);
        var predicted = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens {
            surface: "A"
            pron_parts { pron: "えー" }
            }
            tokens {
            surface: "B"
            pron_parts { pron: "びー" }
            }
            tokens {
            surface: "C"
            pron_parts { pron: "しー" }
            }
            """);
        var cmatrix = Evaluator.Evaluate(oracle, predicted);
        Assert.Equal(1, cmatrix.Exact);
        Assert.Equal(1, cmatrix.TruePositive);
        Assert.Equal(0, cmatrix.FalsePositive);
        Assert.Equal(0, cmatrix.FalseNegative);
        Assert.Equal(0, cmatrix.TrueNegative);
    }

    [Fact]
    public void PartialAnySil()
    {
        var oracle = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens {
            surface: "A"
            pron_parts { pron: "えー" }
            }
            tokens {
            surface: ":"
            pron_parts { pron: "sil" }
            token_type: COMPOUND
            }
            tokens {
            surface: "B"
            pron_parts { pron: "びー" }
            }
            """);
        var predicted = ParseTextProtoOrDie<AnnotatedSentence>("""
            tokens {
            surface: "A"
            pron_parts { pron: "えー" }
            }
            tokens {
            surface: ":"
            pron_parts { pron: "sil-s" }
            }
            tokens {
            surface: "B"
            pron_parts { pron: "びー" }
            }
            """);
        var cmatrix = Evaluator.Evaluate(oracle, predicted);
        Assert.Equal(1, cmatrix.Exact);
        Assert.Equal(3, cmatrix.TruePositive);
        Assert.Equal(0, cmatrix.FalsePositive);
        Assert.Equal(0, cmatrix.FalseNegative);
        Assert.Equal(0, cmatrix.TrueNegative);
    }

    [Fact]
    public void AllMetricAggregatorMergeDeterministicOrder()
    {
        // Verifies that merging per-sentence aggregators in sequential order produces
        // bit-for-bit identical metrics to single-threaded sequential additions.
        var oracle1 = MakeSentence(["a", "b"]);
        var pred1 = MakeSentence(["a", "bc"]);
        var oracle2 = MakeSentence(["c", "d"]);
        var pred2 = MakeSentence(["c", "d"]);

        var sequentialAgg = new AllMetricAggregator();
        sequentialAgg.Add(oracle1, pred1);
        sequentialAgg.Add(oracle2, pred2);

        var sm1 = new AllMetricAggregator();
        sm1.Add(oracle1, pred1);
        var sm2 = new AllMetricAggregator();
        sm2.Add(oracle2, pred2);

        var mergedAgg = new AllMetricAggregator();
        mergedAgg.Merge(sm1);
        mergedAgg.Merge(sm2);

        var seqMetrics = sequentialAgg.Save("test");
        var mergedMetrics = mergedAgg.Save("test");

        ProtoAssert.EqualsProto(mergedMetrics, seqMetrics);
    }

    [Fact]
    public void DiffIdenticalSentencesReturnsEmpty()
    {
        var s = MakeSentence(["a", "b", "c"], ["あ", "い", "う"]);
        string diff = Evaluator.Diff(s, s);
        Assert.Equal("", diff);
    }

    [Fact]
    public void DiffSingleSpanMismatch()
    {
        var oracle = MakeSentence(["a", "b", "c"], ["あ", "い", "う"]);
        var predicted = MakeSentence(["a", "bc"], ["あ", "いー"]);
        string diff = Evaluator.Diff(oracle, predicted);
        Assert.Equal(
            " surface:a\tpron:あ\n" +
            "-surface:b\tpron:い\n" +
            "-surface:c\tpron:う\n" +
            "+surface:bc\tpron:いー\n",
            diff);
    }

    [Fact]
    public void DiffAlignedSpansAvoidsMisalignedCommonTokens()
    {
        // Both sentences have surface "abac".
        // Oracle:    "ab" | "a" | "c"
        // Predicted: "a"  | "ba"| "c"
        // A line-based LCS would match the two "a" tokens across different surface
        // positions. Surface-aligned diff groups the "aba" span into a single diff.
        var oracle = MakeSentence(["ab", "a", "c"], ["あび", "あ", "し"]);
        var predicted = MakeSentence(["a", "ba", "c"], ["あ", "ば", "し"]);
        string diff = Evaluator.Diff(oracle, predicted);
        Assert.Equal(
            "-surface:ab\tpron:あび\n" +
            "-surface:a\tpron:あ\n" +
            "+surface:a\tpron:あ\n" +
            "+surface:ba\tpron:ば\n" +
            " surface:c\tpron:し\n",
            diff);
    }

    [Fact]
    public void DiffContextWindowElidesDistantUnchangedSpans()
    {
        var oracle = MakeSentence(
            ["1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12"],
            ["1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12"]);
        var predicted = MakeSentence(
            ["X", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "Y"],
            ["X", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "Y"]);
        string diff = Evaluator.Diff(oracle, predicted);
        Assert.Equal(
            "-surface:1\tpron:1\n" +
            "+surface:X\tpron:X\n" +
            " surface:2\tpron:2\n" +
            " surface:3\tpron:3\n" +
            " surface:4\tpron:4\n" +
            " surface:5\tpron:5\n" +
            "...\n" +
            " surface:8\tpron:8\n" +
            " surface:9\tpron:9\n" +
            " surface:10\tpron:10\n" +
            " surface:11\tpron:11\n" +
            "-surface:12\tpron:12\n" +
            "+surface:Y\tpron:Y\n",
            diff);
    }
}
