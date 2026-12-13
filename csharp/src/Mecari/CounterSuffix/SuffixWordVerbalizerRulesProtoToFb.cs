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


// C# port of mecari/counter_suffix/suffix_word_verbalizer_rules_proto_to_fb.h/.cc.

using Google.FlatBuffers;
using Google.Protobuf.Collections;
using Mecari.Deps.Abseil;
using Mecari.PronConverter;
using Subako.Nlp.Textproto;
using Fb = global::mecari.counter_suffix;
using RulesProto = Mecari.CounterSuffix.Fbsproto;

namespace Mecari.CounterSuffix;

public static class SuffixWordVerbalizerRulesProtoToFb
{
    /// <summary>Throws <c>StatusException</c> on invalid rules.</summary>
    public static Offset<Fb.SuffixWordVerbalizerRules> ToFlatBuffer(FlatBufferBuilder fbb,
                                                                    RulesProto.SuffixWordVerbalizerRules proto,
                                                                    PronType pronType) =>
        new Converter(fbb, pronType).From(proto);

    private sealed class Converter(FlatBufferBuilder fbb, PronType pronType)
    {
        private readonly FlatBufferBuilder _fbb = fbb;
        private readonly PronType _pronType = pronType;

        // proto3-style message getters return the default instance when unset
        // in C++; Google.Protobuf returns null.
        private static RulesProto.PronReplacements P(RulesProto.PronReplacements? p) => p ?? new RulesProto.PronReplacements();

        private Offset<Fb.NumTextMatcher> From(RulesProto.NumTextMatcher proto)
        {
            VectorOffset eq = SortedFrom(proto.Eq);
            Offset<Fb.PronReplacements> pron = From(P(proto.Pron));
            return Fb.NumTextMatcher.CreateNumTextMatcher(_fbb, eq, pron);
        }

        private Offset<Fb.LastDigitMatcher> From(RulesProto.LastDigitMatcher proto)
        {
            VectorOffset eq = ToUint8(proto.Eq);
            Offset<Fb.PronReplacements> pron = From(P(proto.Pron));
            return Fb.LastDigitMatcher.CreateLastDigitMatcher(_fbb, eq, pron);
        }

        private static void ValidateNumberMatcher(RulesProto.NumberMatcher proto)
        {
            foreach (int eq in proto.Eq)
            {
                if (eq < 0 || (eq > 10 && eq != 14 && eq != 17 && eq != 24 && eq != 27))
                {
                    throw Status.InvalidArgument("`num.eq` must be in the [0, 10] range or 14, 17, 24, 27");
                }
            }
        }

        private static void ValidateNumberMatchers(RepeatedField<RulesProto.NumberMatcher> proto)
        {
            foreach (RulesProto.NumberMatcher x in proto) ValidateNumberMatcher(x);
        }

        private Offset<Fb.NumberMatcher> From(RulesProto.NumberMatcher proto)
        {
            StringOffset codePointBefore = From(proto.CodePointBefore);
            VectorOffset eq = ToUint8(proto.Eq);
            Offset<Fb.PronReplacements> pron = From(P(proto.Pron));
            return Fb.NumberMatcher.CreateNumberMatcher(_fbb, codePointBefore, eq, pron);
        }

        private Offset<Fb.PronReplacements> From(RulesProto.PronReplacements proto)
        {
            StringOffset num = From(proto.Num);
            StringOffset suf = From(proto.Suf);
            return Fb.PronReplacements.CreatePronReplacements(_fbb, num, suf, proto.Preserve);
        }

        private Offset<Fb.DefaultMatcher> From(RulesProto.DefaultMatcher proto) =>
            Fb.DefaultMatcher.CreateDefaultMatcher(_fbb, From(P(proto.Pron)));

        private Offset<Fb.NumPronSuffixMatcher> From(RulesProto.NumPronSuffixMatcher proto)
        {
            // Validate oneofs.
            Status.Check(!(proto.Sokuon && proto.Replace.Length != 0), TextprotoPrint.Utf8TextProto(proto));
            Status.Check(!(proto.Suf != RulesProto.NumPronSuffixMatcher.Types.CounterSuffixModificationType.Nil &&
                           proto.SufReplace.Length != 0),
                         TextprotoPrint.Utf8TextProto(proto));
            Status.Check(proto.DecimalFractionDigitsCountLt <= 0xff);
            StringOffset replace = From(proto.Replace);
            StringOffset sufReplace = From(proto.SufReplace);
            return Fb.NumPronSuffixMatcher.CreateNumPronSuffixMatcher(
                _fbb, (Fb.NumPronSuffix)(byte)proto.Val, proto.Sokuon, replace,
                (Fb.CounterSuffixModificationType)(byte)proto.Suf, sufReplace,
                (byte)proto.DecimalFractionDigitsCountLt);
        }

