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

// C# port of mecari/io.h/.cc (C++ namespace `mecari::io`).
//
// C++ `absl::Status` results are exceptions (`StatusException`); the C++
// out-parameter overloads are kept next to the value-returning ones. Lines are
// passed to callbacks as (UTF-8 decoded) strings. Multiple files are loaded in
// parallel with `Parallel.For` (C++ `thread::BoundedBundle(NumCPUs())`).

using System.Globalization;
using System.Text;
using Mecari.Corpus;
using Mecari.Deps.Abseil;
using Mecari.PitchAccent;
using Mecari.PronConverter;

namespace Mecari;

public static class Io
{
    // Reads a text or text.xz file and passes each line to the given callback.
    // (C++ `ReadTextOrXzFileLines` and `ReadTextOrXzFileLinesWithStatus`: the
    // callback may throw a StatusException, which stops the iteration.)
    public static void ReadTextOrXzFileLines(string path, Action<string> fn)
    {
        using ReadableFile input = Filesystem.NewReadableFileAsStatusOr(path);
        if (path.EndsWith(".xz", StringComparison.Ordinal))
        {
            string contents;
            {
                Status.RetCheck(input.ReadAll(out byte[] compressed));
                contents = Encoding.UTF8.GetString(Xz.XzDecompress(compressed));
            }
            // absl::StrSplit(contents, '\n') (yields a final empty piece after a
            // trailing newline).
            foreach (string inputLine in contents.Split('\n'))
            {
                fn(inputLine);
            }
        }
        else
        {
            while (input.ReadLine(out string line)) fn(line);
        }
    }

    /// <inheritdoc cref="ReadTextOrXzFileLines"/>
    public static void ReadTextOrXzFileLinesWithStatus(string path, Action<string> fn) =>
        ReadTextOrXzFileLines(path, fn);

    // Parses `token` from an LTSV line.
    public static void ParseTokenFromLtsv(string line, Token entry)
    {
        List<KeyValuePair<string, string>> ltsv = Ltsv.FromLtsvLine(line);
        foreach (var (key, value) in ltsv)
        {
            if (key == "surface")
            {
                entry.Surface = value;
            }
            else if (key == "pron")
            {
                ParsePron(value, entry.PronParts, line);
            }
            else if (key == "reading")
            {
                ParsePron(value, entry.ReadingParts, line);
            }
            else if (key == "token_type")
            {
                string type = AsciiStrToUpper(value);
                entry.TokenType = type switch
                {
                    "TOKEN" => Token.Types.TokenType.Token,
                    "COMPOUND" => Token.Types.TokenType.Compound,
                    "COMPOUND_PREFER_TAGS" => Token.Types.TokenType.CompoundPreferTags,
                    "LITERAL" => Token.Types.TokenType.Literal,
                    "PASSTHROUGH" => Token.Types.TokenType.Passthrough,
                    _ => throw Status.Internal("Unknown enum name: " + type),
                };
            }
            else if (key == "has_preceding_space")
            {
                Status.RetCheck(SimpleAtob(value, out bool flag));
                entry.HasPrecedingSpace = flag;
            }
            else if (key == "eos")
            {
                Status.RetCheck(SimpleAtob(value, out bool flag));
                entry.Eos = flag;
            }
            else if (key == "pos")
            {
                entry.Pos = value;
            }
            else if (key == "cost")
            {
                Status.RetCheck(SimpleAtoi(value, out int cost));
                entry.Cost = cost;
            }
            else if (key == "lid")
            {
                Status.RetCheck(SimpleAtoi(value, out uint lid));
                entry.Lid = lid;
            }
            else if (key == "rid")
            {
                Status.RetCheck(SimpleAtoi(value, out uint rid));
                entry.Rid = rid;
            }
            else if (key == "summary")
            {
                entry.Summary = value;
            }
            else if (key == "semiotic_types")
            {
                foreach (string semioticTypeStr in value.Split(','))
                {
                    var enumValue = Token.Descriptor.FindFieldByName("semiotic_types").EnumType
                        .FindValueByName(semioticTypeStr);
                    Status.RetCheck(enumValue != null, "Invalid semiotic type: \"" + semioticTypeStr + "\"");
                    entry.SemioticTypes.Add((Token.Types.SemioticType)enumValue.Number);
                }
            }
            else if (key == "tags")
            {
                foreach (string tagStr in value.Split(','))
                {
                    var enumValue = Token.Descriptor.FindFieldByName("tags").EnumType
                        .FindValueByName("TAG_" + tagStr);
                    Status.RetCheck(enumValue != null, "Invalid tag: \"" + tagStr + "\"");
                    entry.Tags.Add((Token.Types.DictionaryTag)enumValue.Number);
                }
            }
            else if (key == "keep")
            {
                if (value == "true") entry.Keep = true;
            }
        }
    }

