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


// C# port of mecari/pron_converter/pron_aligner_data_file_loader_test.cc.

using Mecari.Deps.Abseil;
using Mecari.PronConverter;

namespace Mecari.Tests.PronConverter;

public class PronAlignerDataFileLoaderTest
{
    private static byte[] MakeTestPronAlignerFlatBuffer() =>
        PronAlignerTestData.MakeFlatBuffer([("武", "たけ", 100), ("井", "い", 200)]);

    [Fact]
    public void LoadValidFlatBufferFromFile()
    {
        string path = Path.Combine(Path.GetTempPath(), $"test_pron_aligner_{Guid.NewGuid():N}.bin");
        try
        {
            Filesystem.SetContents(path, MakeTestPronAlignerFlatBuffer());

            OwnedPronAlignerData owned = PronAlignerDataFileLoader.LoadPronAlignerDataFromFile(path);
            OwnedPronAlignerData moved = owned;
            Assert.Equal((ushort)100, moved.Data.GetCost("武", "たけ"));
            Assert.Equal((ushort)200, moved.Data.GetCost("井", "い"));
            Assert.Null(moved.Data.GetCost("東", "とー"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void RejectsInvalidData()
    {
        var e = Assert.Throws<StatusException>(() => { OwnedPronAlignerData.Build(null); });
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
        e = Assert.Throws<StatusException>(() => { OwnedPronAlignerData.Build("not a fb"u8.ToArray()); });
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
    }

    [Fact]
    public void MissingFileReturnsError()
    {
        Assert.Throws<StatusException>(() =>
        {
            PronAlignerDataFileLoader.LoadPronAlignerDataFromFile(
                Path.Combine(Path.GetTempPath(), "does_not_exist.bin"));
        });
    }
}
