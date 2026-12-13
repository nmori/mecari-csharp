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

// C# port of subako_nlp/mallocator/mallocator_test.cc.
//
// Pointer identity (EXPECT_EQ(o1, o2)) is object identity (Assert.Same) for
// reference types.

using System.Globalization;
using System.Text;
using Mecari.Deps.Abseil;
using Subako.Nlp.Mallocator;

namespace Subako.Nlp.Tests.Mallocator;

public class MAllocatorTest
{
    private sealed class TestObj : IClearable
    {
        public Int128 Val { get; set; }

        public void Clear() => Val = 0;
    }

    private struct TestStruct : IClearable
    {
        public int Val;

        public void Clear() => Val = 0;
    }

    private static MAllocator TestAllocator(MAllocatorMode mode = MAllocatorMode.Reuse) =>
        new(mode, MAllocator.AllocT<TestObj>(1), MAllocator.AllocT<byte>(128));

    [Fact]
    public void AllocateTest()
    {
        MAllocator allocator = TestAllocator();
        Assert.Equal(MAllocatorMode.Reuse, allocator.Mode);

        ArraySegment<byte> buf = allocator.New<byte>(8);
        buf[7] = (byte)'a';

        ReadOnlyMemory<byte> str = allocator.AllocateString("test"u8);
        Assert.Equal("test"u8.ToArray(), str.ToArray());

        var random = new Random(0);
        for (int n = 0; n < 100; ++n)
        {
            byte[] input = Encoding.UTF8.GetBytes(random.Next().ToString(CultureInfo.InvariantCulture));
            ReadOnlyMemory<byte> output = allocator.AllocateString(input);
            Assert.Equal(input, output.ToArray());
        }
    }

    [Fact]
    public void AllocateStringTest()
    {
        var allocator = new MAllocator(MAllocator.AllocT<byte>(8));
        allocator.AllocateString("12345678"u8);
        Assert.Throws<StatusException>(() => allocator.AllocateString("123456789"u8));
    }

    [Fact]
    public void ReuseTest()
    {
        MAllocator allocator = TestAllocator();
        Assert.Equal(MAllocatorMode.Reuse, allocator.Mode);
        Assert.Equal(0, allocator.Of<TestObj>().Size);
        Assert.Equal(0, allocator.Of<TestObj>().Capacity);
        TestObj o1 = allocator.New<TestObj>();
        Assert.Equal(1, allocator.Of<TestObj>().Size);
        Assert.Equal(1, allocator.Of<TestObj>().Capacity);
        Assert.Equal(0, o1.Val);
        o1.Val = 5;
        allocator.Clear();
        Assert.Equal(0, allocator.Of<TestObj>().Size);
        Assert.Equal(1, allocator.Of<TestObj>().Capacity);

        TestObj o2 = allocator.New<TestObj>();
        Assert.Equal(1, allocator.Of<TestObj>().Size);
        Assert.Equal(1, allocator.Of<TestObj>().Capacity);
        Assert.Same(o1, o2);
        Assert.Equal(0, o1.Val);
    }

    [Fact]
    public void NeverDeleteTest()
    {
        MAllocator allocator = TestAllocator(MAllocatorMode.NeverDelete);
        Assert.Equal(MAllocatorMode.NeverDelete, allocator.Mode);
        Assert.Equal(0, allocator.Of<TestObj>().Size);
        Assert.Equal(0, allocator.Of<TestObj>().Capacity);
        TestObj o1 = allocator.New<TestObj>();
        Assert.Equal(1, allocator.Of<TestObj>().Size);
        Assert.Equal(1, allocator.Of<TestObj>().Capacity);
        allocator.Clear();
        Assert.Equal(1, allocator.Of<TestObj>().Size);
        Assert.Equal(1, allocator.Of<TestObj>().Capacity);

        TestObj o2 = allocator.New<TestObj>();
        Assert.Equal(2, allocator.Of<TestObj>().Size);
        Assert.Equal(2, allocator.Of<TestObj>().Capacity);
        Assert.NotSame(o1, o2);
    }

    [Fact]
    public void AlwaysDeleteTest()
    {
        MAllocator allocator = TestAllocator(MAllocatorMode.AlwaysDelete);
        Assert.Equal(MAllocatorMode.AlwaysDelete, allocator.Mode);
        Assert.Equal(0, allocator.Of<TestObj>().Size);
        Assert.Equal(0, allocator.Of<TestObj>().Capacity);
        TestObj o1 = allocator.New<TestObj>();
        Assert.Equal(1, allocator.Of<TestObj>().Size);
        Assert.Equal(1, allocator.Of<TestObj>().Capacity);
        allocator.Clear();
        Assert.Equal(0, allocator.Of<TestObj>().Size);
        Assert.Equal(0, allocator.Of<TestObj>().Capacity);

        TestObj o2 = allocator.New<TestObj>();
        Assert.Equal(1, allocator.Of<TestObj>().Size);
        Assert.Equal(1, allocator.Of<TestObj>().Capacity);
        Assert.NotSame(o1, o2);
    }

    // Additional tests (no C++ counterparts).

    [Fact]
    public void NewArrayChecksSize()
    {
        var allocator = new MAllocatorOf<int>(4);
        Assert.Throws<StatusException>(() => allocator.New(0));
        Assert.Throws<StatusException>(() => allocator.New(5));
        ArraySegment<int> a = allocator.New(3);
        ArraySegment<int> b = allocator.New(2);  // Does not fit: new chunk.
        Assert.NotSame(a.Array, b.Array);
        Assert.Equal(6, allocator.Size);  // C++ counts the skipped tail slot.
        Assert.Equal(8, allocator.Capacity);
    }

    [Fact]
    public void StructsAreClearedInPlace()
    {
        var allocator = new MAllocatorOf<TestStruct>(2);
        ref TestStruct s = ref allocator.New();
        s.Val = 7;
        allocator.Clear();
        ref TestStruct t = ref allocator.New();
        Assert.True(System.Runtime.CompilerServices.Unsafe.AreSame(ref s, ref t));
        Assert.Equal(0, t.Val);
    }

    [Fact]
    public void ListsAreCleared()
    {
        var allocator = new MAllocatorOf<List<int>>(2);
        List<int> l1 = allocator.New();
        l1.Add(1);
        allocator.Clear();
        List<int> l2 = allocator.New();
        Assert.Same(l1, l2);
        Assert.Empty(l2);
    }

    [Fact]
    public void TryOf()
    {
        MAllocator allocator = TestAllocator();
        Assert.NotNull(allocator.TryOf<TestObj>());
        Assert.Null(allocator.TryOf<int>());
        Assert.Throws<InvalidOperationException>(() => allocator.Of<int>());
    }
}
