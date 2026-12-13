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


// C# port of mecari/foreign_script/romaji_to_hiragana_pron.h/.cc.

using System.Text;

namespace Mecari.ForeignScript;

public enum DoubleVowelElongation
{
    FinalAndInitialOnly,
    All,
    None,
}

public sealed record RomajiToHiraganaPronOptions
{
    /// <summary>How to handle ASCII double vowels (aa, uu, ii, ee, oo) elongation.</summary>
    public DoubleVowelElongation DoubleVowelElongation { get; init; } = DoubleVowelElongation.FinalAndInitialOnly;

    /// <summary>If true, allows geminating 'r' (e.g. "perri" -> "ぺっり").</summary>
    public bool AllowRGemination { get; init; }

    /// <summary>If true, supports "zwi" -> "ずぃ" conversion.</summary>
    public bool SupportZwi { get; init; }

    /// <summary>If true, supports 'x' followed by a vowel to produce a small vowel.</summary>
    public bool SupportXSmallVowels { get; init; }

    /// <summary>If false, "oh" is never treated as "おー".</summary>
    public bool SupportOhElongation { get; init; } = true;

    public static readonly RomajiToHiraganaPronOptions Default = new();
}

/// <summary>
/// Produces Hiragana pronunciation of the given Romaji.
///
/// Supported romaji formats:
///
/// * Hepburn
///   https://en.wikipedia.org/wiki/Hepburn_romanization
///
/// * Nihon-shiki
///   https://en.wikipedia.org/wiki/Nihon-shiki_romanization
///
/// * Kunrei-shiki
///   https://en.wikipedia.org/wiki/Kunrei-shiki_romanization
///
/// * Wāpuro rōmaji: partial support (see below).
///   https://en.wikipedia.org/wiki/W%C4%81puro_r%C5%8Dmaji
///
///   Supported:
///
///   * `jy[auo]` → じ[ゃゅょ].
///   * `l` is treated the same as `r`.
///
///   Supported but may be removed in the future:
///
///   * `v[aiueo]` → ゔ[ぁぃぇぉ].
///   * `cy[aiueo]` → ち[ゃぃゅぇょ]
///   * `(t|d)h[aiueo]` → (て|で)[ゃぃゅぇょ]
///   * `(t|d)w[aiueo]` → (と|ど)[ぁぃぅぇぉ]
///   * `(qw?|kw|gw)[aiueo]` → (く|ぐ)[ぁぃぅぇぉ]
///   * `qy[aiueo]` → (く|ぐ)[ぁぃぅぇぉ]
///
///   Intentionally **unsupported**:
///
///   * The usage of `l` to indicate small kana, such as `teli` → てぃ,
///     `ltu` → っ.
///     Similar usage of `x` is only supported when `support_x_small_vowels` is
///     true.
///
///   * `nn` → ん
///
/// Requires:
///   Input characters with circumflex (Â) or macron (Ō) must be NFC-normalized.
///
/// Outputs:
///
/// * Uses modern transcription of we/wi → うぇ/うぃ (instead of ゑ/ゐ).
///
/// * Preserves the Nihon-shiki Yotsugana distinction.
///   https://en.wikipedia.org/wiki/Yotsugana
/// </summary>
public static class RomajiToHiraganaPron
{
    /// <summary>C++ <c>RomajiToHiraganaPron</c>. Returns null when the input is not romaji.</summary>
    public static byte[]? Convert(ReadOnlySpan<byte> input, RomajiToHiraganaPronOptions? options = null) =>
        new Converter(input.ToArray(), options ?? RomajiToHiraganaPronOptions.Default).Convert();

    /// <inheritdoc cref="Convert(ReadOnlySpan{byte}, RomajiToHiraganaPronOptions?)"/>
    public static string? Convert(string input, RomajiToHiraganaPronOptions? options = null) =>
        Convert(Encoding.UTF8.GetBytes(input), options) is { } r ? Encoding.UTF8.GetString(r) : null;

    // Mora group
    private enum MGrp { VOWEL = 0, K, G, S, Z, T, D, N, H, B, P, M, R }

    // Vowel within a mora group
    private enum Vowel { A = 0, I, U, E, O }

    private const int NumVowels = 5;

    private const int MoraSize = 3;

