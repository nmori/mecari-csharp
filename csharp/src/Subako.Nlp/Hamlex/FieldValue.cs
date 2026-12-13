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

// The C# counterpart of the `std::variant<value_type...>` returned by C++
// `FieldsDecoder<FieldDecoders...>::Decode`: a tagged union over the decoded
// value types of the field decoders (in declaration order). `Index` is the
// zero-based index of the alternative that holds a value; like a
// default-constructed `std::variant`, `default(FieldValue<...>)` holds the
// default value of the first alternative.
//
// Provided for arities 1..4.

using System.Diagnostics.CodeAnalysis;

namespace Subako.Nlp.Hamlex;

public readonly struct FieldValue<T0> : IEquatable<FieldValue<T0>>
{
    private readonly T0 _value0;

    private FieldValue(int index, T0 value0)
    {
        Index = index;
        _value0 = value0;
    }

    // The zero-based index of the alternative holding the value.
    public int Index { get; }

    // Creates a value holding alternative 0.
    public static FieldValue<T0> From0(T0 value) => new(0, value);

    // Whether alternative 0 holds the value (`std::holds_alternative`).
    public bool Is0 => Index == 0;

    // Returns alternative 0 (`std::get<0>`). Throws if another alternative
    // holds the value.
    public T0 Get0() => Index == 0 ? _value0 : throw new InvalidOperationException("FieldValue holds alternative " + Index + ", not 0");

    // Returns alternative 0 if it holds the value (`std::get_if<0>`).
    public bool TryGet0([MaybeNullWhen(false)] out T0 value)
    {
        value = _value0;
        return Index == 0;
    }

    public bool Equals(FieldValue<T0> other)
    {
        if (Index != other.Index) return false;
        return Index switch
        {
            0 => EqualityComparer<T0>.Default.Equals(_value0, other._value0),
            _ => true,
        };
    }

    public override bool Equals(object? obj) => obj is FieldValue<T0> other && Equals(other);

    public override int GetHashCode() => Index switch
    {
        0 => HashCode.Combine(0, _value0),
        _ => 0,
    };

    public static bool operator ==(FieldValue<T0> left, FieldValue<T0> right) => left.Equals(right);

    public static bool operator !=(FieldValue<T0> left, FieldValue<T0> right) => !left.Equals(right);

    public override string ToString() => Index switch
    {
        0 => "{0: " + _value0 + "}",
        _ => "{}",
    };
}

public readonly struct FieldValue<T0, T1> : IEquatable<FieldValue<T0, T1>>
{
    private readonly T0 _value0;
    private readonly T1 _value1;

    private FieldValue(int index, T0 value0, T1 value1)
    {
        Index = index;
        _value0 = value0;
        _value1 = value1;
    }

    // The zero-based index of the alternative holding the value.
    public int Index { get; }

    // Creates a value holding alternative 0.
    public static FieldValue<T0, T1> From0(T0 value) => new(0, value, default!);

    // Whether alternative 0 holds the value (`std::holds_alternative`).
    public bool Is0 => Index == 0;

    // Returns alternative 0 (`std::get<0>`). Throws if another alternative
    // holds the value.
    public T0 Get0() => Index == 0 ? _value0 : throw new InvalidOperationException("FieldValue holds alternative " + Index + ", not 0");

    // Returns alternative 0 if it holds the value (`std::get_if<0>`).
    public bool TryGet0([MaybeNullWhen(false)] out T0 value)
    {
        value = _value0;
        return Index == 0;
    }

    // Creates a value holding alternative 1.
    public static FieldValue<T0, T1> From1(T1 value) => new(1, default!, value);

    // Whether alternative 1 holds the value (`std::holds_alternative`).
    public bool Is1 => Index == 1;

    // Returns alternative 1 (`std::get<1>`). Throws if another alternative
    // holds the value.
    public T1 Get1() => Index == 1 ? _value1 : throw new InvalidOperationException("FieldValue holds alternative " + Index + ", not 1");

    // Returns alternative 1 if it holds the value (`std::get_if<1>`).
    public bool TryGet1([MaybeNullWhen(false)] out T1 value)
    {
        value = _value1;
        return Index == 1;
    }

    public bool Equals(FieldValue<T0, T1> other)
    {
        if (Index != other.Index) return false;
        return Index switch
        {
            0 => EqualityComparer<T0>.Default.Equals(_value0, other._value0),
            1 => EqualityComparer<T1>.Default.Equals(_value1, other._value1),
            _ => true,
        };
    }

    public override bool Equals(object? obj) => obj is FieldValue<T0, T1> other && Equals(other);

    public override int GetHashCode() => Index switch
    {
        0 => HashCode.Combine(0, _value0),
        1 => HashCode.Combine(1, _value1),
        _ => 0,
    };

    public static bool operator ==(FieldValue<T0, T1> left, FieldValue<T0, T1> right) => left.Equals(right);

    public static bool operator !=(FieldValue<T0, T1> left, FieldValue<T0, T1> right) => !left.Equals(right);

    public override string ToString() => Index switch
    {
        0 => "{0: " + _value0 + "}",
        1 => "{1: " + _value1 + "}",
        _ => "{}",
    };
}

