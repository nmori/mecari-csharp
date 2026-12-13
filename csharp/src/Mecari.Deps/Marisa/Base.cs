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

// C# port of marisa-trie 0.3.1 include/marisa/base.h.

using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Mecari.Deps.Tests")]

namespace Mecari.Deps.Marisa;

// Error handling: marisa-trie 0.3.1 throws standard C++ exceptions. They are
// mapped to .NET exceptions as follows:
//   std::invalid_argument -> ArgumentException
//   std::out_of_range     -> ArgumentOutOfRangeException
//   std::logic_error      -> InvalidOperationException (also std::length_error)
//   std::runtime_error    -> MarisaException (format errors, truncated input)
//   std::system_error     -> the IOException raised by the .NET file API.

/// <summary>
/// Error codes. Kept for compatibility; this library throws exceptions (see
/// the mapping above) rather than reporting codes.
/// </summary>
public enum ErrorCode
{
    // MARISA_OK means that a requested operation has succeeded. In practice, an
    // exception never has MARISA_OK because it is not an error.
    Ok = 0,

    // MARISA_STATE_ERROR means that an object was not ready for a requested
    // operation. For example, an operation to modify a fixed vector throws an
    // exception with MARISA_STATE_ERROR.
    StateError = 1,

    // MARISA_NULL_ERROR means that an invalid nullptr has been given.
    NullError = 2,

    // MARISA_BOUND_ERROR means that an operation has tried to access an out of
    // range address.
    BoundError = 3,

    // MARISA_RANGE_ERROR means that an out of range value has appeared in
    // operation.
    RangeError = 4,

    // MARISA_CODE_ERROR means that an undefined code has appeared in operation.
    CodeError = 5,

    // MARISA_RESET_ERROR means that a smart pointer has tried to reset itself.
    ResetError = 6,

    // MARISA_SIZE_ERROR means that a size has exceeded a library limitation.
    SizeError = 7,

    // MARISA_MEMORY_ERROR means that a memory allocation has failed.
    MemoryError = 8,

    // MARISA_IO_ERROR means that an I/O operation has failed.
    IoError = 9,

    // MARISA_FORMAT_ERROR means that input was in invalid format.
    FormatError = 10,
}

/// <summary>
/// Flags for memory mapping. <see cref="Trie.MMap"/> accepts a combination of
/// these flags.
/// </summary>
[Flags]
public enum MapFlags
{
    None = 0,

    // MARISA_MAP_POPULATE specifies MAP_POPULATE.
    Populate = 1 << 0,
}

// Min/max values, flags and masks for dictionary settings are defined below.
// Please note that unspecified settings will be replaced with the default
// settings. For example, 0 is equivalent to (MARISA_DEFAULT_NUM_TRIES |
// MARISA_DEFAULT_TRIE | MARISA_DEFAULT_TAIL | MARISA_DEFAULT_ORDER).

/// <summary>
/// A dictionary consists of 3 tries in default. Usually more tries make a
/// dictionary space-efficient but time-inefficient.
/// </summary>
public static class NumTries
{
    public const int Min = 0x00001;      // MARISA_MIN_NUM_TRIES
    public const int Max = 0x0007F;      // MARISA_MAX_NUM_TRIES
    public const int Default = 0x00003;  // MARISA_DEFAULT_NUM_TRIES
}

/// <summary>
/// This library uses a cache technique to accelerate search functions. The
/// following enumerated type gives a list of available cache size options. A
/// larger cache enables faster search but takes a more space.
/// </summary>
public enum CacheLevel
{
    Huge = 0x00080,    // MARISA_HUGE_CACHE
    Large = 0x00100,   // MARISA_LARGE_CACHE
    Normal = 0x00200,  // MARISA_NORMAL_CACHE
    Small = 0x00400,   // MARISA_SMALL_CACHE
    Tiny = 0x00800,    // MARISA_TINY_CACHE
    Default = Normal,  // MARISA_DEFAULT_CACHE
}

/// <summary>This library provides 2 kinds of TAIL implementations.</summary>
public enum TailMode
{
    // MARISA_TEXT_TAIL merges last labels as zero-terminated strings. So, it is
    // available if and only if the last labels do not contain a NULL character.
    // If MARISA_TEXT_TAIL is specified and a NULL character exists in the last
    // labels, the setting is automatically switched to MARISA_BINARY_TAIL.
    Text = 0x01000,