    private static ReadOnlySpan<byte> HiraganaData =>
        "あいうえお"u8 +   // MGrp::VOWEL
        "かきくけこ"u8 +   // MGrp::K
        "がぎぐげご"u8 +   // MGrp::G
        "さしすせそ"u8 +   // MGrp::S
        "ざじずぜぞ"u8 +   // MGrp::Z
        "たちつてと"u8 +   // MGrp::T
        "だぢづでど"u8 +   // MGrp::D
        "なにぬねの"u8 +   // MGrp::N
        "はひふへほ"u8 +   // MGrp::H
        "ばびぶべぼ"u8 +   // MGrp::B
        "ぱぴぷぺぽ"u8 +   // MGrp::P
        "まみむめも"u8 +   // MGrp::M
        "らりるれろ"u8;    // MGrp::R

    private static ReadOnlySpan<byte> Mora(MGrp group, Vowel vowel) =>
        HiraganaData.Slice(MoraSize * (NumVowels * (int)group + (int)vowel), MoraSize);

    private enum Small { A = 0, I, U, E, O, YA, YU, YO }

    private static ReadOnlySpan<byte> SmallData => "ぁぃぅぇぉゃゅょ"u8;

    private static ReadOnlySpan<byte> SmallStr(Small s) => SmallData.Slice((int)s * MoraSize, MoraSize);

    private static Small ToSmall(Vowel vowel) => (Small)vowel;

    private static Small ToSmallYoon(Vowel vowel) => vowel switch
    {
        Vowel.A => Small.YA,
        Vowel.U => Small.YU,
        Vowel.O => Small.YO,
        _ => (Small)vowel,
    };

    private readonly record struct MGrpAndVowel(MGrp Group = MGrp.VOWEL, Vowel Vowel = Vowel.I)
    {
        public bool HasValue => Group != MGrp.VOWEL;
    }

    private sealed record LetterProps
    {
        // A repetition of this letter geminates (っ), e.g. "bb" in Abba → あっば.
        public bool Gmn { get; init; }

        // A consonant before which "おー" can be written as "oh" (ō).
        public bool Oh { get; init; }

        // Pronounce as this consonant group when followed by a vowel (see `Mora`).
        public MGrpAndVowel V { get; init; } = new();

        // If true, uses small kana for the vowel, except `v.vowel`.
        // E.g. fa ふぁ, but fu ふ.
        public bool VSmall { get; init; }

        // If true, uses yoon with small kana, e.g. ju じゅ.
        public bool VYoon { get; init; }

        // Pronounce as this mora + small kana when followed by y[aiueo].
        public MGrpAndVowel Y { get; init; } = new();

        // If true, pronounce y-suffix as ゃぃゅぇょ (ぁぃぅぇぉ otherwise).
        public bool YYoon { get; init; } = true;

        // Romanized as this mora + small kana when followed by h[aiueo].
        // Uses small kana yoon (ゃぃゅぇょ) except for `h.vowel`.
        public MGrpAndVowel H { get; init; } = new();

        // Romanized as this mora + small kana when followed by h[aiueo].
        // Always uses non-yoon small kana (ぁぃぅぇぉ).
        public MGrpAndVowel W { get; init; } = new();
    }

