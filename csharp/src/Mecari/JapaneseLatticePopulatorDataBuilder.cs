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

// C# port of mecari/japanese_lattice_populator_data_builder.h/.cc.

using Google.FlatBuffers;
using Subako.Nlp.Flatbuffers;
using Fbs = global::mecari;

namespace Mecari;

public static class JapaneseLatticePopulatorDataBuilder
{
    private static VectorOffset CreateVectorFromFile(string path, FlatBufferBuilder fbb, int alignment = 8)
    {
        byte[] contents = Filesystem.GetBinaryContents(path);
        return FlatbuffersBuild.CreateVectorFromVector(contents, fbb, alignment);
    }

    // Builds a `JapaneseLatticePopulatorData` flatbuffer from the (finished)
    // dictionary builder and the data files, and adds it to `fbb` as a nested
    // flatbuffer (uint8 vector). `foreignToKanaModelPath` may be empty.
    // Throws `StatusException` on errors.
    public static VectorOffset BuildNestedJapaneseLatticePopulatorDataFromFiles(
        FlatBufferBuilder dictionaryFbb, string japaneseSuffixWordVerbalizerDataPath,
        string japaneseMonetaryDataPath, string timeZoneDataPath, string foreignToKanaModelPath,
        Fbs.JapaneseOutputType outputType, FlatBufferBuilder fbb)
    {
        var latticePopulatorFbb = new FlatBufferBuilder(1024);
        VectorOffset dictionaryOffset =
            FlatbuffersBuild.CreateVectorFromFlatBufferBuilder(dictionaryFbb, latticePopulatorFbb);
        VectorOffset japaneseSuffixWordVerbalizerOffset =
            CreateVectorFromFile(japaneseSuffixWordVerbalizerDataPath, latticePopulatorFbb);
        VectorOffset foreignToKanaModelDataOffset = default;
        if (!string.IsNullOrEmpty(foreignToKanaModelPath))
        {
            foreignToKanaModelDataOffset =
                CreateVectorFromFile(foreignToKanaModelPath, latticePopulatorFbb, alignment: 8);
        }
        VectorOffset japaneseMonetaryDataOffset = CreateVectorFromFile(japaneseMonetaryDataPath, latticePopulatorFbb);
        VectorOffset timeZoneDataOffset = CreateVectorFromFile(timeZoneDataPath, latticePopulatorFbb);

        latticePopulatorFbb.Finish(Fbs.JapaneseLatticePopulatorData.CreateJapaneseLatticePopulatorData(
            latticePopulatorFbb, japaneseSuffixWordVerbalizerOffset, japaneseMonetaryDataOffset,
            timeZoneDataOffset, dictionaryOffset, outputType, foreignToKanaModelDataOffset).Value);

        return FlatbuffersBuild.CreateVectorFromFlatBufferBuilder(latticePopulatorFbb, fbb);
    }
}
