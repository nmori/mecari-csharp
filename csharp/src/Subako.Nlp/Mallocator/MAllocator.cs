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

// C# port of subako_nlp/mallocator/mallocator.h.
//
// MAllocator is an allocator that allocates chunks of `T` objects of
// pre-defined size and allows object re-use. It calls `Clear()` on `T`
// (for types implementing IClearable, or non-fixed-size IList types such as
// List<T>) before returning the object; primitive / other value types are
// returned as they are (C++: uninitialized; here: whatever the slot held).
//
// C++ -> C# mapping:
//   MAllocatorOf<T>                     -> MAllocatorOf<T>
//   mallocator::AllocT<T, N>            -> MAllocator.AllocT<T>(N) (a spec)
//   MAllocator<AllocT<A, N>, ...>(mode) -> new MAllocator(mode, AllocT<A>(N), ...)
//   allocator.New<T>()                  -> ref T allocator.New<T>()
//   allocator.New<T>(n)                 -> ArraySegment<T> allocator.New<T>(n)
//   allocator.AllocateString(str)       -> ReadOnlyMemory<byte> (char -> byte)
//   std::is_base_of_v<MAllocatorOf<T>, A> -> allocator.TryOf<T>() != null
//   static_cast<MAllocatorOf<T>*>(&a)   -> a.Of<T>()

using System.Reflection;
using Mecari.Deps.Abseil;

namespace Subako.Nlp.Mallocator;

// Controls the behaviour of the `Clear` method.
public enum MAllocatorMode
{
    Reuse = 0,         // Reuse the allocations. (default)
    AlwaysDelete = 1,  // Always delete the allocations.
    NeverDelete = 2,   // Never delete the allocations until destructor.
}

/// <summary>
/// Types implementing this interface are cleared by the allocator before they
/// are handed out (C++: types with a <c>Clear()</c> / <c>clear()</c> method).
/// </summary>
public interface IClearable
{
    void Clear();
}

/// <summary>Non-generic base of <see cref="MAllocatorOf{T}"/>.</summary>
public abstract class MAllocatorOfBase
{
    private protected MAllocatorOfBase(MAllocatorMode mode)
    {
        Mode = mode;
    }

    public MAllocatorMode Mode { get; }

    public abstract void Clear();
}

// Allocator of type T.
public sealed class MAllocatorOf<T> : MAllocatorOfBase
{
    private readonly Func<T>? _factory;
    private FreeList<T> _freeList;

    public MAllocatorOf(int chunkSize, MAllocatorMode mode = MAllocatorMode.Reuse, Func<T>? factory = null)
        : base(mode)
    {
        _factory = factory;
        _freeList = new FreeList<T>(chunkSize, factory);
    }

    public int ChunkSize => _freeList.ChunkSize;

    // Allocates one object.
    public ref T New()
    {
        ref T result = ref _freeList.Allocate();
        MAllocatorInternal<T>.Init(ref result);
        return ref result;
    }

    // Allocates `n` objects.
    // Throws a StatusException if `n == 0` or `n > chunk_size`.
    public ArraySegment<T> New(int n)
    {
        Status.RetCheck(n > 0);
        Status.RetCheck(n <= _freeList.ChunkSize);
        ArraySegment<T> result = _freeList.Allocate(n);
        T[] array = result.Array!;
        for (int i = 0; i < n; ++i)
        {
            MAllocatorInternal<T>.Init(ref array[result.Offset + i]);
        }
        return result;
    }

    public override void Clear()
    {
        if (Mode == MAllocatorMode.Reuse)
        {
            _freeList.Clear();
        }
        else if (Mode == MAllocatorMode.AlwaysDelete)
        {
            _freeList = new FreeList<T>(_freeList.ChunkSize, _factory);
        }
        else if (Mode == MAllocatorMode.NeverDelete)
        {
            // Do nothing.
        }
    }

    // Returns the number of allocated elements.
    public int Size => _freeList.Size;

    // Returns the total number of elements that this allocator can hold without
    // growing.
    public int Capacity => _freeList.Capacity;
}