    public static Token ParseTokenFromLtsv(string line)
    {
        var token = new Token();
        ParseTokenFromLtsv(line, token);
        return token;
    }

    private static void ParsePron(string value, Google.Protobuf.Collections.RepeatedField<Token.Types.PronPart> parts,
                                  string line)
    {
        try
        {
            if (value.Contains('_'))
            {
                JapanesePitchAccentAnnotationParser.ParsePronWithLexicalAccents(value, parts);
            }
            else
            {
                JapanesePitchAccentAnnotationParser.ParsePronWithInlineAccents(value, parts);
            }
        }
        catch (StatusException e)
        {
            throw Annotate(e, " in:\n" + line);
        }
    }

    // Returns build info.
    public static string GetBuildInfo() => "";

    // Returns all filenames matching the glob pattern in `filename`.
    // `filename` accepts comma-separated multiple files and file glob.
    public static List<string> GetFilenames(string filename)
    {
        var files = new List<string>();
        foreach (string fname in filename.Split(','))
        {
            string expandedFname = Filesystem.ExpandUserHome(fname);
            List<string> fs = Filesystem.Match(expandedFname);
            Status.RetCheck(fs.Count != 0, "[" + expandedFname + "]");
            files.AddRange(fs);
        }
        return files;
    }

    private static void LoadSingleTrainingCorpusFromFile(string filename, TrainingCorpus trainingCorpus)
    {
        if (filename.EndsWith(".mcorpus", StringComparison.Ordinal))
        {
            LoadMcorpus(filename, trainingCorpus, addLineSummary: true);
        }
        else
        {
            LoadTrainingCorpusFromLtsv(filename, trainingCorpus);
        }
    }

    // Loads the training corpus from LTSV, LTSV.xz, or mcorpus file(s).
    // The filename argument can contain multiple comma-separated file globs.
    public static void LoadTrainingCorpusFromFile(string filename, TrainingCorpus trainingCorpus)
    {
        Status.RetCheck(trainingCorpus != null);
        trainingCorpus.Sentences.Clear();

        List<string> files = GetFilenames(filename);
        if (files.Count == 1)
        {
            LoadSingleTrainingCorpusFromFile(files[0], trainingCorpus);
            return;
        }

        // Load the files in parallel.
        var results = new (TrainingCorpus? Value, StatusException? Error)[files.Count];
        Parallel.For(0, files.Count, i =>
        {
            var output = new TrainingCorpus();
            try
            {
                LoadSingleTrainingCorpusFromFile(files[i], output);
                results[i] = (output, null);
            }
            catch (StatusException e)
            {
                results[i] = (null, e);
            }
        });
        ConcatenateCorporaUtil.ConcatenateCorpora(results, trainingCorpus);
    }

