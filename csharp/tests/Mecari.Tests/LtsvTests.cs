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


// C# port of mecari/ltsv_test.cc.

using Mecari.Deps.Abseil;

namespace Mecari.Tests;

public class LTSVTest
{
    [Fact]
    public void ParseTest()
    {
        var ltsv = new List<KeyValuePair<string, string>>();

        Ltsv.FromLtsvLine("abc:xyz\tcc:dd", ltsv);
        Assert.Equal([new("abc", "xyz"), new("cc", "dd")], ltsv);

        Ltsv.FromLtsvLine("a:b\tc:d:e", ltsv);
        Assert.Equal([new("a", "b"), new("c", "d:e")], ltsv);

        Ltsv.FromLtsvLine("a:\tc:d", ltsv);
        Assert.Equal([new("a", ""), new("c", "d")], ltsv);

        Assert.Throws<StatusException>(() => Ltsv.FromLtsvLine("abc", ltsv));
        Assert.Empty(ltsv);

        Assert.Throws<StatusException>(() => Ltsv.FromLtsvLine("abc\t", ltsv));
        Assert.Empty(ltsv);

        Assert.Throws<StatusException>(() => Ltsv.FromLtsvLine("\ttest", ltsv));
        Assert.Throws<StatusException>(() => Ltsv.FromLtsvLine(":foo\t:bar", ltsv));
        Assert.Throws<StatusException>(() => Ltsv.FromLtsvLine("abc:xy\tabc:zy", ltsv));  // duplicated key.
    }
}
