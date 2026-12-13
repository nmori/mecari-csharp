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


// C# port of mecari/char_category/japanese_char_categories.h/.cc.

namespace Mecari.CharCategory;

/// <summary>
/// Character category of each code point.
/// See <see cref="CharCategories"/>.
/// </summary>
public sealed class JapaneseCharacterCategories
{
    private byte[] _categories = [];
    private int _count;

    public JapaneseCharacterCategories()
    {
    }

    public JapaneseCharacterCategories(TextSlice text)
    {
        Populate(text);
    }

    public JapaneseCharacterCategories(Text text)
        : this(new TextSlice(text))
    {
    }

    /// <summary>
    /// One element per code point.
    /// See <see cref="CharCategories"/>.
    ///
    /// Includes an additional element at the end (U_General_Other).
    /// </summary>
    public ReadOnlySpan<byte> Categories => _categories.AsSpan(0, _count);

    /// <summary>
    /// Index the code point index (not a UTF-8 code unit index).
    /// Requires: i ≤ text length.
    /// </summary>
    public byte this[int index] => _categories[index];

    /// <summary>The number of code points. 1 less than the number of categories.</summary>
    public int NumCodePoints => _count == 0 ? 0 : _count - 1;

    /// <summary>
    /// Whether the character at index is Unicode whitespace.
    ///
    /// Characters with the Unicode White_Space binary property are considered
    /// whitespace (mapped to U_White_Space).
    /// </summary>
    public bool IsWhitespace(int index) =>
        _categories[index] == CharCategories.CharacterCategoryAsChar(CharacterCategory.U_White_Space);

    /// <summary>Skip whitespaces and returns the valid index.</summary>
    public int SkipWhitespaces(int pos)
    {
        int len = NumCodePoints;
        for (int n = pos; n < len; ++n)
        {
            if (!IsWhitespace(n)) return n;
        }
        return len;
    }

    /// <summary>
    /// Skip whitespaces backward and returns the index of the first non-space code
    /// point.
    /// </summary>
    public int SkipWhitespacesBackward(int pos)
    {
        for (int n = pos; n >= 0; --n)
        {
            if (!IsWhitespace(n)) return n;
        }
        return 0;
    }

    /// <summary>
    /// Returns the index of the last preceding space,
    /// or <paramref name="pos"/> if there are none.
    ///
    /// If there are multiple spaces just before pos, returns the index of the
    /// left-most one.
    /// </summary>
    public int FindLastPrecedingSpace(int pos)
    {
        for (int n = pos - 1; n >= 0; --n)
        {
            if (!IsWhitespace(n)) return n + 1;
        }
        return 0;
    }

    /// <summary>
    /// Returns the substring of character_category at the span of [begin, end).
    /// <paramref name="begin"/> and <paramref name="end"/> are the code point indices
    /// (not UTF8 byte indices).
    /// </summary>
    public ReadOnlySpan<byte> Slice(int begin, int end) => _categories.AsSpan(begin, end - begin);

    public void Populate(TextSlice text)
    {
        ReadOnlySpan<int> cp = text.CodePoints;
        int size = cp.Length;
        if (_categories.Length < size + 1) _categories = new byte[size + 1];
        _count = size + 1;
        byte[] table = CharCategoryBmpTable.TableArray;
        for (int i = 0; i < size; ++i)
        {
            int c = cp[i];
            _categories[i] = (uint)c < 65536
                ? CharCategories.CharacterCategoryAsChar(table[c])
                : CharCategories.GetCharacterCategoryAsChar(c);
        }
        _categories[size] = CharCategories.CharacterCategoryAsChar(CharacterCategory.U_General_Other);
    }

    public void Clear() => _count = 0;
}