    // Appends a training corpus from the given file contents to `trainingCorpus`.
    // `filename` for format detection and in error messages.
    public static void LoadTrainingCorpusFromContents(string contents, TrainingCorpus trainingCorpus,
                                                      string filename = "in-memory.ltsv")
    {
        if (filename.EndsWith(".mcorpus", StringComparison.Ordinal))
        {
            JapaneseMcorpusFormat.ParseMcorpus(contents, addLineSummary: true, filename, trainingCorpus);
        }
        else
        {
            LoadTrainingCorpusFromLtsvString(contents, trainingCorpus);
        }
    }

    public static TrainingCorpus LoadTrainingCorpusFromFile(string filename)
    {
        var trainingCorpus = new TrainingCorpus();
        LoadTrainingCorpusFromFile(filename, trainingCorpus);
        return trainingCorpus;
    }

    // Loads/Saves training corpus in the mcorpus format.
    public static void LoadMcorpus(string filename, TrainingCorpus trainingCorpus, bool addLineSummary)
    {
        byte[] contents = Filesystem.GetBinaryContents(filename);
        JapaneseMcorpusFormat.ParseMcorpus(contents, addLineSummary, summaryPrefix: filename, trainingCorpus);
    }

    public static void SaveMcorpus(TrainingCorpus trainingCorpus, string filename)
    {
        var output = new StringBuilder();
        JapaneseMcorpusFormat.SerializeMcorpus(trainingCorpus, output);
        Filesystem.SetContents(filename, output.ToString());
    }

    private sealed class LtsvCorpusParser(TrainingCorpus output)
    {
        private readonly AnnotatedSentence _sentence = new();
        private int _lineNum;

        public void ProcessLine(string line)
        {
            ++_lineNum;
            if (line.Length == 0)
            {
                MaybeAddSentence();
                return;
            }
            var token = new Token();
            _sentence.Tokens.Add(token);
            try
            {
                ParseTokenFromLtsv(line, token);
            }
            catch (StatusException e)
            {
                throw Annotate(e, "on line " + _lineNum);
            }
            if (token.Eos)
            {
                MaybeAddSentence();
                _sentence.Tokens.Clear();
            }
        }

        // C++ destructor.
        public void Finish() => MaybeAddSentence();

        private void MaybeAddSentence()
        {
            if (_sentence.Tokens.Count == 0) return;
            output.Sentences.Add(_sentence.Clone());
            _sentence.Tokens.Clear();
        }
    }

    // Appends a training corpus from the given LTSV contents to `trainingCorpus`.
    public static void LoadTrainingCorpusFromLtsvString(string contents, TrainingCorpus trainingCorpus)
    {
        var parser = new LtsvCorpusParser(trainingCorpus);
        try
        {
            foreach (string line in contents.Split('\n')) parser.ProcessLine(line);
        }
        finally
        {
            parser.Finish();
        }
    }

    // Loads a training corpus from an .ltsv or .ltsv.xz file.
    public static void LoadTrainingCorpusFromLtsv(string filename, TrainingCorpus trainingCorpus)
    {
        var parser = new LtsvCorpusParser(trainingCorpus);
        try
        {
            ReadTextOrXzFileLinesWithStatus(filename, parser.ProcessLine);
        }
        finally
        {
            parser.Finish();
        }
    }

    // Saves the training corpus in LTSV format.
    public static void SaveTrainingCorpusAsLtsv(string filename, TrainingCorpus trainingCorpus)
    {
        using WritableFile output = Filesystem.NewWritableFileAsStatusOr(filename);

        bool prevEos = false;
        var tokenLtsv = new StringBuilder();
        foreach (AnnotatedSentence sentence in trainingCorpus.Sentences)
        {
            if (sentence.Tokens.Count == 0) continue;
            bool eos = sentence.Tokens[^1].Eos;
            if (prevEos && !sentence.Tokens[0].Eos) output.WriteLine("");
            foreach (Token token in sentence.Tokens)
            {
                CorpusToLtsv.ToLtsv(token, tokenLtsv, CorpusToLtsv.LtsvCorpusSentenceFlags);
                output.WriteLine(tokenLtsv.ToString());
                tokenLtsv.Clear();
            }
            if (!eos) output.WriteLine("");
            prevEos = eos;
        }
    }