public static class MAllocatorOfExtensions
{
    // Allocates a new string with content from `str`.
    // Throws a StatusException if `str.Length > chunk_size`.
    public static ReadOnlyMemory<byte> AllocateString(this MAllocatorOf<byte> allocator, ReadOnlySpan<byte> str)
    {
        Status.RetCheck(str.Length <= allocator.ChunkSize);
        if (str.IsEmpty)
        {
            return ReadOnlyMemory<byte>.Empty;
        }
        ArraySegment<byte> result = allocator.New(str.Length);
        str.CopyTo(result.AsSpan());
        return result.AsMemory();
    }
}

// An allocator that can allocate types from the given `AllocT` specs.
//
// To allocate an object of type T:
//
//   ref T x = ref allocator.New<T>();   // or: T x = allocator.New<T>(); for classes
//
// To allocate n objects of type T:
//
//   ArraySegment<T> x = allocator.New<T>(n);
//
// If there is a byte allocator, there is an additional convenience method for
// allocating and copying from a span:
//
//   ReadOnlyMemory<byte> x = allocator.AllocateString("Hello"u8);
//
// If `T` implements IClearable (or is a growable IList), `Clear()` is called
// after the allocation (the object may be re-used).
public class MAllocator
{
    private readonly MAllocatorOfBase[] _allocators;

    public MAllocator(params AllocSpec[] specs)
        : this(MAllocatorMode.Reuse, specs)
    {
    }

    public MAllocator(MAllocatorMode mode, params AllocSpec[] specs)
    {
        Mode = mode;
        _allocators = new MAllocatorOfBase[specs.Length];
        for (int i = 0; i < specs.Length; ++i)
        {
            _allocators[i] = specs[i].Create(mode);
        }
    }

    public MAllocatorMode Mode { get; }

    // An allocator of objects of type T in chunks of size `chunkSize`.
    public static AllocSpec AllocT<T>(int chunkSize, Func<T>? factory = null) => new AllocSpec<T>(chunkSize, factory);

    // Returns the allocator of T, or null if this allocator cannot allocate T.
    public MAllocatorOf<T>? TryOf<T>()
    {
        foreach (MAllocatorOfBase a in _allocators)
        {
            if (a is MAllocatorOf<T> typed)
            {
                return typed;
            }
        }
        return null;
    }

    // Returns the allocator of T. Throws if this allocator cannot allocate T.
    public MAllocatorOf<T> Of<T>() =>
        TryOf<T>() ?? throw new InvalidOperationException($"MAllocator has no allocator for {typeof(T)}");

    public ref T New<T>() => ref Of<T>().New();

    public ArraySegment<T> New<T>(int n) => Of<T>().New(n);

    public ReadOnlyMemory<byte> AllocateString(ReadOnlySpan<byte> str) => Of<byte>().AllocateString(str);

    public void Clear()
    {
        foreach (MAllocatorOfBase a in _allocators)
        {
            a.Clear();
        }
    }
}

/// <summary>Specification of one element allocator of a <see cref="MAllocator"/>.</summary>
public abstract class AllocSpec
{
    private protected AllocSpec()
    {
    }

    internal abstract MAllocatorOfBase Create(MAllocatorMode mode);
}

internal sealed class AllocSpec<T>(int chunkSize, Func<T>? factory) : AllocSpec
{
    internal override MAllocatorOfBase Create(MAllocatorMode mode) => new MAllocatorOf<T>(chunkSize, mode, factory);
}

// Initialize a result. Calls `Clear` for IClearable types and growable lists.
// No-op for other types.
internal static class MAllocatorInternal<T>
{
    private delegate void RefAction(ref T x);

    private static readonly RefAction? InitAction = CreateInitAction();

    public static void Init(ref T x) => InitAction?.Invoke(ref x);

    private static RefAction? CreateInitAction()
    {
        Type t = typeof(T);
        if (typeof(IClearable).IsAssignableFrom(t))
        {
            string name = t.IsValueType ? nameof(ClearStruct) : nameof(ClearClass);
            MethodInfo method = typeof(MAllocatorInternal<T>)
                .GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!
                .MakeGenericMethod(t);
            return method.CreateDelegate<RefAction>();
        }
        if (!t.IsValueType && typeof(System.Collections.IList).IsAssignableFrom(t) && !t.IsArray)
        {
            return static (ref T x) => ((System.Collections.IList)x!).Clear();
        }
        return null;
    }

    private static void ClearStruct<TS>(ref TS x)
        where TS : struct, IClearable => x.Clear();

    private static void ClearClass<TC>(ref TC x)
        where TC : class, IClearable => x.Clear();
}