        private VectorOffset From<TProto, TFb>(RepeatedField<TProto> proto, Func<TProto, Offset<TFb>> from)
            where TFb : struct
        {
            if (proto.Count == 0) return default;
            var elements = new Offset<TFb>[proto.Count];
            for (int i = 0; i < proto.Count; ++i) elements[i] = from(proto[i]);
            return _fbb.CreateVectorOfTables(elements);
        }

        private Offset<Fb.ExceptionRuleValue> From(RulesProto.SuffixWordVerbalizerRules.Types.ExceptionRule proto)
        {
            try
            {
                ValidateNumberMatchers(proto.Num);
            }
            catch (StatusException e)
            {
                Status.Check(false, $"{e} {TextprotoPrint.Utf8TextProto(proto)}");
            }
            VectorOffset codePointBeforeNe = SortedFrom(proto.CodePointBeforeNe);
            VectorOffset num = From<RulesProto.NumberMatcher, Fb.NumberMatcher>(proto.Num, From);
            VectorOffset lastDigit = From<RulesProto.LastDigitMatcher, Fb.LastDigitMatcher>(proto.LastDigit, From);
            VectorOffset numText = From<RulesProto.NumTextMatcher, Fb.NumTextMatcher>(proto.NumText, From);
            Offset<Fb.DefaultMatcher> otherwise = proto.Otherwise is not null ? From(proto.Otherwise) : default;
            return Fb.ExceptionRuleValue.CreateExceptionRuleValue(_fbb, codePointBeforeNe, num, lastDigit, numText,
                                                                  otherwise);
        }

        private Offset<Fb.UniDicCategoryRuleValue> From(RulesProto.SuffixWordVerbalizerRules.Types.UniDicCategoryRule proto) =>
            Fb.UniDicCategoryRuleValue.CreateUniDicCategoryRuleValue(
                _fbb, From<RulesProto.NumPronSuffixMatcher, Fb.NumPronSuffixMatcher>(proto.NumPron, From));

        private Offset<Fb.GeneralCategoryRule> From(RulesProto.SuffixWordVerbalizerRules.Types.GeneralCategoryRule proto) =>
            Fb.GeneralCategoryRule.CreateGeneralCategoryRule(
                _fbb, (Fb.GeneralCategory)(byte)proto.Category,
                From<RulesProto.NumPronSuffixMatcher, Fb.NumPronSuffixMatcher>(proto.NumPron, From));

        private VectorOffset SortedFrom(RepeatedField<string> xs)
        {
            if (xs.Count == 0) return default;
            List<string> sortedXs = [.. xs];
            sortedXs.Sort(Utf8StringComparer.Instance);
            var strings = new StringOffset[sortedXs.Count];
            for (int i = 0; i < sortedXs.Count; ++i) strings[i] = _fbb.CreateSharedString(sortedXs[i]);
            _fbb.StartVector(4, strings.Length, 4);
            for (int i = strings.Length - 1; i >= 0; i--) _fbb.AddOffset(strings[i].Value);
            return _fbb.EndVector();
        }

        private VectorOffset ToUint8(RepeatedField<int> xs)
        {
            if (xs.Count == 0) return default;
            var bytes = new byte[xs.Count];
            for (int i = 0; i < xs.Count; ++i)
            {
                Status.Check(xs[i] >= 0);
                Status.Check(xs[i] <= 0xff);
                bytes[i] = (byte)xs[i];
            }
            _fbb.StartVector(1, bytes.Length, 1);
            for (int i = bytes.Length - 1; i >= 0; i--) _fbb.AddByte(bytes[i]);
            return _fbb.EndVector();
        }

        private StringOffset From(string str)
        {
            if (str.Length == 0) return default;
            return _fbb.CreateSharedString(str);
        }

        // C++ `CreateVectorOfSortedTables` (stable sort by the key) followed by
        // `ValidateKeyUniqueness`.
        private VectorOffset CreateVectorOfSortedTables<T, TKey>(List<(TKey Key, Offset<T> Offset)> mappings,
                                                                 IComparer<TKey> comparer, string what)
            where T : struct
        {
            List<(TKey Key, Offset<T> Offset)> sorted =
                [.. mappings.Select((x, i) => (x, i)).OrderBy(p => p.x.Key, comparer).ThenBy(p => p.i)
                    .Select(p => p.x)];
            VectorOffset result = _fbb.CreateVectorOfTables(sorted.Select(x => x.Offset).ToArray());
            for (int i = 1; i < sorted.Count; ++i)
            {
                if (comparer.Compare(sorted[i].Key, sorted[i - 1].Key) == 0)
                    throw Status.InvalidArgument($"Duplicate key: {sorted[i].Key} ({what})");
            }
            return result;
        }

