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

// Wrapper of ICU's unorm2.h (icu::Normalizer2 C API). The singleton instances
// returned by ICU are immutable and thread-safe.

using System.Text;

namespace Mecari.Deps.Icu;

/// <summary>ICU <c>UNormalizer2</c> (NFC/NFD/NFKC/NFKD/NFKC_Casefold). Thread-safe.</summary>
public sealed unsafe class Normalizer2
{
    private static readonly Lazy<Normalizer2> s_nfc = new(() => Get(IcuNative.unorm2_getNFCInstance, "NFC"));
    private static readonly Lazy<Normalizer2> s_nfd = new(() => Get(IcuNative.unorm2_getNFDInstance, "NFD"));
    private static readonly Lazy<Normalizer2> s_nfkc = new(() => Get(IcuNative.unorm2_getNFKCInstance, "NFKC"));
    private static readonly Lazy<Normalizer2> s_nfkd = new(() => Get(IcuNative.unorm2_getNFKDInstance, "NFKD"));
    private static readonly Lazy<Normalizer2> s_nfkcCasefold =
        new(() => Get(IcuNative.unorm2_getNFKCCasefoldInstance, "NFKC_Casefold"));

    private readonly nint _handle;

    private Normalizer2(nint handle, string name)
    {
        _handle = handle;
        Name = name;
    }

    /// <summary>unorm2_getNFCInstance.</summary>
    public static Normalizer2 Nfc => s_nfc.Value;

    /// <summary>unorm2_getNFDInstance.</summary>
    public static Normalizer2 Nfd => s_nfd.Value;

    /// <summary>unorm2_getNFKCInstance.</summary>
    public static Normalizer2 Nfkc => s_nfkc.Value;

    /// <summary>unorm2_getNFKDInstance.</summary>
    public static Normalizer2 Nfkd => s_nfkd.Value;

    /// <summary>unorm2_getNFKCCasefoldInstance.</summary>
    public static Normalizer2 NfkcCasefold => s_nfkcCasefold.Value;

    /// <summary>"NFC", "NFD", "NFKC", "NFKD" or "NFKC_Casefold".</summary>
    public string Name { get; }

    /// <summary>unorm2_normalize.</summary>
    public string Normalize(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty)
        {
            return "";
        }
        int capacity = text.Length + (text.Length >> 1) + 16;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            char[] buffer = new char[capacity];
            UErrorCode error = UErrorCode.ZeroError;
            int length;
            fixed (char* src = text)
            fixed (char* dest = buffer)
            {
                length = IcuNative.unorm2_normalize(_handle, src, text.Length, dest, buffer.Length, &error);
            }
            if (error == UErrorCode.BufferOverflowError)
            {
                capacity = length;
                continue;
            }
            Icu.ThrowIfFailure(error, "unorm2_normalize");
            return new string(buffer, 0, length);
        }
        throw new IcuException(UErrorCode.BufferOverflowError, "unorm2_normalize: buffer overflow");
    }

    /// <summary>Normalizes well-formed UTF-8 text (converted through UTF-16).</summary>
    public byte[] NormalizeUtf8(ReadOnlySpan<byte> utf8)
    {
        return Encoding.UTF8.GetBytes(Normalize(Encoding.UTF8.GetString(utf8)));
    }

    /// <summary>unorm2_isNormalized.</summary>
    public bool IsNormalized(ReadOnlySpan<char> text)
    {
        UErrorCode error = UErrorCode.ZeroError;
        sbyte result;
        fixed (char* src = text)
        {
            result = IcuNative.unorm2_isNormalized(_handle, src, text.Length, &error);
        }
        Icu.ThrowIfFailure(error, "unorm2_isNormalized");
        return result != 0;
    }

    /// <summary>unorm2_quickCheck.</summary>
    public UNormalizationCheckResult QuickCheck(ReadOnlySpan<char> text)
    {
        UErrorCode error = UErrorCode.ZeroError;
        int result;
        fixed (char* src = text)
        {
            result = IcuNative.unorm2_quickCheck(_handle, src, text.Length, &error);
        }
        Icu.ThrowIfFailure(error, "unorm2_quickCheck");
        return (UNormalizationCheckResult)result;
    }

    /// <summary>unorm2_spanQuickCheckYes: length of the normalized prefix (UTF-16 units).</summary>
    public int SpanQuickCheckYes(ReadOnlySpan<char> text)
    {
        UErrorCode error = UErrorCode.ZeroError;
        int result;
        fixed (char* src = text)
        {
            result = IcuNative.unorm2_spanQuickCheckYes(_handle, src, text.Length, &error);
        }
        Icu.ThrowIfFailure(error, "unorm2_spanQuickCheckYes");
        return result;
    }

    /// <summary>unorm2_hasBoundaryBefore.</summary>
    public bool HasBoundaryBefore(int c) => IcuNative.unorm2_hasBoundaryBefore(_handle, c) != 0;

    /// <summary>unorm2_hasBoundaryAfter.</summary>
    public bool HasBoundaryAfter(int c) => IcuNative.unorm2_hasBoundaryAfter(_handle, c) != 0;

    /// <summary>unorm2_isInert.</summary>
    public bool IsInert(int c) => IcuNative.unorm2_isInert(_handle, c) != 0;

    /// <summary>unorm2_getDecomposition; null if <paramref name="c"/> has no decomposition mapping.</summary>
    public string? GetDecomposition(int c) => GetDecomposition(c, raw: false);

    /// <summary>unorm2_getRawDecomposition; null if <paramref name="c"/> has no raw mapping.</summary>
    public string? GetRawDecomposition(int c) => GetDecomposition(c, raw: true);

    /// <summary>unorm2_composePair; negative if the pair does not compose.</summary>
    public int ComposePair(int a, int b) => IcuNative.unorm2_composePair(_handle, a, b);

    /// <summary>unorm2_getCombiningClass.</summary>
    public byte GetCombiningClass(int c) => IcuNative.unorm2_getCombiningClass(_handle, c);

    private string? GetDecomposition(int c, bool raw)
    {
        char* buffer = stackalloc char[32];
        UErrorCode error = UErrorCode.ZeroError;
        int length = raw
            ? IcuNative.unorm2_getRawDecomposition(_handle, c, buffer, 32, &error)
            : IcuNative.unorm2_getDecomposition(_handle, c, buffer, 32, &error);
        if (length < 0)
        {
            return null;
        }
        Icu.ThrowIfFailure(error, raw ? "unorm2_getRawDecomposition" : "unorm2_getDecomposition");
        return new string(buffer, 0, length);
    }

    private static Normalizer2 Get(delegate* unmanaged[Cdecl]<UErrorCode*, nint> getter, string name)
    {
        UErrorCode error = UErrorCode.ZeroError;
        nint handle = getter(&error);
        Icu.ThrowIfFailure(error, $"unorm2_get{name}Instance");
        return new Normalizer2(handle, name);
    }
}