    private static void UseReadingAsPron(Token token)
    {
        if (token.ReadingParts.Count == 0) return;
        token.PronParts.Clear();
        token.PronParts.AddRange(token.ReadingParts);
        token.ReadingParts.Clear();
    }

    private static void CombineReadingAndPronForTenji(Token token, PronAlignerData? pronAlignerData)
    {
        if (token.ReadingParts.Count == 0) return;
        if (token.PronParts.Count != token.ReadingParts.Count) return;
        for (int i = 0; i < token.PronParts.Count; ++i)
        {
            string reading = token.ReadingParts[i].Pron;
            string pron = token.PronParts[i].Pron;
            if (reading == pron || Encoding.UTF8.GetByteCount(reading) != Encoding.UTF8.GetByteCount(pron)) continue;
            string result = ConvertToTenjiReadingUtil.ConvertToTenjiReading(reading, pron);
            token.PronParts[i].Pron = result;
        }
        token.ReadingParts.Clear();
        if (token.PronParts.Count == 1 && ConvertToTenjiReadingUtil.HasArchaicWiWe(Encoding.UTF8.GetBytes(token.Surface)))
        {
            if (pronAlignerData == null)
            {
                throw Status.InvalidArgument(
                    "PronAlignerData is required to preserve archaic wi/we in Tenji mode");
            }
            string pron = token.PronParts[0].Pron;
            ConvertToTenjiReadingUtil.PreserveArchaicWiWe(pronAlignerData, token.Surface, ref pron);
            token.PronParts[0].Pron = pron;
        }
    }

    private static void LoadSingleTextDictionaryFromFile(string filename, PronType pronType,
                                                         TextDictionary textDictionary,
                                                         PronAlignerData? pronAlignerData)
    {
        Console.Error.WriteLine("Loading " + filename);
        var entries = textDictionary.Entries;
        ReadTextOrXzFileLinesWithStatus(filename, line =>
        {
            if (line.Length == 0) return;
            var entry = new Token();
            entries.Add(entry);
            ParseTokenFromLtsv(line, entry);
            switch (pronType)
            {
                case PronType.Prons:
                    break;
                case PronType.Readings:
                    UseReadingAsPron(entries[^1]);
                    break;
                case PronType.Tenji:
                    CombineReadingAndPronForTenji(entries[^1], pronAlignerData);
                    break;
            }
        });
    }

    // Loads/Saves dictionary as LTSV
    public static void LoadTextDictionaryFromFile(string filename, PronType pronType,
                                                  TextDictionary textDictionary,
                                                  PronAlignerData? pronAlignerData = null)
    {
        Status.RetCheck(textDictionary != null);
        textDictionary.Entries.Clear();

        List<string> files = GetFilenames(filename);
        if (files.Count == 1)
        {
            LoadSingleTextDictionaryFromFile(files[0], pronType, textDictionary, pronAlignerData);
            return;
        }

        // Load the files in parallel.
        var results = new (TextDictionary? Value, StatusException? Error)[files.Count];
        Parallel.For(0, files.Count, i =>
        {
            var output = new TextDictionary();
            try
            {
                LoadSingleTextDictionaryFromFile(files[i], pronType, output, pronAlignerData);
                results[i] = (output, null);
            }
            catch (StatusException e)
            {
                results[i] = (null, e);
            }
        });
        ConcatenateTextDictionaries(results, textDictionary);
    }

    public static TextDictionary LoadTextDictionaryFromFile(string filename, PronType pronType = PronType.Prons,
                                                            PronAlignerData? pronAlignerData = null)
    {
        var textDictionary = new TextDictionary();
        LoadTextDictionaryFromFile(filename, pronType, textDictionary, pronAlignerData);
        return textDictionary;
    }

