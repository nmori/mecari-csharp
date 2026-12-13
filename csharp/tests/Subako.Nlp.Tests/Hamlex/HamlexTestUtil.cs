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

// Not in C++: helpers shared by the hamlex tests.

using System.Text;
using Google.FlatBuffers;
using Subako.Nlp.Hamlex;

namespace Subako.Nlp.Tests.Hamlex;

internal static class HamlexTestUtil
{
    public static byte[] U8(string s) => Encoding.UTF8.GetBytes(s);

    public static string Str(ReadOnlyMemory<byte> s) => Encoding.UTF8.GetString(s.Span);

    public static string Str(byte[] s) => Encoding.UTF8.GetString(s);

    // C++ `flatbuffers::GetTemporaryPointer` for a table: finishes the buffer
    // with `offset` as the root and returns the table.
    public static T GetTemporaryPointer<T>(FlatBufferBuilder fbb, Offset<T> offset)
        where T : struct, IFlatbufferObject
    {
        fbb.Finish(offset.Value);
        ByteBuffer bb = fbb.DataBuffer;
        var table = new T();
        table.__init(bb.GetInt(bb.Position) + bb.Position, bb);
        return table;
    }

    // C++ `flatbuffers::GetTemporaryPointer` for a byte vector.
    public static byte[] GetTemporaryVector(FlatBufferBuilder fbb, VectorOffset offset)
    {
        ByteBuffer bb = fbb.DataBuffer;
        int pos = bb.Length - offset.Value;
        return bb.ToArray<byte>(pos + 4, bb.GetInt(pos));
    }

    // Collects the fields of an entry (C++ `std::vector(entry.begin(), entry.end())`).
    public static List<TValue> Fields<TFieldsDecoder, TValue>(EntryDecoder<TFieldsDecoder, TValue> entry)
        where TFieldsDecoder : IFieldsDecoder<TValue>
    {
        var result = new List<TValue>();
        foreach (TValue value in entry) result.Add(value);
        return result;
    }

    // Collects the entries of an entry list.
    public static List<EntryDecoder<TFieldsDecoder, TValue>> Entries<TFieldsDecoder, TValue>(
        EntryListDecoder<TFieldsDecoder, TValue> entryList)
        where TFieldsDecoder : IFieldsDecoder<TValue>
    {
        // Each entry must be fully decoded before moving to the next one, so
        // copy it first.
        var result = new List<EntryDecoder<TFieldsDecoder, TValue>>();
        foreach (ref EntryDecoder<TFieldsDecoder, TValue> entry in entryList) result.Add(entry);
        return result;
    }
}

// A character wrapper (C++ `struct OtherChar { char value; }`).
internal readonly record struct OtherChar(byte Value) : IValueWrapper<OtherChar, byte>
{
    public static OtherChar Wrap(byte value) => new(value);
}

// A string wrapper (C++ `struct OtherString { absl::string_view value; }`).
internal readonly record struct OtherString(string Value) : IValueWrapper<OtherString, ReadOnlyMemory<byte>>
{
    public static OtherString Wrap(ReadOnlyMemory<byte> value) => new(HamlexTestUtil.Str(value));

    ReadOnlyMemory<byte> IValueWrapper<OtherString, ReadOnlyMemory<byte>>.Value => HamlexTestUtil.U8(Value);
}