        private VectorOffset BuildExceptionRulesMapping(
            RepeatedField<RulesProto.SuffixWordVerbalizerRules.Types.ExceptionRule> proto)
        {
            var mappings = new List<(string, Offset<Fb.ExceptionRuleMapping>)>();
            void Add(string key, int valueIndex) =>
                mappings.Add((key, Fb.ExceptionRuleMapping.CreateExceptionRuleMapping(_fbb, From(key),
                                                                                      (uint)valueIndex)));
            for (int i = 0; i < proto.Count; i++)
            {
                if (proto[i].Suf.Count == 0) throw Status.InvalidArgument("exception_rule.suf cannot be empty");
                foreach (string key in proto[i].Suf) Add(key, i);
                foreach (RulesProto.SuffixWordVerbalizerRules.Types.SufWithPron sufWithPron in proto[i].SufWithPron)
                {
                    switch (_pronType)
                    {
                        case PronType.Prons:
                            foreach (string pron in sufWithPron.Pron) Add($"{sufWithPron.Suf}\t{pron}", i);
                            break;
                        case PronType.Readings:
                        {
                            RepeatedField<string> prons =
                                sufWithPron.Reading.Count == 0 ? sufWithPron.Pron : sufWithPron.Reading;
                            foreach (string pron in prons) Add($"{sufWithPron.Suf}\t{pron}", i);
                            break;
                        }
                        case PronType.Tenji:
                            // Note: as in C++, the loop variable `i` shadows the
                            // exception rule index, so the mapping's value index is
                            // the pron index.
                            for (int j = 0; j < sufWithPron.Pron.Count; ++j)
                            {
                                if (sufWithPron.Reading.Count == sufWithPron.Pron.Count)
                                {
                                    string tenjiReading = ConvertToTenjiReadingUtil.ConvertToTenjiReading(
                                        sufWithPron.Reading[j], sufWithPron.Pron[j]);
                                    Add($"{sufWithPron.Suf}\t{tenjiReading}", j);
                                }
                                else
                                {
                                    Add($"{sufWithPron.Suf}\t{sufWithPron.Pron[j]}", j);
                                }
                            }
                            break;
                    }
                }
            }
            return CreateVectorOfSortedTables(mappings, Utf8StringComparer.Instance, "exception_rule.suf");
        }

        private VectorOffset BuildUniDicMapping(
            RepeatedField<RulesProto.SuffixWordVerbalizerRules.Types.UniDicCategoryRule> proto)
        {
            var mappings = new List<(string, Offset<Fb.UniDicCategoryRuleMapping>)>();
            for (int i = 0; i < proto.Count; i++)
            {
                if (proto[i].Category.Count == 0)
                {
                    throw Status.InvalidArgument("unidic_category_rule.category cannot be empty");
                }
                foreach (string key in proto[i].Category)
                {
                    mappings.Add((key, Fb.UniDicCategoryRuleMapping.CreateUniDicCategoryRuleMapping(
                                           _fbb, From(key), (uint)i)));
                }
            }
            return CreateVectorOfSortedTables(mappings, Utf8StringComparer.Instance,
                                              "unidic_category_rule.category");
        }

        private VectorOffset BuildGeneralCategoryRules(
            RepeatedField<RulesProto.SuffixWordVerbalizerRules.Types.GeneralCategoryRule> proto)
        {
            var categories = new List<(int, Offset<Fb.GeneralCategoryRule>)>(proto.Count);
            foreach (var protoRule in proto) categories.Add(((int)protoRule.Category, From(protoRule)));
            return CreateVectorOfSortedTables(categories, Comparer<int>.Default, "general_category_rule.category");
        }

        public Offset<Fb.SuffixWordVerbalizerRules> From(RulesProto.SuffixWordVerbalizerRules proto)
        {
            VectorOffset fbExceptionRulesValues =
                From<RulesProto.SuffixWordVerbalizerRules.Types.ExceptionRule, Fb.ExceptionRuleValue>(
                    proto.ExceptionRule, From);
            VectorOffset fbExceptionRulesMap = BuildExceptionRulesMapping(proto.ExceptionRule);

            VectorOffset fbUnidicRulesValues =
                From<RulesProto.SuffixWordVerbalizerRules.Types.UniDicCategoryRule, Fb.UniDicCategoryRuleValue>(
                    proto.UnidicCategoryRule, From);
            VectorOffset fbUnidicRulesMap = BuildUniDicMapping(proto.UnidicCategoryRule);

            VectorOffset fbGeneralCategoryRules = BuildGeneralCategoryRules(proto.GeneralCategoryRule);

            return Fb.SuffixWordVerbalizerRules.CreateSuffixWordVerbalizerRules(
                _fbb, fbExceptionRulesMap, fbExceptionRulesValues, fbUnidicRulesMap, fbUnidicRulesValues,
                fbGeneralCategoryRules);
        }
    }
}

/// <summary>Orders strings by their UTF-8 bytes (C++ <c>std::string</c> order).</summary>
internal sealed class Utf8StringComparer : IComparer<string>
{
    public static readonly Utf8StringComparer Instance = new();

    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y)) return 0;
        if (x is null) return -1;
        if (y is null) return 1;
        return System.Text.Encoding.UTF8.GetBytes(x).AsSpan().SequenceCompareTo(System.Text.Encoding.UTF8.GetBytes(y));
    }
}
