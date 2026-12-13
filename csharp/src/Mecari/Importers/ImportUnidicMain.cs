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


// C# port of the library logic of mecari/importers/import_unidic_main.cc.
// CLI tool to convert Unidic dictionary to mecari's dictionary data.

using Mecari.Deps.Abseil;
using Mecari.PronConverter;

namespace Mecari.Importers;

public static class ImportUnidicMain
{
    /// <summary>Command-line flags (absl flag names in the comments).</summary>
    public sealed record Options
    {
        /// <summary><c>--unidic_dir</c>: Unidic directory.</summary>
        public string UnidicDir { get; init; } = "";

        /// <summary><c>--pron_aligner_data_path</c>: Path to pronunciation aligner data FlatBuffer file.</summary>
        public string PronAlignerDataPath { get; init; } = "";

        /// <summary><c>--output</c>: output mecari text dictionary file.</summary>
        public string Output { get; init; } = "";

        /// <summary><c>--pron_type</c>: Pronunciation type: prons, readings, or tenji</summary>
        public PronType PronType { get; init; } = PronType.Prons;
    }

    public static void Run(Options options)
    {
        PronType pronType = options.PronType;
        OwnedPronAlignerData? pronAlignerData = null;
        if (pronType != PronType.Readings)
        {
            string pronAlignerDataPath = options.PronAlignerDataPath;
            if (pronAlignerDataPath.Length == 0)
            {
                throw Status.InvalidArgument(
                    "--pron_aligner_data_path is required when --pron_type is not readings");
            }
            pronAlignerData = PronAlignerDataFileLoader.LoadPronAlignerDataFromFile(pronAlignerDataPath);
        }
        var unidicDictionary = new TextDictionary();
        Import.LoadUnidicDictionary(options.UnidicDir + "/lex.csv", pronType, unidicDictionary,
                                    pronAlignerData?.Data);
        Io.SaveTextDictionaryAsLtsv(options.Output, unidicDictionary);
        Console.Error.WriteLine("Imported " + unidicDictionary.Entries.Count + " entries from Unidic");
    }
}