    // ASCII letter property table used during conversion.
    private static readonly LetterProps[] Props =
    [
        /*a*/ new LetterProps(),
        /*b*/ new LetterProps { Gmn = true, Oh = true, V = new(MGrp.B), Y = new(MGrp.B) },
        /*c*/ new LetterProps { Gmn = true, Oh = true, V = new(MGrp.K), Y = new(MGrp.T), H = new(MGrp.T) },
        /*d*/
        new LetterProps
        {
            Gmn = true,
            Oh = true,
            V = new(MGrp.D),
            Y = new(MGrp.D),
            H = new(MGrp.D, Vowel.E),
            W = new(MGrp.D, Vowel.O),
        },
        /*e*/ new LetterProps(),
        /*f*/
        new LetterProps
        {
            Gmn = true,
            Oh = true,
            V = new(MGrp.H, Vowel.U),
            VSmall = true,
            Y = new(MGrp.H, Vowel.U),
        },
        /*g*/
        new LetterProps
        {
            Gmn = true,
            Oh = true,
            V = new(MGrp.G),
            Y = new(MGrp.G),
            W = new(MGrp.G, Vowel.U),
        },
        /*h*/ new LetterProps { Gmn = true, Oh = true, V = new(MGrp.H), Y = new(MGrp.H) },
        /*i*/ new LetterProps(),
        /*j*/
        new LetterProps
        {
            Gmn = true,
            Oh = true,
            V = new(MGrp.Z),
            VSmall = true,
            VYoon = true,
            Y = new(MGrp.Z),
        },
        /*k*/
        new LetterProps
        {
            Gmn = true,
            Oh = true,
            V = new(MGrp.K),
            Y = new(MGrp.K),
            W = new(MGrp.K, Vowel.U),
        },
        /*l*/ new LetterProps { Oh = true, V = new(MGrp.R), Y = new(MGrp.R) },
        /*m*/ new LetterProps { Gmn = true, Oh = true, V = new(MGrp.M), Y = new(MGrp.M) },
        /*n (special: n by itself)*/ new LetterProps { Oh = true, V = new(MGrp.N), Y = new(MGrp.N) },
        /*o*/ new LetterProps(),
        /*p*/ new LetterProps { Gmn = true, Oh = true, V = new(MGrp.P), Y = new(MGrp.P) },
        /*q*/
        new LetterProps
        {
            Oh = true,
            V = new(MGrp.K, Vowel.U),
            VSmall = true,
            Y = new(MGrp.K, Vowel.U),
            W = new(MGrp.K, Vowel.U),
        },
        /*r*/ new LetterProps { Oh = true, V = new(MGrp.R), Y = new(MGrp.R) },
        /*s*/
        new LetterProps
        {
            Gmn = true,
            Oh = true,
            V = new(MGrp.S),
            Y = new(MGrp.S),
            H = new(MGrp.S),
            W = new(MGrp.S, Vowel.U),
        },
        /*t (special: ts[aiueo])*/
        new LetterProps
        {
            Gmn = true,
            Oh = true,
            V = new(MGrp.T),
            Y = new(MGrp.T),
            H = new(MGrp.T, Vowel.E),
            W = new(MGrp.T, Vowel.O),
        },
        /*u*/ new LetterProps(),
        /*v (special)*/ new LetterProps { Gmn = true, Oh = true },
        /*w (special)*/ new LetterProps { Gmn = true, Oh = true },
        /*x*/ new LetterProps(),
        /*y (special)*/ new LetterProps(),
        /*z*/ new LetterProps { Gmn = true, Oh = true, V = new(MGrp.Z), Y = new(MGrp.Z) },
    ];

    private static readonly LetterProps DefaultProps = new();

    private static LetterProps GetProps(byte c) => c < 'a' || c > 'z' ? DefaultProps : Props[c - 'a'];

    private static byte AsciiToLower(byte c) => c >= 'A' && c <= 'Z' ? (byte)(c + ('a' - 'A')) : c;

    // Value type: copies are independent, as in C++.
    private struct RemainingInput
    {
        private readonly byte[] _input;
        private int _pos;
        private byte _cur;

        public RemainingInput(byte[] input)
        {
            _input = input;
            _pos = 0;
            _cur = 0;
            SetCur();
        }

        public readonly byte Peek() => _cur;

        public readonly byte Peek(int n) =>
            _input.Length - _pos >= n ? AsciiToLower(_input[_pos + n - 1]) : (byte)0;

        public readonly bool AtInputStart() => _pos == 0;

        public byte Consume()
        {
            byte result = _cur;
            if (Empty()) return 0;
            Skip(1);
            return result;
        }

        public void Skip(int n = 1)
        {
            _pos += n;
            SetCur();
        }

        public readonly bool Empty() => _pos >= _input.Length;

        private void SetCur()
        {
            _cur = Empty() ? (byte)0 : AsciiToLower(_input[_pos]);
        }
    }

    private readonly record struct ParsedVowel(Vowel Value, bool Elongated);

    private sealed class Converter
    {
        private RemainingInput _rest;
        private readonly RomajiToHiraganaPronOptions _options;
        private readonly List<byte> _out = new(32 * 3);
        private bool _geminateNext;

        public Converter(byte[] input, RomajiToHiraganaPronOptions options)
        {
            _rest = new RemainingInput(input);
            _options = options;
        }

        public byte[]? Convert()
        {
            while (Step())
            {
            }
            if (!Finished()) return null;
            return Result();
        }