    // MARISA_BINARY_TAIL also merges last labels but as byte sequences. It uses
    // a bit vector to detect the end of a sequence, instead of NULL characters.
    // So, MARISA_BINARY_TAIL requires a larger space if the average length of
    // labels is greater than 8.
    Binary = 0x02000,

    Default = Text,
}

/// <summary>
/// The arrangement of nodes affects the time cost of matching and the order of
/// predictive search.
/// </summary>
public enum NodeOrder
{
    // MARISA_LABEL_ORDER arranges nodes in ascending label order.
    // MARISA_LABEL_ORDER is useful if an application needs to predict keys in
    // label order.
    Label = 0x10000,

    // MARISA_WEIGHT_ORDER arranges nodes in descending weight order.
    // MARISA_WEIGHT_ORDER is generally a better choice because it enables faster
    // matching.
    Weight = 0x20000,

    Default = Weight,
}

/// <summary>Masks of the configuration flags (marisa_config_mask).</summary>
public static class ConfigMask
{
    public const int NumTries = 0x0007F;    // MARISA_NUM_TRIES_MASK
    public const int CacheLevel = 0x00F80;  // MARISA_CACHE_LEVEL_MASK
    public const int TailMode = 0x0F000;    // MARISA_TAIL_MODE_MASK
    public const int NodeOrder = 0xF0000;   // MARISA_NODE_ORDER_MASK
    public const int Config = 0xFFFFF;      // MARISA_CONFIG_MASK
}

/// <summary>Constants from base.h.</summary>
public static class MarisaConstants
{
    public const uint InvalidLinkId = uint.MaxValue;        // MARISA_INVALID_LINK_ID
    public const uint InvalidKeyId = uint.MaxValue;         // MARISA_INVALID_KEY_ID
    public const uint InvalidExtra = uint.MaxValue >> 8;    // MARISA_INVALID_EXTRA
}

/// <summary>
/// Thrown where marisa-trie throws std::runtime_error: invalid or truncated
/// input data.
/// </summary>
public sealed class MarisaException : Exception
{
    public MarisaException(string message)
        : base(message)
    {
    }
}

/// <summary>Helpers replacing the MARISA_THROW / MARISA_THROW_IF macros.</summary>
internal static class MarisaThrow
{
    /// <summary>MARISA_THROW_IF(condition, std::invalid_argument).</summary>
    public static void InvalidArgumentIf(bool condition, [CallerArgumentExpression(nameof(condition))] string? expr = null)
    {
        if (condition)
        {
            throw new ArgumentException("MARISA: std::invalid_argument: " + expr);
        }
    }

    /// <summary>MARISA_THROW_IF(condition, std::logic_error).</summary>
    public static void LogicErrorIf(bool condition, [CallerArgumentExpression(nameof(condition))] string? expr = null)
    {
        if (condition)
        {
            throw new InvalidOperationException("MARISA: std::logic_error: " + expr);
        }
    }

    /// <summary>MARISA_THROW_IF(condition, std::length_error).</summary>
    public static void LengthErrorIf(bool condition, [CallerArgumentExpression(nameof(condition))] string? expr = null)
    {
        if (condition)
        {
            throw new InvalidOperationException("MARISA: std::length_error: " + expr);
        }
    }

    /// <summary>MARISA_THROW_IF(condition, std::out_of_range).</summary>
    public static void OutOfRangeIf(bool condition, [CallerArgumentExpression(nameof(condition))] string? expr = null)
    {
        if (condition)
        {
            throw new ArgumentOutOfRangeException(null, "MARISA: std::out_of_range: " + expr);
        }
    }

    /// <summary>MARISA_THROW_IF(condition, std::runtime_error).</summary>
    public static void RuntimeErrorIf(bool condition, [CallerArgumentExpression(nameof(condition))] string? expr = null)
    {
        if (condition)
        {
            throw new MarisaException("MARISA: std::runtime_error: " + expr);
        }
    }

    /// <summary>MARISA_THROW(std::invalid_argument, message).</summary>
    public static ArgumentException InvalidArgument(string message) =>
        new("MARISA: std::invalid_argument: " + message);
}
