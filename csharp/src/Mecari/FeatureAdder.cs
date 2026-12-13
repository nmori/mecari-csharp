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

// C# port of mecari/feature_adder.h.
//
// C++ builds feature keys with variadic `absl::StrAppend`; C# has fixed-arity
// overloads over UTF-8 byte spans (and a decimal-integer overload). Keys with
// mixed or many parts are built directly in `Buffer` (see `StartKey` /
// `AddKey`). Integers are appended in decimal exactly as `absl::StrAppend`
// does. The inline `absl::InlinedVector` becomes a reusable
// `SparseIndexedFloatFeatureVector`.

using System.Buffers.Text;
using Subako.Nlp.StructuredPerceptron;

namespace Mecari;

/// <summary>
/// Reusable UTF-8 byte buffer for building feature keys (C++ <c>std::string</c>
/// key buffer). Methods return <c>this</c> for chaining.
/// </summary>
public sealed class FeatureKeyBuffer
{
    private byte[] _data;
    private int _length;

    public FeatureKeyBuffer(int capacity = 128)
    {
        _data = new byte[Math.Max(capacity, 16)];
    }

    public int Length => _length;

    public bool IsEmpty => _length == 0;

    public ReadOnlySpan<byte> Span => _data.AsSpan(0, _length);

    public ReadOnlyMemory<byte> Memory => _data.AsMemory(0, _length);

    public FeatureKeyBuffer Clear()
    {
        _length = 0;
        return this;
    }

    public FeatureKeyBuffer Append(ReadOnlySpan<byte> s)
    {
        Reserve(_length + s.Length);
        s.CopyTo(_data.AsSpan(_length));
        _length += s.Length;
        return this;
    }

    // Appends a single byte (C++ `+= char`).
    public FeatureKeyBuffer AppendChar(byte c)
    {
        Reserve(_length + 1);
        _data[_length++] = c;
        return this;
    }

    // Appends an integer in decimal (C++ `absl::StrAppend(int)`).
    public FeatureKeyBuffer AppendDecimal(long v)
    {
        Reserve(_length + 20);
        Utf8Formatter.TryFormat(v, _data.AsSpan(_length), out int written);
        _length += written;
        return this;
    }

    private void Reserve(int size)
    {
        if (size > _data.Length) Array.Resize(ref _data, Math.Max(size, _data.Length * 2));
    }

    public override string ToString() => System.Text.Encoding.UTF8.GetString(Span);
}

/// <summary>
/// Adds a feature built from given arguments to the given feature vector and,
/// optionally, a debug feature vector.
/// </summary>
public readonly struct FeatureAdder
{
    private const byte NameDelimiter = (byte)':';
    private const byte ValuePartDelimiter = (byte)'/';

    private readonly BaseFeatureIndexer _featureIndexer;
    private readonly SparseIndexedFloatFeatureVector? _fvec;
    private readonly List<DebugFeature>? _dfvec;
    private readonly FeatureKeyBuffer _buf;

    // Requires: `featureIndexer` and `keyBuf` are not null.
    public FeatureAdder(BaseFeatureIndexer featureIndexer, SparseIndexedFloatFeatureVector? fvec,
                        List<DebugFeature>? dfvec, FeatureKeyBuffer keyBuf)
    {
        _featureIndexer = featureIndexer;
        _fvec = fvec;
        _dfvec = dfvec;
        _buf = keyBuf;
    }

    /// <summary>The key buffer (for building keys with `StartKey`/`AddKey`).</summary>
    public FeatureKeyBuffer Buffer => _buf;

    // Adds a feature with a key that is built from name and args like this:
    // "${name}:${args joined with /}"
    public void Add(float w, ReadOnlySpan<byte> name, ReadOnlySpan<byte> arg0)
    {
        _buf.Clear().Append(name).AppendChar(NameDelimiter).Append(arg0);
        Add(w, _buf.Span);
    }

    public void Add(float w, ReadOnlySpan<byte> name, ReadOnlySpan<byte> arg0, ReadOnlySpan<byte> arg1)
    {
        _buf.Clear().Append(name).AppendChar(NameDelimiter).Append(arg0)
            .AppendChar(ValuePartDelimiter).Append(arg1);
        Add(w, _buf.Span);
    }

    public void Add(float w, ReadOnlySpan<byte> name, ReadOnlySpan<byte> arg0, ReadOnlySpan<byte> arg1,
                    ReadOnlySpan<byte> arg2)
    {
        _buf.Clear().Append(name).AppendChar(NameDelimiter).Append(arg0)
            .AppendChar(ValuePartDelimiter).Append(arg1)
            .AppendChar(ValuePartDelimiter).Append(arg2);
        Add(w, _buf.Span);
    }

    public void Add(float w, ReadOnlySpan<byte> name, ReadOnlySpan<byte> arg0, ReadOnlySpan<byte> arg1,
                    ReadOnlySpan<byte> arg2, ReadOnlySpan<byte> arg3)
    {
        _buf.Clear().Append(name).AppendChar(NameDelimiter).Append(arg0)
            .AppendChar(ValuePartDelimiter).Append(arg1)
            .AppendChar(ValuePartDelimiter).Append(arg2)
            .AppendChar(ValuePartDelimiter).Append(arg3);
        Add(w, _buf.Span);
    }

    // "${name}:${decimal arg0}"
    public void Add(float w, ReadOnlySpan<byte> name, long arg0)
    {
        _buf.Clear().Append(name).AppendChar(NameDelimiter).AppendDecimal(arg0);
        Add(w, _buf.Span);
    }

    // Adds a feature with the given key.
    public void Add(float w, ReadOnlySpan<byte> key)
    {
        uint id = _featureIndexer.Id(key);
        if (id != IndexedFloatFeature.InvalidIndex)
        {
            _fvec?.Add(new IndexedFloatFeature(id, w));
            _dfvec?.Add(new DebugFeature { Key = key.ToArray(), Value = w, Index = id, Score = 0 });
        }
    }

    // Adds a feature with the key that is a concatenation of args.
    public void AddRaw(float w, ReadOnlySpan<byte> arg0, ReadOnlySpan<byte> arg1)
    {
        _buf.Clear().Append(arg0).Append(arg1);
        Add(w, _buf.Span);
    }

    public void AddRaw(float w, ReadOnlySpan<byte> arg0, ReadOnlySpan<byte> arg1, ReadOnlySpan<byte> arg2)
    {
        _buf.Clear().Append(arg0).Append(arg1).Append(arg2);
        Add(w, _buf.Span);
    }

    public void AddRaw(float w, ReadOnlySpan<byte> arg0, ReadOnlySpan<byte> arg1, ReadOnlySpan<byte> arg2,
                       ReadOnlySpan<byte> arg3)
    {
        _buf.Clear().Append(arg0).Append(arg1).Append(arg2).Append(arg3);
        Add(w, _buf.Span);
    }

    // Starts building a key in `Buffer` (cleared); finish with `AddKey`.
    public FeatureKeyBuffer StartKey() => _buf.Clear();

    // Adds a feature with the key built in `Buffer`.
    public void AddKey(float w) => Add(w, _buf.Span);
}