        private bool Step()
        {
            RemainingInput r = _rest;
            // 3 identical consecutive chars => not romaji.
            if (r.Peek() == r.Peek(2) && r.Peek() == r.Peek(3)) return false;

            if (ConsumeVowel(r) is { } p0)
            {
                Emit(p0.Value, p0.Elongated);
                return true;
            }

            byte c = r.Consume();
            LetterProps props = GetProps(c);

            // Parse a geminate, such as "bb" in "Abba".
            if ((props.Gmn || (c == 'r' && _options.AllowRGemination)) && r.Peek() == c)
            {
                _geminateNext = true;
                _rest = r;
                return true;
            }

            // General cases:
            if (props.V.HasValue)
            {
                // Consonant + vowel.
                if (ConsumeVowel(r) is { } p)
                {
                    if (!props.VSmall || p.Value == props.V.Vowel)
                    {
                        Emit(props.V.Group, p.Value, p.Elongated);
                    }
                    else
                    {
                        Emit(props.V.Group, props.V.Vowel,
                             props.VYoon ? ToSmallYoon(p.Value) : ToSmall(p.Value), p.Elongated);
                    }
                    return true;
                }
            }
            if (props.Y.HasValue)
            {
                // Consonant + y + vowel.
                if (ConsumeVowelAfter((byte)'y', r) is { } p)
                {
                    Emit(props.Y.Group, props.Y.Vowel,
                         props.YYoon ? ToSmallYoon(p.Value) : ToSmall(p.Value), p.Elongated);
                    return true;
                }
            }
            if (props.H.HasValue)
            {
                // Consonant + h + vowel.
                if (ConsumeVowelAfter((byte)'h', r) is { } p)
                {
                    if (p.Value == props.H.Vowel)
                    {
                        Emit(props.H.Group, props.H.Vowel, p.Elongated);
                    }
                    else
                    {
                        Emit(props.H.Group, props.H.Vowel, ToSmallYoon(p.Value), p.Elongated);
                    }
                    return true;
                }
            }
            if (props.W.HasValue || (c == 'z' && _options.SupportZwi))
            {
                // Consonant + w + vowel.
                if (ConsumeVowelAfter((byte)'w', r) is { } p)
                {
                    if (c == 'z' && _options.SupportZwi)
                    {
                        Emit(MGrp.Z, Vowel.U, ToSmall(p.Value), p.Elongated);
                    }
                    else
                    {
                        Emit(props.W.Group, props.W.Vowel, ToSmall(p.Value), p.Elongated);
                    }
                    return true;
                }
            }

            // Special cases:
            switch ((char)c)
            {
                case 'n':
                    Emit("ん"u8);
                    _rest = r;
                    return true;
                case 't':
                {
                    if (ConsumeVowelAfter((byte)'s', r) is { } p)
                    {
                        if (p.Value == Vowel.U)
                        {
                            Emit(MGrp.T, Vowel.U, p.Elongated);
                        }
                        else
                        {
                            Emit(MGrp.T, Vowel.U, ToSmall(p.Value), p.Elongated);
                        }
                        return true;
                    }
                    return false;
                }
                case 'y':
                {
                    if (ParseVowel(r) is { } result)
                    {
                        (ParsedVowel p, RemainingInput rest) = result;
                        switch (p.Value)
                        {
                            case Vowel.A: Emit("や"u8, p.Elongated); break;
                            case Vowel.U: Emit("ゆ"u8, p.Elongated); break;
                            case Vowel.O: Emit("よ"u8, p.Elongated); break;
                            case Vowel.E: Emit("いぇ"u8, p.Elongated); break;
                            case Vowel.I: return false;
                        }
                        _rest = rest;
                        return true;
                    }
                    return false;
                }
                case 'v':
                {
                    if (ConsumeVowel(r) is { } p)
                    {
                        EmitGeminatable("ゔ"u8);
                        if (p.Value != Vowel.U) Emit(ToSmall(p.Value));
                        if (p.Elongated) Elongate();
                    }
                    else if (ConsumeVowelAfter((byte)'y', r) is { } p2)
                    {
                        EmitGeminatable("ゔ"u8);
                        Emit(ToSmallYoon(p2.Value), p2.Elongated);
                    }
                    else
                    {
                        return false;
                    }
                    return true;
                }
                case 'x':
                {
                    if (_options.SupportXSmallVowels)
                    {
                        if (r.Peek() == 'y')
                        {
                            RemainingInput rY = r;
                            rY.Skip();
                            if (ConsumeVowel(rY) is { } py)
                            {
                                Emit(ToSmallYoon(py.Value));
                                if (py.Elongated) Elongate();
                                return true;
                            }
                        }
                        if (ConsumeVowel(r) is { } p)
                        {
                            Emit(ToSmall(p.Value));
                            if (p.Elongated) Elongate();
                            return true;
                        }
                        return false;
                    }
                    return false;
                }
                case 'w':
                {
                    if (ConsumeVowel(r) is { } p)
                    {
                        switch (p.Value)
                        {
                            case Vowel.A: Emit("わ"u8, p.Elongated); break;
                            case Vowel.I: Emit("うぃ"u8, p.Elongated); break;
                            case Vowel.U: Emit("う"u8, p.Elongated); break;
                            case Vowel.E: Emit("うぇ"u8, p.Elongated); break;
                            case Vowel.O: Emit("を"u8, p.Elongated); break;
                        }
                        return true;
                    }
                    return false;
                }
                default:
                    return false;
            }
        }