    // Saves the training corpus in LTSV format unless it is empty.
    // If empty, deletes the existing file if there is one and does not save.
    public static void SaveOrDeleteIfEmptyTrainingCorpusAsLtsv(string filename, TrainingCorpus trainingCorpus)
    {
        if (trainingCorpus.Sentences.Count == 0)
        {
            if (!filename.StartsWith("/dev/", StringComparison.Ordinal))
            {
                bool exists = Filesystem.Exists(filename);
                if (exists) Filesystem.Delete(filename);
            }
            return;
        }
        SaveTrainingCorpusAsLtsv(filename, trainingCorpus);
    }

    public static void SaveTextDictionaryAsLtsv(string filename, TextDictionary textDictionary)
    {
        using WritableFile output = Filesystem.NewWritableFile(filename);
        output.CheckOk();

        var entryLtsv = new StringBuilder();
        foreach (Token entry in textDictionary.Entries)
        {
            CorpusToLtsv.ToLtsv(entry, entryLtsv, CorpusToLtsv.LtsvDictionaryFlags);
            output.WriteLine(entryLtsv.ToString());
            entryLtsv.Clear();
        }
    }

    // Appends all dictionaries to `textDictionary`. If any element of
    // `dictionaries` holds an error (C++ `absl::StatusOr`), throws that error
    // before modifying `textDictionary`.
    public static void ConcatenateTextDictionaries(
        IReadOnlyList<(TextDictionary? Value, StatusException? Error)> dictionaries,
        TextDictionary textDictionary)
    {
        int totalSize = 0;
        foreach (var (value, error) in dictionaries)
        {
            if (error != null) throw error;
            totalSize += value!.Entries.Count;
        }
        var outEntries = textDictionary.Entries;
        outEntries.Capacity = Math.Max(outEntries.Capacity, outEntries.Count + totalSize);
        foreach (var (value, _) in dictionaries)
        {
            ProtoUtil.ExtractAndAppendElements(value!.Entries, outEntries);
        }
    }

    // absl StatusBuilder `<<` annotation.
    private static StatusException Annotate(StatusException e, string message) =>
        new(e.Code, e.Message + "; " + message, e);

    private static string AsciiStrToUpper(string s)
    {
        var chars = s.ToCharArray();
        for (int i = 0; i < chars.Length; ++i)
        {
            if (chars[i] is >= 'a' and <= 'z') chars[i] = (char)(chars[i] - ('a' - 'A'));
        }
        return new string(chars);
    }

    // absl::SimpleAtob.
    private static bool SimpleAtob(string str, out bool value)
    {
        if (str.Equals("true", StringComparison.OrdinalIgnoreCase) ||
            str.Equals("t", StringComparison.OrdinalIgnoreCase) ||
            str.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
            str.Equals("y", StringComparison.OrdinalIgnoreCase) || str == "1")
        {
            value = true;
            return true;
        }
        if (str.Equals("false", StringComparison.OrdinalIgnoreCase) ||
            str.Equals("f", StringComparison.OrdinalIgnoreCase) ||
            str.Equals("no", StringComparison.OrdinalIgnoreCase) ||
            str.Equals("n", StringComparison.OrdinalIgnoreCase) || str == "0")
        {
            value = false;
            return true;
        }
        value = false;
        return false;
    }

    // absl::SimpleAtoi: base 10, surrounding ASCII whitespace and a sign allowed.
    private static bool SimpleAtoi(string str, out int value) =>
        int.TryParse(TrimAsciiWhitespace(str), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture,
                     out value);

    private static bool SimpleAtoi(string str, out uint value)
    {
        string s = TrimAsciiWhitespace(str);
        value = 0;
        if (s.StartsWith('-')) return false;
        return uint.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
    }

    private static string TrimAsciiWhitespace(string s) => s.Trim(' ', '\t', '\n', '\v', '\f', '\r');
}