public readonly struct FieldValue<T0, T1, T2> : IEquatable<FieldValue<T0, T1, T2>>
{
    private readonly T0 _value0;
    private readonly T1 _value1;
    private readonly T2 _value2;

    private FieldValue(int index, T0 value0, T1 value1, T2 value2)
    {
        Index = index;
        _value0 = value0;
        _value1 = value1;
        _value2 = value2;
    }

    // The zero-based index of the alternative holding the value.
    public int Index { get; }

    // Creates a value holding alternative 0.
    public static FieldValue<T0, T1, T2> From0(T0 value) => new(0, value, default!, default!);

    // Whether alternative 0 holds the value (`std::holds_alternative`).
    public bool Is0 => Index == 0;

    // Returns alternative 0 (`std::get<0>`). Throws if another alternative
    // holds the value.
    public T0 Get0() => Index == 0 ? _value0 : throw new InvalidOperationException("FieldValue holds alternative " + Index + ", not 0");

    // Returns alternative 0 if it holds the value (`std::get_if<0>`).
    public bool TryGet0([MaybeNullWhen(false)] out T0 value)
    {
        value = _value0;
        return Index == 0;
    }

    // Creates a value holding alternative 1.
    public static FieldValue<T0, T1, T2> From1(T1 value) => new(1, default!, value, default!);

    // Whether alternative 1 holds the value (`std::holds_alternative`).
    public bool Is1 => Index == 1;

    // Returns alternative 1 (`std::get<1>`). Throws if another alternative
    // holds the value.
    public T1 Get1() => Index == 1 ? _value1 : throw new InvalidOperationException("FieldValue holds alternative " + Index + ", not 1");

    // Returns alternative 1 if it holds the value (`std::get_if<1>`).
    public bool TryGet1([MaybeNullWhen(false)] out T1 value)
    {
        value = _value1;
        return Index == 1;
    }

    // Creates a value holding alternative 2.
    public static FieldValue<T0, T1, T2> From2(T2 value) => new(2, default!, default!, value);

    // Whether alternative 2 holds the value (`std::holds_alternative`).
    public bool Is2 => Index == 2;

    // Returns alternative 2 (`std::get<2>`). Throws if another alternative
    // holds the value.
    public T2 Get2() => Index == 2 ? _value2 : throw new InvalidOperationException("FieldValue holds alternative " + Index + ", not 2");

    // Returns alternative 2 if it holds the value (`std::get_if<2>`).
    public bool TryGet2([MaybeNullWhen(false)] out T2 value)
    {
        value = _value2;
        return Index == 2;
    }

    public bool Equals(FieldValue<T0, T1, T2> other)
    {
        if (Index != other.Index) return false;
        return Index switch
        {
            0 => EqualityComparer<T0>.Default.Equals(_value0, other._value0),
            1 => EqualityComparer<T1>.Default.Equals(_value1, other._value1),
            2 => EqualityComparer<T2>.Default.Equals(_value2, other._value2),
            _ => true,
        };
    }

    public override bool Equals(object? obj) => obj is FieldValue<T0, T1, T2> other && Equals(other);

    public override int GetHashCode() => Index switch
    {
        0 => HashCode.Combine(0, _value0),
        1 => HashCode.Combine(1, _value1),
        2 => HashCode.Combine(2, _value2),
        _ => 0,
    };

    public static bool operator ==(FieldValue<T0, T1, T2> left, FieldValue<T0, T1, T2> right) => left.Equals(right);

    public static bool operator !=(FieldValue<T0, T1, T2> left, FieldValue<T0, T1, T2> right) => !left.Equals(right);

    public override string ToString() => Index switch
    {
        0 => "{0: " + _value0 + "}",
        1 => "{1: " + _value1 + "}",
        2 => "{2: " + _value2 + "}",
        _ => "{}",
    };
}