        // Parses a vowel with optional elongation, such as "oo", "ū".
        private (ParsedVowel, RemainingInput)? ParseVowel(RemainingInput r)
        {
            bool isInitial = r.AtInputStart();
            byte c = r.Consume();

            (ParsedVowel, RemainingInput) Result(Vowel vowel, bool elongated)
            {
                if (elongated) r.Skip();
                return (new ParsedVowel(vowel, elongated), r);
            }

            bool ShouldElongate()
            {
                if (r.Peek() != c) return false;
                bool isFinal = r.Peek(2) == 0;
                return _options.DoubleVowelElongation switch
                {
                    DoubleVowelElongation.All => true,
                    DoubleVowelElongation.None => false,
                    DoubleVowelElongation.FinalAndInitialOnly => isInitial || isFinal,
                    _ => false,
                };
            }

            switch (c)
            {
                case (byte)'a': return Result(Vowel.A, ShouldElongate());
                case (byte)'i': return Result(Vowel.I, ShouldElongate());
                case (byte)'u': return Result(Vowel.U, ShouldElongate());
                case (byte)'e': return Result(Vowel.E, ShouldElongate());
                case (byte)'o':
                    return Result(
                        Vowel.O,
                        ShouldElongate() ||
                            (_options.SupportOhElongation && r.Peek() == 'h' &&
                             (r.Peek(2) == 0 || GetProps(r.Peek(2)).Oh)));
                // "ÂâÎîÛûÊêÔô"
                case 0xC3:
                    switch (r.Peek())
                    {
                        case 0x82: case 0xA2: return Result(Vowel.A, true);  // Ââ
                        case 0x8E: case 0xAE: return Result(Vowel.I, true);  // Îî
                        case 0x9B: case 0xBB: return Result(Vowel.U, true);  // Ûû
                        case 0x8A: case 0xAA: return Result(Vowel.E, true);  // Êê
                        case 0x94: case 0xB4: return Result(Vowel.O, true);  // Ôô
                        default: return null;
                    }
                // "ĀāĪīŪūĒēŌō"
                case 0xC4:
                    switch (r.Peek())
                    {
                        case 0x80: case 0x81: return Result(Vowel.A, true);  // Āā
                        case 0x92: case 0x93: return Result(Vowel.E, true);  // Ēē
                        case 0xAA: case 0xAB: return Result(Vowel.I, true);  // Īī
                        default: return null;
                    }
                case 0xC5:
                    switch (r.Peek())
                    {
                        case 0x8C: case 0x8D: return Result(Vowel.O, true);  // Ōō
                        case 0xAA: case 0xAB: return Result(Vowel.U, true);  // Ūū
                        default: return null;
                    }
                default: return null;
            }
        }

        private ParsedVowel? ConsumeVowel(RemainingInput r)
        {
            if (ParseVowel(r) is not { } result) return null;
            _rest = result.Item2;
            return result.Item1;
        }

        private ParsedVowel? ConsumeVowelAfter(byte c, RemainingInput r)
        {
            if (r.Consume() != c) return null;
            return ConsumeVowel(r);
        }

        private void Emit(Vowel vowel, bool elongated = false) => Emit(Mora(MGrp.VOWEL, vowel), elongated);

        private void Emit(Small yoon, bool elongated = false) => Emit(SmallStr(yoon), elongated);

        private void Emit(MGrp group, Vowel vowel, bool elongated = false)
        {
            EmitGeminatable(Mora(group, vowel));
            if (elongated) Elongate();
        }

        private void Emit(MGrp group, Vowel vowel, Small small, bool elongated = false)
        {
            Emit(group, vowel);
            Emit(small, elongated);
        }

        private void EmitGeminatable(ReadOnlySpan<byte> s)
        {
            if (_geminateNext)
            {
                _out.AddRange("っ"u8);
                _geminateNext = false;
            }
            Emit(s);
        }

        private void Emit(ReadOnlySpan<byte> s) => _out.AddRange(s);

        private void Emit(ReadOnlySpan<byte> s, bool elongated)
        {
            Emit(s);
            if (elongated) Elongate();
        }

        private void Elongate() => Emit("ー"u8);

        private bool Finished() => _rest.Empty() && !_geminateNext;

        private byte[] Result() => [.. _out];
    }
}
