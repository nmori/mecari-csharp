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


// C# port of mecari/span.h.

namespace Mecari;

public struct Span : IEquatable<Span>
{
    public static Span Build(int beginWs, int begin, int end) => new()
    {
        BeginWs = (uint)beginWs,
        Begin = (uint)begin,
        End = (uint)end,
    };

    public static Span Merge(in Span beginSpan, in Span endSpan) => new()
    {
        BeginWs = beginSpan.BeginWs,
        Begin = beginSpan.Begin,
        End = endSpan.End,
    };

    /// <summary>Begin index, includes leading whitespace.</summary>
    public uint BeginWs;

    /// <summary>Begin index, excludes leading whitespace.</summary>
    public uint Begin;

    /// <summary>Exclusive end index.</summary>
    public uint End;

    /// <summary>Size, including leading whitespaces.</summary>
    public readonly int SizeWs => (int)(End - BeginWs);

    /// <summary>Size, excluding leading whitespaces.</summary>
    public readonly int Size => (int)(End - Begin);

    public readonly bool Found => End != 0;

    public static Span NotFound() => default;

    public readonly override string ToString() => $"{{{BeginWs} {Begin} {End}}}";

    public readonly bool Equals(Span other) => BeginWs == other.BeginWs && Begin == other.Begin && End == other.End;

    public readonly override bool Equals(object? obj) => obj is Span other && Equals(other);

    public readonly override int GetHashCode() => HashCode.Combine(BeginWs, Begin, End);

    public static bool operator ==(Span left, Span right) => left.Equals(right);

    public static bool operator !=(Span left, Span right) => !left.Equals(right);
}
