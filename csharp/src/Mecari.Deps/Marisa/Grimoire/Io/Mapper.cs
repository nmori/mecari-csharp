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

// C# port of marisa-trie 0.3.1 lib/marisa/grimoire/io/mapper.h/.cc.

using System.Buffers;
using System.IO.MemoryMappedFiles;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Mecari.Deps.Marisa.Grimoire;

/// <summary>
/// A region of mapped memory: either an offset into a managed byte array, or
/// (when <see cref="Array"/> is null) an absolute address of pinned/native
/// memory that is kept alive by the owning <see cref="Mapper"/>.
/// </summary>
internal readonly struct MappedRegion
{
    public MappedRegion(byte[]? array, nint offsetOrAddress)
    {
        Array = array;
        OffsetOrAddress = offsetOrAddress;
    }

    public byte[]? Array { get; }

    public nint OffsetOrAddress { get; }

    /// <summary>Returns a reference to the first byte of the region.</summary>
    public unsafe ref byte GetReference() =>
        ref Array is not null
            ? ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(Array), OffsetOrAddress)
            : ref Unsafe.AsRef<byte>((void*)OffsetOrAddress);
}

/// <summary>
/// Maps serialized data without copying. The source is either a
/// <see cref="ReadOnlyMemory{T}"/> (array-backed memory is used directly;
/// other memory is pinned for the lifetime of the mapper) or a memory-mapped
/// file. Mapped data may be unaligned; all reads are unaligned-safe.
/// </summary>
internal sealed class Mapper : IDisposable
{
    private byte[]? _array;
    private nint _base;  // Array offset, or absolute address if _array is null.
    private long _pos;
    private long _avail;
    private bool _isOpen;
    private MemoryHandle _pin;
    private bool _pinned;
    private MemoryMappedFile? _file;
    private MemoryMappedViewAccessor? _view;
    private bool _acquired;

    public void Open(string filename, MapFlags flags = MapFlags.None)
    {
        MarisaThrow.InvalidArgumentIf(filename is null);

        var temp = new Mapper();
        temp.OpenFile(filename!, flags);
        Swap(temp);
        temp.Dispose();
    }

    public void Open(ReadOnlyMemory<byte> memory)
    {
        var temp = new Mapper();
        temp.OpenMemory(memory);
        Swap(temp);
        temp.Dispose();
    }

    /// <summary>Maps one object of type T (copied out, unaligned-safe).</summary>
    public T Map<T>()
        where T : unmanaged
    {
        MappedRegion region = MapData(Unsafe.SizeOf<T>());
        return Unsafe.ReadUnaligned<T>(ref region.GetReference());
    }

    /// <summary>Maps <paramref name="numObjs"/> objects of type T.</summary>
    public MappedRegion MapArray<T>(long numObjs)
        where T : struct
    {
        MarisaThrow.InvalidArgumentIf(numObjs < 0 || numObjs > (long.MaxValue / Unsafe.SizeOf<T>()));
        return MapData(Unsafe.SizeOf<T>() * numObjs);
    }

    public void Seek(long size)
    {
        MarisaThrow.LogicErrorIf(!IsOpen);
        MarisaThrow.RuntimeErrorIf(size > _avail);

        MapData(size);
    }

    public bool IsOpen => _isOpen;

    public void Clear()
    {
        var temp = new Mapper();
        Swap(temp);
        temp.Dispose();
    }

    public void Swap(Mapper rhs)
    {
        (_array, rhs._array) = (rhs._array, _array);
        (_base, rhs._base) = (rhs._base, _base);
        (_pos, rhs._pos) = (rhs._pos, _pos);
        (_avail, rhs._avail) = (rhs._avail, _avail);
        (_isOpen, rhs._isOpen) = (rhs._isOpen, _isOpen);
        (_pin, rhs._pin) = (rhs._pin, _pin);
        (_pinned, rhs._pinned) = (rhs._pinned, _pinned);
        (_file, rhs._file) = (rhs._file, _file);
        (_view, rhs._view) = (rhs._view, _view);
        (_acquired, rhs._acquired) = (rhs._acquired, _acquired);
    }

    public void Dispose()
    {
        if (_acquired)
        {
            _view!.SafeMemoryMappedViewHandle.ReleasePointer();
            _acquired = false;
        }
        _view?.Dispose();
        _view = null;
        _file?.Dispose();
        _file = null;
        if (_pinned)
        {
            _pin.Dispose();
            _pinned = false;
        }
        _array = null;
        _base = 0;
        _pos = 0;
        _avail = 0;
        _isOpen = false;
    }

    private MappedRegion MapData(long size)
    {
        MarisaThrow.LogicErrorIf(!IsOpen);
        MarisaThrow.RuntimeErrorIf(size > _avail);

        var region = new MappedRegion(_array, _base + (nint)_pos);
        _pos += size;
        _avail -= size;
        return region;
    }

    private unsafe void OpenFile(string filename, MapFlags flags)
    {
        var info = new FileInfo(filename);
        if (!info.Exists)
        {
            throw new FileNotFoundException("MARISA: failed to open file", filename);
        }
        long size = info.Length;
        _isOpen = true;
        if (size == 0)
        {
            // Empty files cannot be memory-mapped; treat them as empty memory.
            _array = System.Array.Empty<byte>();
            return;
        }
        _file = MemoryMappedFile.CreateFromFile(filename, FileMode.Open, null, 0, MemoryMappedFileAccess.Read);
        _view = _file.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
        byte* ptr = null;
        _view.SafeMemoryMappedViewHandle.AcquirePointer(ref ptr);
        _acquired = true;
        _base = (nint)(ptr + _view.PointerOffset);
        _avail = size;
        if ((flags & MapFlags.Populate) != 0)
        {
            // Touch every page to populate the mapping (MAP_POPULATE).
            byte sum = 0;
            for (long i = 0; i < size; i += 4096)
            {
                sum ^= ((byte*)_base)[i];
            }
            GC.KeepAlive(sum);
        }
    }

    private unsafe void OpenMemory(ReadOnlyMemory<byte> memory)
    {
        _isOpen = true;
        _avail = memory.Length;
        if (MemoryMarshal.TryGetArray(memory, out ArraySegment<byte> segment) && segment.Array is not null)
        {
            _array = segment.Array;
            _base = segment.Offset;
            return;
        }
        if (memory.IsEmpty)
        {
            _array = System.Array.Empty<byte>();
            return;
        }
        _pin = memory.Pin();
        _pinned = true;
        _base = (nint)_pin.Pointer;
    }
}
