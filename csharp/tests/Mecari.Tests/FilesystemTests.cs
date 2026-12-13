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


// C# port of mecari/filesystem_test.cc.

using Google.Protobuf;

namespace Mecari.Tests;

public sealed class FilesystemTest : IDisposable
{
    private readonly string _tempDir =
        Path.Combine(Path.GetTempPath(), "mecari-filesystem-test-" + Guid.NewGuid().ToString("N"));

    public FilesystemTest()
    {
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_tempDir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    // Paths use '/' like ::testing::TempDir()-based paths in C++.
    private string TempDir => _tempDir.Replace('\\', '/');

    [Fact]
    public void DefaultFilesystemTest()
    {
        // Note: as in C++, this is a single concatenated string.
        string[] kData = ["This" + "is" + "a" + "test"];

        using (WritableFile output = Filesystem.NewWritableFile(TempDir + "/test_file"))
        {
            for (int i = 0; i < kData.Length; ++i)
            {
                output.WriteLine(kData[i]);
            }
        }

        using (ReadableFile input = Filesystem.NewReadableFile(TempDir + "/test_file"))
        {
            string line;
            for (int i = 0; i < kData.Length; ++i)
            {
                Assert.True(input.ReadLine(out line));
                Assert.Equal(kData[i], line);
            }
            Assert.False(input.ReadLine(out line));
        }

        using (ReadableFile input = Filesystem.NewReadableFile(TempDir + "/test_file"))
        {
            Assert.True(input.ReadAll(out string buf));
            Assert.Equal(string.Join("\n", kData) + "\n", buf);
        }
    }

    [Fact]
    public void SetGetContentsTest()
    {
        const string str = "This is a test.";
        string filename = TempDir + "/test_file2";

        Filesystem.SetContents(filename, str);
        string input = Filesystem.GetContents(filename);
        Assert.Equal(str, input);
    }

    [Fact]
    public void GetTextProtoTest()
    {
        string filename = TempDir + "/test.textproto";
        Filesystem.SetContents(filename, """str: "hello" """);
        {
            var testProto = new TestProto();
            Filesystem.GetTextProto(filename, testProto);
            Assert.Equal("hello", testProto.Str);
        }
        {
            TestProto testProto = Filesystem.GetTextProto<TestProto>(filename);
            Assert.Equal("hello", testProto.Str);
        }
    }

    [Fact]
    public void GetBinaryProtoTest()
    {
        string filename = TempDir + "/test.pb";
        var testProto = new TestProto { Str = "hello" };
        Filesystem.SetContents(filename, testProto.ToByteArray());
        {
            var parsed = new TestProto();
            Filesystem.GetBinaryProto(filename, parsed);
            Assert.Equal("hello", parsed.Str);
        }
        {
            TestProto parsed = Filesystem.GetBinaryProto<TestProto>(filename);
            Assert.Equal("hello", parsed.Str);
        }
    }

    [Fact]
    public void ExistsTest()
    {
        string path = TempDir + "/test.txt";
        Filesystem.SetContents(path, "\n");
        Assert.True(Filesystem.Exists(path));
        Assert.False(Filesystem.Exists(TempDir + "/does-not-exist"));
    }

    [Fact]
    public void DeleteTest()
    {
        string path = TempDir + "/delete-test.txt";
        Filesystem.SetContents(path, "\n");
        Filesystem.Delete(path);
        Assert.False(Filesystem.Exists(path));
    }
}
