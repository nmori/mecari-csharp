// Copyright (c) 2010-2025, Susumu Yata
// All rights reserved.
//
// Redistribution and use in source and binary forms, with or without
// modification, are permitted provided that the following conditions are met:
//
// - Redistributions of source code must retain the above copyright notice,
//   this list of conditions and the following disclaimer.
// - Redistributions in binary form must reproduce the above copyright notice,
//   this list of conditions and the following disclaimer in the documentation
//   and/or other materials provided with the distribution.
//
// THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
// AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
// IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE
// ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE
// LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR
// CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF
// SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS
// INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN
// CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE)
// ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE
// POSSIBILITY OF SUCH DAMAGE.
//
// marisa-trie is dual licensed under BSD-2-Clause OR LGPL-2.1-or-later; this
// port is distributed under the BSD-2-Clause option.

// C# port of marisa-trie 0.3.1 lib/marisa/grimoire/vector/vector.h.
//
// A vector either owns a managed buffer (built or read data) or refers to
// mapped data (zero-copy, possibly unaligned). Elements are read with
// unaligned loads in the mapped case. The serialized form is identical to
// C++: a uint64 byte count, the raw elements, and zero padding to a multiple
// of 8 bytes.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Mecari.Deps.Marisa.Grimoire;

internal sealed class Vector<T>
    where T : struct
{
    private T[]? _objs;           // Owned buffer (null when empty or mapped).
    private MappedRegion _mapped; // Mapped data (when _objs is null).
    private int _size;
    private int _capacity;
    private bool _fixed;

    public Vector()
    {
    }

    /// <summary>Copy constructor: copies owned data, shares mapped data.</summary>
    public Vector(Vector<T> other)
    {
        _fixed = other._fixed;
        if (other._objs is null)
        {
            _mapped = other._mapped;
            _size = other._size;
            _capacity = other._capacity;
        }
        else
        {
            CopyInit(other._objs, other._size, other._capacity);
        }
    }

    public void Map(Mapper mapper)
    {
        var temp = new Vector<T>();
        temp.MapInternal(mapper);
        Swap(temp);
    }

    public void Read(Reader reader)
    {
        var temp = new Vector<T>();
        temp.ReadInternal(reader);
        Swap(temp);
    }

    public void Write(Writer writer) => WriteInternal(writer);

    public void PushBack(T x)
    {
        Debug.Assert(!_fixed);
        Debug.Assert(_size < MaxSize);
        Reserve(_size + 1);
        _objs![_size] = x;
        ++_size;
    }

    public void PopBack()
    {
        Debug.Assert(!_fixed);
        Debug.Assert(_size != 0);
        --_size;
    }

    /// <summary>
    /// Resizes the vector; new elements are zero-initialized. (Types whose C++
    /// default constructor is not all-zero must use Resize(size, value).)
    /// </summary>
    public void Resize(int size)
    {
        Debug.Assert(!_fixed);
        Reserve(size);
        if (size > _size)
        {
            Array.Clear(_objs!, _size, size - _size);
        }
        _size = size;
    }

    public void Resize(int size, T x)
    {
        Debug.Assert(!_fixed);
        Reserve(size);
        if (size > _size)
        {
            Array.Fill(_objs!, x, _size, size - _size);
        }
        _size = size;
    }

    public void Reserve(int capacity)
    {
        Debug.Assert(!_fixed);
        if (capacity <= _capacity)
        {
            return;
        }
        Debug.Assert(capacity <= MaxSize);
        int newCapacity = capacity;
        if (_capacity > (capacity / 2))
        {
            if (_capacity > (MaxSize / 2))
            {
                newCapacity = MaxSize;
            }
            else
            {
                newCapacity = _capacity * 2;
            }
        }
        Realloc(newCapacity);
    }

    public void Shrink()
    {
        MarisaThrow.LogicErrorIf(_fixed);
        if (_size != _capacity)
        {
            Realloc(_size);
        }
    }

    public void Fix()
    {
        MarisaThrow.LogicErrorIf(_fixed);
        _fixed = true;
    }

    /// <summary>Element access (const operator[]).</summary>
    public T this[int i]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            if ((uint)i >= (uint)_size)
            {
                ThrowIndexOutOfRange();
            }
            T[]? objs = _objs;
            if (objs is not null)
            {
                return Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(objs), i);
            }
            return Unsafe.ReadUnaligned<T>(
                ref Unsafe.Add(ref _mapped.GetReference(), (nint)i * Unsafe.SizeOf<T>()));
        }
    }

    /// <summary>Mutable element access (non-const operator[]).</summary>
    public ref T At(int i)
    {
        Debug.Assert(!_fixed);
        if ((uint)i >= (uint)_size || _objs is null)
        {
            ThrowIndexOutOfRange();
        }
        return ref _objs![i];
    }

    public T Front
    {
        get
        {
            Debug.Assert(_size != 0);
            return this[0];
        }
    }

    public T Back
    {
        get
        {
            Debug.Assert(_size != 0);
            return this[_size - 1];
        }
    }

    public ref T BackRef => ref At(_size - 1);

    /// <summary>Mutable span over the elements (owned vectors only).</summary>
    public Span<T> AsSpan()
    {
        Debug.Assert(!_fixed);
        return _objs is null ? Span<T>.Empty : _objs.AsSpan(0, _size);
    }

    /// <summary>
    /// Read-only span over the elements. For mapped data with T larger than a
    /// byte the span may be unaligned (supported on x64 and ARM64).
    /// </summary>
    public ReadOnlySpan<T> AsReadOnlySpan()
    {
        if (_objs is not null)
        {
            return new ReadOnlySpan<T>(_objs, 0, _size);
        }
        if (_size == 0)
        {
            return ReadOnlySpan<T>.Empty;
        }
        return MemoryMarshal.CreateReadOnlySpan(ref Unsafe.As<byte, T>(ref _mapped.GetReference()), _size);
    }

    public int Size => _size;

    public int Capacity => _capacity;

    public bool Fixed => _fixed;

    public bool Empty => _size == 0;

    public long TotalSize => (long)Unsafe.SizeOf<T>() * _size;

    public long IoSize => sizeof(ulong) + ((TotalSize + 7) & ~7L);

    public void Clear()
    {
        _objs = null;
        _mapped = default;
        _size = 0;
        _capacity = 0;
        _fixed = false;
    }

    public void Swap(Vector<T> rhs)
    {
        (_objs, rhs._objs) = (rhs._objs, _objs);
        (_mapped, rhs._mapped) = (rhs._mapped, _mapped);
        (_size, rhs._size) = (rhs._size, _size);
        (_capacity, rhs._capacity) = (rhs._capacity, _capacity);
        (_fixed, rhs._fixed) = (rhs._fixed, _fixed);
    }

    /// <summary>
    /// Maximum number of elements. (C++: SIZE_MAX / sizeof(T); .NET arrays are
    /// limited to int indices.)
    /// </summary>
    public static int MaxSize => int.MaxValue / Unsafe.SizeOf<T>();

    private void MapInternal(Mapper mapper)
    {
        ulong totalSize = mapper.Map<ulong>();
        MarisaThrow.RuntimeErrorIf(totalSize > (ulong)long.MaxValue);
        MarisaThrow.RuntimeErrorIf((totalSize % (ulong)Unsafe.SizeOf<T>()) != 0);
        ulong size = totalSize / (ulong)Unsafe.SizeOf<T>();
        MarisaThrow.RuntimeErrorIf(size > int.MaxValue);
        _mapped = mapper.MapArray<T>((long)size);
        mapper.Seek((long)((8 - (totalSize % 8)) % 8));
        _size = (int)size;
        Fix();
    }

    private void ReadInternal(Reader reader)
    {
        ulong totalSize = reader.Read<ulong>();
        MarisaThrow.RuntimeErrorIf(totalSize > (ulong)long.MaxValue);
        MarisaThrow.RuntimeErrorIf((totalSize % (ulong)Unsafe.SizeOf<T>()) != 0);
        ulong size = totalSize / (ulong)Unsafe.SizeOf<T>();
        MarisaThrow.RuntimeErrorIf(size > (ulong)MaxSize);
        Resize((int)size);
        reader.Read(AsSpan());
        reader.Seek((long)((8 - (totalSize % 8)) % 8));
    }

    private void WriteInternal(Writer writer)
    {
        writer.Write((ulong)TotalSize);
        writer.Write(AsReadOnlySpan());
        writer.Seek((8 - (TotalSize % 8)) % 8);
    }

    // Copies current elements to new buffer of size `newCapacity`.
    // Requires `newCapacity >= _size`.
    private void Realloc(int newCapacity)
    {
        Debug.Assert(newCapacity >= _size);
        Debug.Assert(newCapacity <= MaxSize);

        var newObjs = new T[newCapacity];
        AsReadOnlySpan().CopyTo(newObjs);

        _objs = newObjs;
        _mapped = default;
        _capacity = newCapacity;
    }

    // Requires the vector to be empty.
    private void CopyInit(T[] src, int size, int capacity)
    {
        Debug.Assert(_size == 0);

        var newObjs = new T[capacity];
        Array.Copy(src, newObjs, size);

        _objs = newObjs;
        _size = size;
        _capacity = capacity;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowIndexOutOfRange() => throw new IndexOutOfRangeException();
}