public readonly struct FieldValue<T0, T1, T2, T3> : IEquatable<FieldValue<T0, T1, T2, T3>>
{
    private readonly T0 _value0;
    private readonly T1 _value1;
    private readonly T2 _value2;
    private readonly T3 _value3;

    private FieldValue(int index, T0 value0, T1 value1, T2 value2, T3 value3)
    {
        Index = index;
        _value0 = value0;
        _value1 = value1;
        _value2 = value2;
        _value3 = value3;
    }

    // The zero-based index of the alternative holding the value.
    public int Index { get; }

    // Creates a value holding alternative 0.
    public static FieldValue<T0, T1, T2, T3> From0(T0 value) => new(0, value, default!, default!, default!);

    // Whether alternative 0 holds the value (`std::holds_alternative`).
    public bool Is0 => Index == 0;

    // Returns alternative 0 (`std::get<0>`). Throws if another alternative
    // holds the value.
    public T0 Get0() => Index == 0 ? _value0 : throw new InvalidOperationException("FieldValue holds alternative " + Index + ", not 0");

    // Returns alternative 0 if it holds the value (`std::get_if<0>`).
    public bool TryGet0([MaybeNullWhen(false)] out T0 value)
    {
        value = _value0;
        return Index == 0;
    }

    // Creates a value holding alternative 1.
    public static FieldValue<T0, T1, T2, T3> From1(T1 value) => new(1, default!, value, default!, default!);

    // Whether alternative 1 holds the value (`std::holds_alternative`).
    public bool Is1 => Index == 1;

    // Returns alternative 1 (`std::get<1>`). Throws if another alternative
    // holds the value.
    public T1 Get1() => Index == 1 ? _value1 : throw new InvalidOperationException("FieldValue holds alternative " + Index + ", not 1");

    // Returns alternative 1 if it holds the value (`std::get_if<1>`).
    public bool TryGet1([MaybeNullWhen(false)] out T1 value)
    {
        value = _value1;
        return Index == 1;
    }

    // Creates a value holding alternative 2.
    public static FieldValue<T0, T1, T2, T3> From2(T2 value) => new(2, default!, default!, value, default!);

    // Whether alternative 2 holds the value (`std::holds_alternative`).
    public bool Is2 => Index == 2;

    // Returns alternative 2 (`std::get<2>`). Throws if another alternative
    // holds the value.
    public T2 Get2() => Index == 2 ? _value2 : throw new InvalidOperationException("FieldValue holds alternative " + Index + ", not 2");

    // Returns alternative 2 if it holds the value (`std::get_if<2>`).
    public bool TryGet2([MaybeNullWhen(false)] out T2 value)
    {
        value = _value2;
        return Index == 2;
    }

    // Creates a value holding alternative 3.
    public static FieldValue<T0, T1, T2, T3> From3(T3 value) => new(3, default!, default!, default!, value);

    // Whether alternative 3 holds the value (`std::holds_alternative`).
    public bool Is3 => Index == 3;

    // Returns alternative 3 (`std::get<3>`). Throws if another alternative
    // holds the value.
    public T3 Get3() => Index == 3 ? _value3 : throw new InvalidOperationException("FieldValue holds alternative " + Index + ", not 3");

    // Returns alternative 3 if it holds the value (`std::get_if<3>`).
    public bool TryGet3([MaybeNullWhen(false)] out T3 value)
    {
        value = _value3;
        return Index == 3;
    }

    public bool Equals(FieldValue<T0, T1, T2, T3> other)
    {
        if (Index != other.Index) return false;
        return Index switch
        {
            0 => EqualityComparer<T0>.Default.Equals(_value0, other._value0),
            1 => EqualityComparer<T1>.Default.Equals(_value1, other._value1),
            2 => EqualityComparer<T2>.Default.Equals(_value2, other._value2),
            3 => EqualityComparer<T3>.Default.Equals(_value3, other._value3),
            _ => true,
        };
    }

    public override bool Equals(object? obj) => obj is FieldValue<T0, T1, T2, T3> other && Equals(other);

    public override int GetHashCode() => Index switch
    {
        0 => HashCode.Combine(0, _value0),
        1 => HashCode.Combine(1, _value1),
        2 => HashCode.Combine(2, _value2),
        3 => HashCode.Combine(3, _value3),
        _ => 0,
    };

    public static bool operator ==(FieldValue<T0, T1, T2, T3> left, FieldValue<T0, T1, T2, T3> right) => left.Equals(right);

    public static bool operator !=(FieldValue<T0, T1, T2, T3> left, FieldValue<T0, T1, T2, T3> right) => !left.Equals(right);

    public override string ToString() => Index switch
    {
        0 => "{0: " + _value0 + "}",
        1 => "{1: " + _value1 + "}",
        2 => "{2: " + _value2 + "}",
        3 => "{3: " + _value3 + "}",
        _ => "{}",
    };
}
