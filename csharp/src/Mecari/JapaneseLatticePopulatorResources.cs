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

// C# port of mecari/japanese_lattice_populator_resources.h.
//
// The C++ struct of unowned pointers is a record struct of (nullable)
// references. `OwnedJapaneseLatticePopulatorResources` keeps the backing
// buffer alive and disposes the transliterator (which owns ICU objects).

using Mecari.CounterSuffix;
using Mecari.Deps.Abseil;
using Mecari.ForeignScript;
using Mecari.Lexicon;
using Mecari.Semiotic;
using Fbs = global::mecari;

namespace Mecari;

public readonly record struct JapaneseLatticePopulatorResources(
    HamlexJapaneseLexicon? Dictionary = null,
    SuffixWordVerbalizer? SuffixWordVerbalizer = null,
    JapaneseMonetaryData? MonetaryData = null,  // optional
    TimeZoneData? TimeZoneData = null,  // optional
    JapaneseTransliterator? JapaneseTransliterator = null,
    PronType PronType = PronType.Prons);

// Owns the JapaneseLatticePopulator resources, and, optionally, the backing
// buffer.
public sealed class OwnedJapaneseLatticePopulatorResources : IDisposable
{
    // Optional: buffer that backs the data.
    private readonly byte[]? _buffer;

    private HamlexJapaneseLexicon _dictionary;
    private readonly SuffixWordVerbalizer _suffixWordVerbalizer;
    private readonly JapaneseMonetaryData? _monetaryData;
    private readonly TimeZoneData? _timeZoneData;
    private readonly JapaneseTransliterator _japaneseTransliterator;
    private readonly PronType _pronType;

    private OwnedJapaneseLatticePopulatorResources(
        byte[]? buffer, HamlexJapaneseLexicon dictionary, SuffixWordVerbalizer suffixWordVerbalizer,
        JapaneseMonetaryData? monetaryData, TimeZoneData? timeZoneData,
        JapaneseTransliterator japaneseTransliterator, PronType pronType)
    {
        _buffer = buffer;
        _dictionary = dictionary;
        _suffixWordVerbalizer = suffixWordVerbalizer;
        _monetaryData = monetaryData;
        _timeZoneData = timeZoneData;
        _japaneseTransliterator = japaneseTransliterator;
        _pronType = pronType;
    }

    /// <summary>
    /// Builds the resources from <paramref name="data"/>, whose buffer must stay
    /// alive (pass it as <paramref name="dataBuf"/> to have this object keep it).
    /// Throws <see cref="StatusException"/> on errors.
    /// </summary>
    public static OwnedJapaneseLatticePopulatorResources Build(Fbs.JapaneseLatticePopulatorData data,
                                                               byte[]? dataBuf = null)
    {
        ArraySegment<byte>? dictionaryBytes = data.GetDictionaryBytes();
        HamlexJapaneseLexicon japaneseDictionary = dictionaryBytes is { Count: > 0 } bytes
            ? HamlexJapaneseLexicon.From(bytes)
            : throw Status.InvalidArgument("Missing dictionary");

        var suffixWordVerbalizer = new SuffixWordVerbalizer(data.GetSuffixWordVerbalizerAsSuffixWordVerbalizerData());
        suffixWordVerbalizer.CheckStatus();

        Fbs.foreign_to_kana.ForeignToKanaModelData? foreignToKana =
            data.GetForeignToKanaModelDataAsForeignToKanaModelData();
        JapaneseTransliterator japaneseTransliterator = foreignToKana.HasValue
            ? JapaneseTransliterator.Build(foreignToKana.Value)
            : JapaneseTransliterator.BuildWithoutData();

        // Optional:
        JapaneseMonetaryData? monetaryData = null;
        if (data.GetMonetaryDataAsJapaneseMonetaryDataBuffer() is { } monetary)
        {
            monetaryData = new JapaneseMonetaryData(monetary);
        }

        // Optional:
        TimeZoneData? timeZoneData = null;
        if (data.GetTimeZoneDataAsTimeZoneDataBuffer() is { } timeZone)
        {
            timeZoneData = new TimeZoneData(timeZone);
        }

        PronType pronType = PronType.Prons;
        switch (data.OutputType)
        {
            case Fbs.JapaneseOutputType.HIRAGANA_PRONUNCIATION:
                pronType = PronType.Prons;
                break;
            case Fbs.JapaneseOutputType.HIRAGANA_READING:
                pronType = PronType.Readings;
                break;
            case Fbs.JapaneseOutputType.HIRAGANA_FOR_TENJI:
                pronType = PronType.Tenji;
                break;
        }

        return new OwnedJapaneseLatticePopulatorResources(
            dataBuf, japaneseDictionary, suffixWordVerbalizer, monetaryData, timeZoneData,
            japaneseTransliterator, pronType);
    }

    public JapaneseLatticePopulatorResources AsResources() =>
        new(_dictionary, _suffixWordVerbalizer, _monetaryData, _timeZoneData, _japaneseTransliterator, _pronType);

    public void SetDictionary(HamlexJapaneseLexicon dictionary) => _dictionary = dictionary;

    public HamlexJapaneseLexicon Dictionary => _dictionary;

    public SuffixWordVerbalizer SuffixWordVerbalizer => _suffixWordVerbalizer;

    public JapaneseMonetaryData? MonetaryData => _monetaryData;

    public TimeZoneData? TimeZoneData => _timeZoneData;

    public JapaneseTransliterator JapaneseTransliterator => _japaneseTransliterator;

    public PronType PronType => _pronType;

    /// <summary>The backing buffer, if owned.</summary>
    public byte[]? Buffer => _buffer;

    public void Dispose() => _japaneseTransliterator.Dispose();
}
