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

// C# port of subako_nlp/mallocator/freelist_test.cc.

using Subako.Nlp.Mallocator;

namespace Subako.Nlp.Tests.Mallocator;

public class FreeListTest
{
    [Fact]
    public void BasicTest()
    {
        var l = new FreeList<int>(5);
        Assert.Equal(0, l.Size);

        const int kSize = 32;

        for (int i = 0; i < kSize; ++i)
        {
            ref int n = ref l.Allocate();
            n = i;
        }

        Assert.Equal(kSize, l.Size);
        for (int i = 0; i < kSize; ++i)
        {
            Assert.Equal(i, l[i]);
        }

        l.Clear();
        Assert.Equal(0, l.Size);
    }

    private sealed class Token
    {
        public int Cost { get; set; }
    }

    [Fact]
    public void ReferenceTypesAreCreatedAndReused()
    {
        var l = new FreeList<Token>(2);
        Token a = l.Allocate();
        a.Cost = 3;
        l.Clear();
        Token b = l.Allocate();
        Assert.Same(a, b);
        Assert.Equal(3, b.Cost);  // FreeList does not clear (C++ neither).
    }
}
