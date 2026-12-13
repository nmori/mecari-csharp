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

// C# port of subako_nlp/unicode/icu_edits_test.cc.

using Mecari.Deps.Abseil;
using Mecari.Deps.Icu;
using Subako.Nlp.Unicode;

namespace Subako.Nlp.Tests.Unicode;

public class IcuEditsTest
{
    [Fact]
    public void MapForwardAndBackUnchanged()
    {
        var edits = new IcuEdits();
        edits.AddUnchanged(5);
        UErrorCode errorCode = UErrorCode.ZeroError;
        Assert.False(edits.CopyErrorTo(ref errorCode));

        var iter = edits.GetFineIterator();
        Assert.Equal(0, IcuEdits.MapForward(iter, 0));
        Assert.Equal(3, IcuEdits.MapForward(iter, 3));
        Assert.Equal(5, IcuEdits.MapForward(iter, 5));

        Assert.Equal(0, IcuEdits.MapBack(iter, 0));
        Assert.Equal(3, IcuEdits.MapBack(iter, 3));
        Assert.Equal(5, IcuEdits.MapBack(iter, 5));
    }

    [Fact]
    public void MapForwardAndBackReplaced()
    {
        // Replace 3 characters with 5 characters, then unchanged 4.
        var edits = new IcuEdits();
        edits.AddReplace(3, 5);
        edits.AddUnchanged(4);
        UErrorCode errorCode = UErrorCode.ZeroError;
        Assert.False(edits.CopyErrorTo(ref errorCode));

        var iter = edits.GetFineIterator();
        Assert.Equal(0, IcuEdits.MapForward(iter, 0));
        Assert.Equal(5, IcuEdits.MapForward(iter, 1));
        Assert.Equal(5, IcuEdits.MapForward(iter, 3));
        Assert.Equal(7, IcuEdits.MapForward(iter, 5));

        Assert.Equal(0, IcuEdits.MapBack(iter, 0));
        Assert.Equal(3, IcuEdits.MapBack(iter, 2));
        Assert.Equal(3, IcuEdits.MapBack(iter, 5));
        Assert.Equal(5, IcuEdits.MapBack(iter, 7));
    }

    [Fact]
    public void MapForwardAndBackInsertionAndDeletion()
    {
        // Insert 3 characters (replace 0 with 3), unchanged 2, delete 4 (replace 4
        // with 0).
        var edits = new IcuEdits();
        edits.AddReplace(0, 3);
        edits.AddUnchanged(2);
        edits.AddReplace(4, 0);
        UErrorCode errorCode = UErrorCode.ZeroError;
        Assert.False(edits.CopyErrorTo(ref errorCode));

        var iter = edits.GetFineIterator();
        // MapForward:
        // Source index 0 is at insertion: maps to 3.
        Assert.Equal(3, IcuEdits.MapForward(iter, 0));
        // Unchanged span: src 0..2 maps to dest 3..5.
        Assert.Equal(4, IcuEdits.MapForward(iter, 1));
        Assert.Equal(5, IcuEdits.MapForward(iter, 2));
        // Deletion span: src 2..6 maps to dest 5.
        Assert.Equal(5, IcuEdits.MapForward(iter, 3));
        Assert.Equal(5, IcuEdits.MapForward(iter, 6));

        // MapBack:
        // Dest index 0..3 maps back to 0.
        Assert.Equal(0, IcuEdits.MapBack(iter, 0));
        Assert.Equal(0, IcuEdits.MapBack(iter, 1));
        Assert.Equal(0, IcuEdits.MapBack(iter, 3));
        // Unchanged span: dest 3..5 maps to src 0..2.
        Assert.Equal(1, IcuEdits.MapBack(iter, 4));
        // Dest index 5 is at the deletion edit (replace 4 with 0), mapping to its end
        // (src 6).
        Assert.Equal(6, IcuEdits.MapBack(iter, 5));
    }

    [Fact]
    public void AppendEditsBasic()
    {
        var edits1 = new IcuEdits();
        edits1.AddUnchanged(3);
        edits1.AddReplace(2, 4);

        var edits2 = new IcuEdits();
        edits2.AddUnchanged(2);

        IcuEdits.AppendEdits(edits2, edits1);

        var iter = edits1.GetFineIterator();
        Assert.Equal(0, IcuEdits.MapForward(iter, 0));
        Assert.Equal(3, IcuEdits.MapForward(iter, 3));
        Assert.Equal(7, IcuEdits.MapForward(iter, 5));
        Assert.Equal(9, IcuEdits.MapForward(iter, 7));

        var selfEdits = new IcuEdits();
        selfEdits.AddReplace(2, 3);
        IcuEdits.AppendEdits(selfEdits, selfEdits);
        var iterSelf = selfEdits.GetFineIterator();
        Assert.Equal(0, IcuEdits.MapForward(iterSelf, 0));
        Assert.Equal(3, IcuEdits.MapForward(iterSelf, 2));
        Assert.Equal(6, IcuEdits.MapForward(iterSelf, 4));
    }

    [Fact]
    public void ConcatEditsBasic()
    {
        var edits1 = new IcuEdits();
        edits1.AddUnchanged(3);
        edits1.AddReplace(2, 4);

        var edits2 = new IcuEdits();
        edits2.AddUnchanged(2);

        IcuEdits appended = IcuEdits.ConcatEdits(edits1, edits2);
        var iterAppended = appended.GetFineIterator();
        Assert.Equal(0, IcuEdits.MapForward(iterAppended, 0));
        Assert.Equal(3, IcuEdits.MapForward(iterAppended, 3));
        Assert.Equal(7, IcuEdits.MapForward(iterAppended, 5));
        Assert.Equal(9, IcuEdits.MapForward(iterAppended, 7));
    }

    [Fact]
    public void ComposeEditsBasic()
    {
        var f = new IcuEdits();
        f.AddReplace(3, 6);

        var g = new IcuEdits();
        g.AddReplace(6, 9);

        IcuEdits h = IcuEdits.ComposeEdits(f, g);

        var iter = h.GetFineIterator();
        Assert.Equal(0, IcuEdits.MapForward(iter, 0));
        Assert.Equal(9, IcuEdits.MapForward(iter, 3));
        Assert.Equal(3, IcuEdits.MapBack(iter, 9));

        var incompatible = new IcuEdits();
        incompatible.AddReplace(5, 8);
        var e = Assert.Throws<StatusException>(() => { IcuEdits.ComposeEdits(f, incompatible); });
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
    }

    [Fact]
    public void EditsDebugStringBasic()
    {
        var empty = new IcuEdits();
        Assert.Equal("{icu::Edits:}", IcuEdits.EditsDebugString(empty));

        var preserved = new IcuEdits();
        preserved.AddUnchanged(5);
        Assert.Equal("{icu::Edits: =5}", IcuEdits.EditsDebugString(preserved));

        var replaced = new IcuEdits();
        replaced.AddReplace(3, 5);
        replaced.AddUnchanged(4);
        Assert.Equal("{icu::Edits: 3->5 =4}", IcuEdits.EditsDebugString(replaced));

        var mixed = new IcuEdits();
        mixed.AddReplace(0, 3);
        mixed.AddUnchanged(2);
        mixed.AddReplace(4, 0);
        Assert.Equal("{icu::Edits: +3 =2 -4}", IcuEdits.EditsDebugString(mixed));
    }
}
