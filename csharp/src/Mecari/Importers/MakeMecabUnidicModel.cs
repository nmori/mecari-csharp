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


// C# port of mecari/importers/make_mecab_unidic_model.h/.cc.
//
// C++ `MakeMecabUnidicModelResult` holds two FlatBufferBuilders (finished);
// the C# result holds the same two (finished) builders.

using Google.FlatBuffers;
using Mecari.Deps.Abseil;
using Mecari.Lexicon;
using Mecari.Lexicon.Builder;
using Mecari.MecabMozc;
using Mecari.PronConverter;

namespace Mecari.Importers;

public sealed class MakeMecabUnidicModelResult
{
    public FlatBufferBuilder Dictionary { get; } = new(1024);

    public FlatBufferBuilder TransitionMatrix { get; } = new(1024);
}

public static class MakeMecabUnidicModelUtil
{
    private static readonly string[] PossibleMatrixDefFiles = ["matrix.bin", "matrix.bin.xz", "matrix.def"];

    private static string FindMatrixDefFile(string unidicDir)
    {
        foreach (string file in PossibleMatrixDefFiles)
        {
            string path = unidicDir + "/" + file;
            if (Filesystem.Exists(path)) return path;
        }
        throw Status.NotFound("Matrix definition file (one of: " + string.Join(", ", PossibleMatrixDefFiles) +
                              ") not found or access denied in " + unidicDir);
    }

    // Removes dictionary entries without attributes when they are also present with
    // attributes.
    private static void RemoveDuplicatesWithoutAttributes(TextDictionary textDictionary)
    {
        var entriesWithAttributes = new HashSet<string>();
        var entriesWithoutAttributes = new List<(string SurfacePron, int Index)>();

        var entries = textDictionary.Entries;
        for (int i = 0; i < entries.Count; ++i)
        {
            Token entry = entries[i];
            string surfacePron = entry.Surface + "\t" + string.Join(" ", entry.PronParts.Select(part => part.Pron));
            if (entry.Lid != 0 || entry.Rid != 0 || entry.Cost != 0 || entry.Keep || entry.Tags.Count != 0)
            {
                entriesWithAttributes.Add(surfacePron);
            }
            else
            {
                entriesWithoutAttributes.Add((surfacePron, i));
            }
        }

        var toRemove = new List<int>();
        foreach (var (surfacePron, index) in entriesWithoutAttributes)
        {
            if (entriesWithAttributes.Contains(surfacePron))
            {
                toRemove.Add(index);
                Console.Error.WriteLine("  Removing " + surfacePron + " from the Mecab dictionary");
            }
        }
        int numRemoved = ProtoUtil.RemoveAt(textDictionary.Entries, toRemove);
        if (numRemoved > 0)
        {
            Console.Error.WriteLine("Removed " + numRemoved +
                                    " dictionary entries without Mecab attributes that are" +
                                    " duplicates of entries with Mecab attributes");
        }
    }

    public static MakeMecabUnidicModelResult MakeMecabUnidicModel(string unidicDir, PronType pronType,
                                                                  string dictionaryPaths,
                                                                  PronAlignerData? pronAlignerData = null)
    {
        var textDictionary = new TextDictionary();
        if (dictionaryPaths.Length == 0)
        {
            Import.LoadUnidicDictionary(unidicDir + "/lex.csv", pronType, textDictionary, pronAlignerData);
        }
        else
        {
            textDictionary = Io.LoadTextDictionaryFromFile(dictionaryPaths, pronType, pronAlignerData);
            RemoveDuplicatesWithoutAttributes(textDictionary);
        }
        DictionaryPrune.CaseFoldDictionary(textDictionary);

        var result = new MakeMecabUnidicModelResult();
        {
            var offset = JapaneseDictionaryBuilder.Build(textDictionary, result.Dictionary,
                                                         populateMecabContextInfo: true);
            result.Dictionary.Finish(offset.Value);
        }

        {
            string matrixDefFile = FindMatrixDefFile(unidicDir);
            Console.Error.WriteLine("Loading MeCab UniDic transition matrix from:\n" + matrixDefFile);
            var matrixOffset = TransitionMatrixBuildFromMecab.BuildTransitionMatrixFromMeCabFiles(
                matrixDefFile, unidicDir + "/unk.def", result.TransitionMatrix);
            result.TransitionMatrix.Finish(matrixOffset.Value);
        }
        return result;
    }
}
