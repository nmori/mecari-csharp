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

// C# port of subako_nlp/unicode/icu_edits.h/.cc, together with a managed
// port of icu::Edits itself (ICU 78 common/unicode/edits.h and
// common/edits.cpp; (c) 2016 and later: Unicode, Inc. and others, Unicode
// license), which is not available through ICU's C API.
//
// The compact uint16 encoding, the merging rules of AddUnchanged/AddReplace,
// the fine/coarse iterators and MergeAndAppend are transcribed from ICU so
// that iteration results are identical.

using System.Text;
using Mecari.Deps.Abseil;
using Mecari.Deps.Icu;

namespace Subako.Nlp.Unicode;

/// <summary>
/// Records lengths of string edits but not replacement text. Supports
/// replacements, insertions, deletions in linear order. Port of
/// <c>icu::Edits</c>. Not thread-safe for mutation.
/// </summary>
public sealed class IcuEdits
{
    // 0000uuuuuuuuuuuu records u+1 unchanged text units.
    private const int MaxUnchangedLength = 0x1000;
    private const int MaxUnchanged = MaxUnchangedLength - 1;

    // 0mmmnnnccccccccc with m=1..6 records ccc+1 replacements of m:n text units.
    private const int MaxShortChangeOldLength = 6;
    private const int MaxShortChangeNewLength = 7;
    private const int ShortChangeNumMask = 0x1ff;
    private const int MaxShortChange = 0x6fff;

    // 0111mmmmmmnnnnnn records a replacement of m text units with n.
    // m or n = 61: actual length follows in the next edits array unit.
    // m or n = 62..63: actual length follows in the next two edits array units.
    // Bit 30 of the actual length is in the head unit.
    // Trailing units have bit 15 set.
    private const int LengthIn1Trail = 61;
    private const int LengthIn2Trail = 62;

    private const int StackCapacity = 100;

    private ushort[] _array;
    private int _capacity;
    private int _length;
    private int _delta;
    private int _numChanges;
    private UErrorCode _errorCode;

    /// <summary>Constructs an empty object.</summary>
    public IcuEdits()
    {
        _array = new ushort[StackCapacity];
        _capacity = StackCapacity;
    }

    /// <summary>Copy constructor (C++ <c>Edits(const Edits&amp;)</c>).</summary>
    public IcuEdits(IcuEdits other)
        : this()
    {
        CopyFrom(other);
    }

    /// <summary>Copy assignment (C++ <c>operator=(const Edits&amp;)</c>).</summary>
    public IcuEdits CopyFrom(IcuEdits other)
    {
        if (ReferenceEquals(this, other))
        {
            return this;  // self-assignment: no-op
        }
        _length = other._length;
        _delta = other._delta;
        _numChanges = other._numChanges;
        _errorCode = other._errorCode;
        if (Icu.Failure(_errorCode))
        {
            _length = _delta = _numChanges = 0;
            return this;
        }
        if (_length > _capacity)
        {
            _array = new ushort[_length];
            _capacity = _length;
        }
        if (_length > 0)
        {
            Array.Copy(other._array, _array, _length);
        }
        return this;
    }

    /// <summary>Returns a copy of this object.</summary>
    public IcuEdits Clone() => new(this);

    /// <summary>Resets the data but may not release memory.</summary>
    public void Reset()
    {
        _length = _delta = _numChanges = 0;
        _errorCode = UErrorCode.ZeroError;
    }

    /// <summary>Adds a no-change edit: a record for an unchanged segment of text.</summary>
    public void AddUnchanged(int unchangedLength)
    {
        if (Icu.Failure(_errorCode) || unchangedLength == 0) { return; }
        if (unchangedLength < 0)
        {
            _errorCode = UErrorCode.IllegalArgumentError;
            return;
        }
        // Merge into previous unchanged-text record, if any.
        int last = LastUnit();
        if (last < MaxUnchanged)
        {
            int remaining = MaxUnchanged - last;
            if (remaining >= unchangedLength)
            {
                SetLastUnit(last + unchangedLength);
                return;
            }
            SetLastUnit(MaxUnchanged);
            unchangedLength -= remaining;
        }
        // Split large lengths into multiple units.
        while (unchangedLength >= MaxUnchangedLength)
        {
            Append(MaxUnchanged);
            unchangedLength -= MaxUnchangedLength;
        }
        // Write a small (remaining) length.
        if (unchangedLength > 0)
        {
            Append(unchangedLength - 1);
        }
    }

    /// <summary>Adds a change edit: a record for a text replacement/insertion/deletion.</summary>
    public void AddReplace(int oldLength, int newLength)
    {
        if (Icu.Failure(_errorCode)) { return; }
        if (oldLength < 0 || newLength < 0)
        {
            _errorCode = UErrorCode.IllegalArgumentError;
            return;
        }
        if (oldLength == 0 && newLength == 0)
        {
            return;
        }
        ++_numChanges;
        int newDelta = newLength - oldLength;
        if (newDelta != 0)
        {
            if ((newDelta > 0 && _delta >= 0 && newDelta > (int.MaxValue - _delta)) ||
                (newDelta < 0 && _delta < 0 && newDelta < (int.MinValue - _delta)))
            {
                // Integer overflow or underflow.
                _errorCode = UErrorCode.IndexOutofboundsError;
                return;
            }
            _delta += newDelta;
        }

        if (0 < oldLength && oldLength <= MaxShortChangeOldLength &&
            newLength <= MaxShortChangeNewLength)
        {
            // Merge into previous same-lengths short-replacement record, if any.
            int u = (oldLength << 12) | (newLength << 9);
            int last = LastUnit();
            if (MaxUnchanged < last && last < MaxShortChange &&
                (last & ~ShortChangeNumMask) == u &&
                (last & ShortChangeNumMask) < ShortChangeNumMask)
            {
                SetLastUnit(last + 1);
                return;
            }
            Append(u);
            return;
        }

        int head = 0x7000;
        if (oldLength < LengthIn1Trail && newLength < LengthIn1Trail)
        {
            head |= oldLength << 6;
            head |= newLength;
            Append(head);
        }
        else if ((_capacity - _length) >= 5 || GrowArray())
        {
            int limit = _length + 1;
            if (oldLength < LengthIn1Trail)
            {
                head |= oldLength << 6;
            }
            else if (oldLength <= 0x7fff)
            {
                head |= LengthIn1Trail << 6;
                _array[limit++] = (ushort)(0x8000 | oldLength);
            }
            else
            {
                head |= (LengthIn2Trail + (oldLength >> 30)) << 6;
                _array[limit++] = (ushort)(0x8000 | (oldLength >> 15));
                _array[limit++] = (ushort)(0x8000 | oldLength);
            }
            if (newLength < LengthIn1Trail)
            {
                head |= newLength;
            }
            else if (newLength <= 0x7fff)
            {
                head |= LengthIn1Trail;
                _array[limit++] = (ushort)(0x8000 | newLength);
            }
            else
            {
                head |= LengthIn2Trail + (newLength >> 30);
                _array[limit++] = (ushort)(0x8000 | (newLength >> 15));
                _array[limit++] = (ushort)(0x8000 | newLength);
            }
            _array[_length] = (ushort)head;
            _length = limit;
        }
    }

    /// <summary>
    /// Sets the error code if an error occurred while recording edits.
    /// Returns true if an error was already set in <paramref name="outErrorCode"/>
    /// or was copied into it.
    /// </summary>
    public bool CopyErrorTo(ref UErrorCode outErrorCode)
    {
        if (Icu.Failure(outErrorCode)) { return true; }
        if (Icu.Success(_errorCode)) { return false; }
        outErrorCode = _errorCode;
        return true;
    }

    /// <summary>How much longer is the new text compared with the old text?</summary>
    public int LengthDelta => _delta;

    /// <summary>true if there are any change edits.</summary>
    public bool HasChanges => _numChanges != 0;

    /// <summary>The number of change edits.</summary>
    public int NumberOfChanges => _numChanges;

    /// <summary>Iterator over coarse-grained changes (adjacent changes merged); unchanged spans skipped.</summary>
    public Iterator GetCoarseChangesIterator() => new(_array, _length, oc: true, crs: true);

    /// <summary>Iterator over coarse-grained changes and unchanged spans.</summary>
    public Iterator GetCoarseIterator() => new(_array, _length, oc: false, crs: true);

    /// <summary>Iterator over fine-grained changes; unchanged spans skipped.</summary>
    public Iterator GetFineChangesIterator() => new(_array, _length, oc: true, crs: false);

    /// <summary>Iterator over fine-grained changes and unchanged spans.</summary>
    public Iterator GetFineIterator() => new(_array, _length, oc: false, crs: false);

    /// <summary>
    /// Merges the two input Edits and appends the result to this object.
    ///
    /// Consider two string transformations (for example, normalization and
    /// case mapping) where each records Edits in addition to writing an output
    /// string. Edits ab reflect how substrings of input string a map to
    /// substrings of intermediate string b. Edits bc reflect how substrings of
    /// intermediate string b map to substrings of output string c. This
    /// function merges ab and bc such that the additional edits recorded in
    /// this object reflect how substrings of input string a map to substrings
    /// of output string c.
    ///
    /// Sets <see cref="UErrorCode.IllegalArgumentError"/> if the ab output
    /// length and the bc input length do not match.
    /// </summary>
    public IcuEdits MergeAndAppend(IcuEdits ab, IcuEdits bc, ref UErrorCode errorCode)
    {
        if (CopyErrorTo(ref errorCode)) { return this; }
        // Picture string a --(Edits ab)--> string b --(Edits bc)--> string c.
        // Parallel iteration over both Edits.
        Iterator abIter = ab.GetFineIterator();
        Iterator bcIter = bc.GetFineIterator();
        bool abHasNext = true, bcHasNext = true;
        // Copy iterator state into local variables, so that we can modify and subdivide spans.
        // ab old & new length, bc old & new length
        int aLength = 0, abBLength = 0, bcBLength = 0, cLength = 0;
        // When we have different-intermediate-length changes, we accumulate a larger change.
        int pendingALength = 0, pendingCLength = 0;
        for (; ; )
        {
            // At this point, for each of the two iterators:
            // Either we are done with the locally cached current edit,
            // and its intermediate-string length has been reset,
            // or we will continue to work with a truncated remainder of this edit.
            //
            // If the current edit is done, and the iterator has not yet reached the end,
            // then we fetch the next edit. This is true for at least one of the iterators.
            //
            // Normally it does not matter whether we fetch from ab and then bc or vice versa.
            // However, the result is observably different when
            // ab deletions meet bc insertions at the same intermediate-string index.
            // Some users expect the bc insertions to come first, so we fetch from bc first.
            if (bcBLength == 0)
            {
                if (bcHasNext && (bcHasNext = bcIter.Next(ref errorCode)))
                {
                    bcBLength = bcIter.OldLength;
                    cLength = bcIter.NewLength;
                    if (bcBLength == 0)
                    {
                        // insertion
                        if (abBLength == 0 || !abIter.HasChange)
                        {
                            AddReplace(pendingALength, pendingCLength + cLength);
                            pendingALength = pendingCLength = 0;
                        }
                        else
                        {
                            pendingCLength += cLength;
                        }
                        continue;
                    }
                }
                // else see if the other iterator is done, too.
            }
            if (abBLength == 0)
            {
                if (abHasNext && (abHasNext = abIter.Next(ref errorCode)))
                {
                    aLength = abIter.OldLength;
                    abBLength = abIter.NewLength;
                    if (abBLength == 0)
                    {
                        // deletion
                        if (bcBLength == bcIter.OldLength || !bcIter.HasChange)
                        {
                            AddReplace(pendingALength + aLength, pendingCLength);
                            pendingALength = pendingCLength = 0;
                        }
                        else
                        {
                            pendingALength += aLength;
                        }
                        continue;
                    }
                }
                else if (bcBLength == 0)
                {
                    // Both iterators are done at the same time:
                    // The intermediate-string lengths match.
                    break;
                }
                else
                {
                    // The ab output string is shorter than the bc input string.
                    if (!CopyErrorTo(ref errorCode))
                    {
                        errorCode = UErrorCode.IllegalArgumentError;
                    }
                    return this;
                }
            }
            if (bcBLength == 0)
            {
                // The bc input string is shorter than the ab output string.
                if (!CopyErrorTo(ref errorCode))
                {
                    errorCode = UErrorCode.IllegalArgumentError;
                }
                return this;
            }
            //  Done fetching: ab_bLength > 0 && bc_bLength > 0

            // The current state has two parts:
            // - Past: We accumulate a longer ac edit in the "pending" variables.
            // - Current: We have copies of the current ab/bc edits in local variables.
            //   At least one side is newly fetched.
            //   One side might be a truncated remainder of an edit we fetched earlier.

            if (!abIter.HasChange && !bcIter.HasChange)
            {
                // An unchanged span all the way from string a to string c.
                if (pendingALength != 0 || pendingCLength != 0)
                {
                    AddReplace(pendingALength, pendingCLength);
                    pendingALength = pendingCLength = 0;
                }
                int unchangedLength = aLength <= cLength ? aLength : cLength;
                AddUnchanged(unchangedLength);
                abBLength = aLength -= unchangedLength;
                bcBLength = cLength -= unchangedLength;
                // At least one of the unchanged spans is now empty.
                continue;
            }
            if (!abIter.HasChange && bcIter.HasChange)
            {
                // Unchanged a->b but changed b->c.
                if (abBLength >= bcBLength)
                {
                    // Split the longer unchanged span into change + remainder.
                    AddReplace(pendingALength + bcBLength, pendingCLength + cLength);
                    pendingALength = pendingCLength = 0;
                    aLength = abBLength -= bcBLength;
                    bcBLength = 0;
                    continue;
                }
                // Handle the shorter unchanged span below like a change.
            }
            else if (abIter.HasChange && !bcIter.HasChange)
            {
                // Changed a->b and then unchanged b->c.
                if (abBLength <= bcBLength)
                {
                    // Split the longer unchanged span into change + remainder.
                    AddReplace(pendingALength + aLength, pendingCLength + abBLength);
                    pendingALength = pendingCLength = 0;
                    cLength = bcBLength -= abBLength;
                    abBLength = 0;
                    continue;
                }
                // Handle the shorter unchanged span below like a change.
            }
            else
            {
                // both abIter.hasChange() && bcIter.hasChange()
                if (abBLength == bcBLength)
                {
                    // Changes on both sides up to the same position. Emit & reset.
                    AddReplace(pendingALength + aLength, pendingCLength + cLength);
                    pendingALength = pendingCLength = 0;
                    abBLength = bcBLength = 0;
                    continue;
                }
            }
            // Accumulate the a->c change, reset the shorter side,
            // keep a remainder of the longer one.
            pendingALength += aLength;
            pendingCLength += cLength;
            if (abBLength < bcBLength)
            {
                bcBLength -= abBLength;
                cLength = abBLength = 0;
            }
            else
            {
                // ab_bLength > bc_bLength
                abBLength -= bcBLength;
                aLength = bcBLength = 0;
            }
        }
        if (pendingALength != 0 || pendingCLength != 0)
        {
            AddReplace(pendingALength, pendingCLength);
        }
        CopyErrorTo(ref errorCode);
        return this;
    }

    private void SetLastUnit(int last) => _array[_length - 1] = (ushort)last;

    private int LastUnit() => _length > 0 ? _array[_length - 1] : 0xffff;

    private void Append(int r)
    {
        if (_length < _capacity || GrowArray())
        {
            _array[_length++] = (ushort)r;
        }
    }

    private bool GrowArray()
    {
        int newCapacity;
        if (_capacity == StackCapacity)
        {
            newCapacity = 2000;
        }
        else if (_capacity == int.MaxValue)
        {
            // Not U_BUFFER_OVERFLOW_ERROR because that could be confused on a string transform API
            // with a result-string-buffer overflow.
            _errorCode = UErrorCode.IndexOutofboundsError;
            return false;
        }
        else if (_capacity >= (int.MaxValue / 2))
        {
            newCapacity = int.MaxValue;
        }
        else
        {
            newCapacity = 2 * _capacity;
        }
        // Grow by at least 5 units so that a maximal change record will fit.
        if ((newCapacity - _capacity) < 5)
        {
            _errorCode = UErrorCode.IndexOutofboundsError;
            return false;
        }
        var newArray = new ushort[newCapacity];
        Array.Copy(_array, newArray, _length);
        _array = newArray;
        _capacity = newCapacity;
        return true;
    }

    // ---------------------------------------------------------------------
    // subako_nlp/unicode/icu_edits.h
    // ---------------------------------------------------------------------

    /// <summary>
    /// Maps a source index to destination index using the given edits iterator.
    /// Throws Internal if the underlying ICU operation fails.
    /// </summary>
    public static int MapForward(Iterator it, int src)
    {
        UErrorCode errorCode = UErrorCode.ZeroError;
        int dest = it.DestinationIndexFromSourceIndex(src, ref errorCode);
        if (Icu.Failure(errorCode))
        {
            throw Status.Internal("destinationIndexFromSourceIndex failed: " + Icu.ErrorName(errorCode));
        }
        return dest;
    }

    /// <summary>
    /// Maps a destination index back to source index using the given edits iterator.
    /// Throws Internal if the underlying ICU operation fails.
    /// </summary>
    public static int MapBack(Iterator it, int dest)
    {
        UErrorCode errorCode = UErrorCode.ZeroError;
        int source = it.SourceIndexFromDestinationIndex(dest, ref errorCode);
        if (Icu.Failure(errorCode))
        {
            throw Status.Internal("sourceIndexFromDestinationIndex failed: " + Icu.ErrorName(errorCode));
        }
        return source;
    }

    /// <summary>
    /// Appends all edits from <paramref name="source"/> onto <paramref name="target"/>.
    /// Throws if either <paramref name="source"/> has an error or adding edits to
    /// <paramref name="target"/> fails.
    ///
    /// If append string <c>b</c> to string <c>a</c> (<c>a.append(b)</c>), then the
    /// corresponding edits should be appended as <c>AppendEdits(b_edits, a_edits)</c>.
    ///
    /// Note that the order of arguments is reversed compared to <c>absl::StrAppend</c>.
    /// </summary>
    public static void AppendEdits(IcuEdits source, IcuEdits target)
    {
        UErrorCode errorCode = UErrorCode.ZeroError;
        if (source.CopyErrorTo(ref errorCode))
        {
            throw Status.Internal("Source edits has error: " + Icu.ErrorName(errorCode));
        }
        if (target.CopyErrorTo(ref errorCode))
        {
            throw Status.Internal("Target edits has error: " + Icu.ErrorName(errorCode));
        }
        if (ReferenceEquals(target, source))
        {
            IcuEdits sourceCopy = source.Clone();
            AppendEdits(sourceCopy, target);
            return;
        }
        Iterator iter = source.GetFineIterator();
        while (iter.Next(ref errorCode))
        {
            if (iter.HasChange)
            {
                target.AddReplace(iter.OldLength, iter.NewLength);
            }
            else
            {
                target.AddUnchanged(iter.OldLength);
            }
        }
        if (Icu.Failure(errorCode))
        {
            throw Status.Internal("Edits iteration failed: " + Icu.ErrorName(errorCode));
        }
        if (target.CopyErrorTo(ref errorCode))
        {
            throw Status.Internal("Failed to append edits: " + Icu.ErrorName(errorCode));
        }
    }

    /// <summary>
    /// Concatenates <paramref name="a"/> and <paramref name="b"/> and returns the resulting edits.
    /// The resulting edits represent the edits of the string <c>a + b</c>.
    /// </summary>
    public static IcuEdits ConcatEdits(IcuEdits a, IcuEdits b)
    {
        IcuEdits result = a.Clone();
        AppendEdits(b, result);
        return result;
    }

    /// <summary>
    /// Composes two edit sequences: <paramref name="first"/> (A -&gt; A') followed by
    /// <paramref name="second"/> (A' -&gt; A''). The result represents the combined
    /// transformation (A -&gt; A''). Throws if the edit sequences are inconsistent
    /// (InvalidArgument) or have errors (Internal).
    /// </summary>
    public static IcuEdits ComposeEdits(IcuEdits first, IcuEdits second)
    {
        UErrorCode errorCode = UErrorCode.ZeroError;
        if (first.CopyErrorTo(ref errorCode))
        {
            throw Status.Internal("icu::Edits error in first edits: " + Icu.ErrorName(errorCode));
        }
        if (second.CopyErrorTo(ref errorCode))
        {
            throw Status.Internal("icu::Edits error in second edits: " + Icu.ErrorName(errorCode));
        }
        var result = new IcuEdits();
        result.MergeAndAppend(first, second, ref errorCode);
        if (Icu.Failure(errorCode))
        {
            if (errorCode == UErrorCode.IllegalArgumentError)
            {
                throw Status.InvalidArgument("Failed to compose edits");
            }
            throw Status.Internal("Failed to compose edits: " + Icu.ErrorName(errorCode));
        }
        if (result.CopyErrorTo(ref errorCode))
        {
            throw Status.Internal("icu::Edits error in composed result: " + Icu.ErrorName(errorCode));
        }
        return result;
    }

    /// <summary>
    /// Returns a human-readable debug string representation of the edits
    /// (e.g. "{icu::Edits: =3 2->4}" or "{icu::Edits: +2}").
    /// </summary>
    public static string EditsDebugString(IcuEdits edits)
    {
        UErrorCode errorCode = UErrorCode.ZeroError;
        if (edits.CopyErrorTo(ref errorCode))
        {
            return "{icu::Edits: ERROR:" + Icu.ErrorName(errorCode) + "}";
        }
        var output = new StringBuilder("{icu::Edits:");
        Iterator it = edits.GetFineIterator();
        while (it.Next(ref errorCode))
        {
            if (!it.HasChange)
            {
                output.Append(" =").Append(it.OldLength);
            }
            else if (it.OldLength == 0)
            {
                output.Append(" +").Append(it.NewLength);
            }
            else if (it.NewLength == 0)
            {
                output.Append(" -").Append(it.OldLength);
            }
            else
            {
                output.Append(' ').Append(it.OldLength).Append("->").Append(it.NewLength);
            }
        }
        if (Icu.Failure(errorCode))
        {
            output.Append(" ERROR:").Append(Icu.ErrorName(errorCode));
        }
        output.Append('}');
        return output.ToString();
    }

    /// <summary>Debug string; same as <see cref="EditsDebugString"/>.</summary>
    public override string ToString() => EditsDebugString(this);

    /// <summary>
    /// Access to the list of edits (port of <c>icu::Edits::Iterator</c>).
    ///
    /// At any moment in time, an instance of this class points to a single
    /// edit: a "window" into a span of the source string and the corresponding
    /// span of the destination string. The source string span starts at
    /// <see cref="SourceIndex"/> and runs for <see cref="OldLength"/> units; the
    /// destination string span starts at <see cref="DestinationIndex"/> and
    /// runs for <see cref="NewLength"/> units.
    ///
    /// The iterator can be moved between edits using <see cref="Next()"/>,
    /// <see cref="FindSourceIndex"/> and <see cref="FindDestinationIndex"/>.
    /// The iterator refers to the edits array as it was when it was created.
    /// </summary>
    public sealed class Iterator
    {
        private readonly ushort[] _array;
        private int _index;
        private readonly int _length;
        // 0 if we are not within compressed equal-length changes.
        // Otherwise the number of remaining changes, including the current one.
        private int _remaining;
        private readonly bool _onlyChanges;
        private readonly bool _coarse;
        private sbyte _dir;  // iteration direction: back(<0), initial(0), forward(>0)
        private bool _changed;
        private int _oldLength;
        private int _newLength;
        private int _srcIndex;
        private int _replIndex;
        private int _destIndex;

        /// <summary>Default constructor, empty iterator.</summary>
        public Iterator()
            : this(Array.Empty<ushort>(), 0, false, false)
        {
        }

        internal Iterator(ushort[] a, int len, bool oc, bool crs)
        {
            _array = a;
            _length = len;
            _onlyChanges = oc;
            _coarse = crs;
        }

        /// <summary>Copy constructor.</summary>
        public Iterator(Iterator other)
        {
            _array = other._array;
            _index = other._index;
            _length = other._length;
            _remaining = other._remaining;
            _onlyChanges = other._onlyChanges;
            _coarse = other._coarse;
            _dir = other._dir;
            _changed = other._changed;
            _oldLength = other._oldLength;
            _newLength = other._newLength;
            _srcIndex = other._srcIndex;
            _replIndex = other._replIndex;
            _destIndex = other._destIndex;
        }

        /// <summary>Returns a copy of this iterator.</summary>
        public Iterator Clone() => new(this);

        /// <summary>Advances the iterator to the next edit. Returns true if there is another edit.</summary>
        public bool Next(ref UErrorCode errorCode) => Next(_onlyChanges, ref errorCode);

        /// <summary>Advances the iterator to the next edit (throws on error). Returns true if there is another edit.</summary>
        public bool Next()
        {
            UErrorCode errorCode = UErrorCode.ZeroError;
            bool result = Next(_onlyChanges, ref errorCode);
            Icu.ThrowIfFailure(errorCode, "Edits::Iterator::next");
            return result;
        }

        /// <summary>
        /// Moves the iterator to the edit that contains the source index.
        /// The source index may be found in a no-change edit even if normal
        /// iteration would skip no-change edits. Normal iteration can continue
        /// from a found edit.
        ///
        /// The iterator state before this search logically does not matter.
        /// (It may affect the performance of the search.)
        /// </summary>
        public bool FindSourceIndex(int i, ref UErrorCode errorCode) => FindIndex(i, true, ref errorCode) == 0;

        /// <summary>Moves the iterator to the edit that contains the destination index.</summary>
        public bool FindDestinationIndex(int i, ref UErrorCode errorCode) => FindIndex(i, false, ref errorCode) == 0;

        /// <summary>
        /// true if this edit replaces <see cref="OldLength"/> units with
        /// <see cref="NewLength"/> different ones; false if
        /// <see cref="OldLength"/> units remain unchanged.
        /// </summary>
        public bool HasChange => _changed;

        /// <summary>The number of units in the original string which are replaced or remain unchanged.</summary>
        public int OldLength => _oldLength;

        /// <summary>The number of units in the modified string, if <see cref="HasChange"/> is true. Same as <see cref="OldLength"/> otherwise.</summary>
        public int NewLength => _newLength;

        /// <summary>The current index into the source string.</summary>
        public int SourceIndex => _srcIndex;

        /// <summary>The current index into the replacement-characters-only string, not counting unchanged spans.</summary>
        public int ReplacementIndex => _replIndex;

        /// <summary>The current index into the full destination string.</summary>
        public int DestinationIndex => _destIndex;

        /// <summary>
        /// Computes the destination index corresponding to the given source
        /// index. If the source index is inside a change edit (not at its
        /// start), then the destination index at the end of that edit is
        /// returned, since there is no information about index mapping inside
        /// a change edit.
        /// </summary>
        public int DestinationIndexFromSourceIndex(int i, ref UErrorCode errorCode)
        {
            int where = FindIndex(i, true, ref errorCode);
            if (where < 0)
            {
                // Error or before the string.
                return 0;
            }
            if (where > 0 || i == _srcIndex)
            {
                // At or after string length, or at start of the found span.
                return _destIndex;
            }
            if (_changed)
            {
                // In a change span, map to its end.
                return _destIndex + _newLength;
            }
            else
            {
                // In an unchanged span, offset 1:1 within it.
                return _destIndex + (i - _srcIndex);
            }
        }

        /// <summary>
        /// Computes the source index corresponding to the given destination
        /// index. If the destination index is inside a change edit (not at its
        /// start), then the source index at the end of that edit is returned,
        /// since there is no information about index mapping inside a change
        /// edit.
        /// </summary>
        public int SourceIndexFromDestinationIndex(int i, ref UErrorCode errorCode)
        {
            int where = FindIndex(i, false, ref errorCode);
            if (where < 0)
            {
                // Error or before the string.
                return 0;
            }
            if (where > 0 || i == _destIndex)
            {
                // At or after string length, or at start of the found span.
                return _srcIndex;
            }
            if (_changed)
            {
                // In a change span, map to its end.
                return _srcIndex + _oldLength;
            }
            else
            {
                // In an unchanged span, offset within it.
                return _srcIndex + (i - _destIndex);
            }
        }

        /// <summary>A string representation of the current edit (ICU's internal toString).</summary>
        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.Append("{ src[").Append(_srcIndex).Append("..").Append(_srcIndex + _oldLength);
            sb.Append(_changed ? "] ⇝ dest[" : "] ≡ dest[");
            sb.Append(_destIndex).Append("..").Append(_destIndex + _newLength);
            if (_changed)
            {
                sb.Append("], repl[").Append(_replIndex).Append("..").Append(_replIndex + _newLength).Append("] }");
            }
            else
            {
                sb.Append("] (no-change) }");
            }
            return sb.ToString();
        }

        private int ReadLength(int head)
        {
            if (head < LengthIn1Trail)
            {
                return head;
            }
            else if (head < LengthIn2Trail)
            {
                return _array[_index++] & 0x7fff;
            }
            else
            {
                int len = ((head & 1) << 30) |
                          ((_array[_index] & 0x7fff) << 15) |
                          (_array[_index + 1] & 0x7fff);
                _index += 2;
                return len;
            }
        }

        private void UpdateNextIndexes()
        {
            _srcIndex += _oldLength;
            if (_changed)
            {
                _replIndex += _newLength;
            }
            _destIndex += _newLength;
        }

        private void UpdatePreviousIndexes()
        {
            _srcIndex -= _oldLength;
            if (_changed)
            {
                _replIndex -= _newLength;
            }
            _destIndex -= _newLength;
        }

        private bool NoNext()
        {
            // No change before or beyond the string.
            _dir = 0;
            _changed = false;
            _oldLength = _newLength = 0;
            return false;
        }

        private bool Next(bool onlyChanges, ref UErrorCode errorCode)
        {
            // Forward iteration: Update the string indexes to the limit of the current span,
            // and post-increment-read array units to assemble a new span.
            // Leaves the array index one after the last unit of that span.
            if (Icu.Failure(errorCode)) { return false; }
            // We have an errorCode in case we need to start guarding against integer overflows.
            // It is also convenient for caller loops if we bail out when an error was set elsewhere.
            if (_dir > 0)
            {
                UpdateNextIndexes();
            }
            else
            {
                if (_dir < 0)
                {
                    // Turn around from previous() to next().
                    // Post-increment-read the same span again.
                    if (_remaining > 0)
                    {
                        // Fine-grained iterator:
                        // Stay on the current one of a sequence of compressed changes.
                        ++_index;  // next() rests on the index after the sequence unit.
                        _dir = 1;
                        return true;
                    }
                }
                _dir = 1;
            }
            if (_remaining >= 1)
            {
                // Fine-grained iterator: Continue a sequence of compressed changes.
                if (_remaining > 1)
                {
                    --_remaining;
                    return true;
                }
                _remaining = 0;
            }
            if (_index >= _length)
            {
                return NoNext();
            }
            int u = _array[_index++];
            if (u <= MaxUnchanged)
            {
                // Combine adjacent unchanged ranges.
                _changed = false;
                _oldLength = u + 1;
                while (_index < _length && (u = _array[_index]) <= MaxUnchanged)
                {
                    ++_index;
                    _oldLength += u + 1;
                }
                _newLength = _oldLength;
                if (onlyChanges)
                {
                    UpdateNextIndexes();
                    if (_index >= _length)
                    {
                        return NoNext();
                    }
                    // already fetched u > MAX_UNCHANGED at index
                    ++_index;
                }
                else
                {
                    return true;
                }
            }
            _changed = true;
            if (u <= MaxShortChange)
            {
                int oldLen = u >> 12;
                int newLen = (u >> 9) & MaxShortChangeNewLength;
                int num = (u & ShortChangeNumMask) + 1;
                if (_coarse)
                {
                    _oldLength = num * oldLen;
                    _newLength = num * newLen;
                }
                else
                {
                    // Split a sequence of changes that was compressed into one unit.
                    _oldLength = oldLen;
                    _newLength = newLen;
                    if (num > 1)
                    {
                        _remaining = num;  // This is the first of two or more changes.
                    }
                    return true;
                }
            }
            else
            {
                _oldLength = ReadLength((u >> 6) & 0x3f);
                _newLength = ReadLength(u & 0x3f);
                if (!_coarse)
                {
                    return true;
                }
            }
            // Combine adjacent changes.
            while (_index < _length && (u = _array[_index]) > MaxUnchanged)
            {
                ++_index;
                if (u <= MaxShortChange)
                {
                    int num = (u & ShortChangeNumMask) + 1;
                    _oldLength += (u >> 12) * num;
                    _newLength += ((u >> 9) & MaxShortChangeNewLength) * num;
                }
                else
                {
                    _oldLength += ReadLength((u >> 6) & 0x3f);
                    _newLength += ReadLength(u & 0x3f);
                }
            }
            return true;
        }

        private bool Previous(ref UErrorCode errorCode)
        {
            // Backward iteration: Pre-decrement-read array units to assemble a new span,
            // then update the string indexes to the start of that span.
            // Leaves the array index on the head unit of that span.
            if (Icu.Failure(errorCode)) { return false; }
            // We have an errorCode in case we need to start guarding against integer overflows.
            // It is also convenient for caller loops if we bail out when an error was set elsewhere.
            if (_dir >= 0)
            {
                if (_dir > 0)
                {
                    // Turn around from next() to previous().
                    // Set the string indexes to the span limit and
                    // pre-decrement-read the same span again.
                    if (_remaining > 0)
                    {
                        // Fine-grained iterator:
                        // Stay on the current one of a sequence of compressed changes.
                        --_index;  // previous() rests on the sequence unit.
                        _dir = -1;
                        return true;
                    }
                    UpdateNextIndexes();
                }
                _dir = -1;
            }
            if (_remaining > 0)
            {
                // Fine-grained iterator: Continue a sequence of compressed changes.
                int u0 = _array[_index];
                if (_remaining <= (u0 & ShortChangeNumMask))
                {
                    ++_remaining;
                    UpdatePreviousIndexes();
                    return true;
                }
                _remaining = 0;
            }
            if (_index <= 0)
            {
                return NoNext();
            }
            int u = _array[--_index];
            if (u <= MaxUnchanged)
            {
                // Combine adjacent unchanged ranges.
                _changed = false;
                _oldLength = u + 1;
                while (_index > 0 && (u = _array[_index - 1]) <= MaxUnchanged)
                {
                    --_index;
                    _oldLength += u + 1;
                }
                _newLength = _oldLength;
                // No need to handle onlyChanges as long as previous() is called only from findIndex().
                UpdatePreviousIndexes();
                return true;
            }
            _changed = true;
            if (u <= MaxShortChange)
            {
                int oldLen = u >> 12;
                int newLen = (u >> 9) & MaxShortChangeNewLength;
                int num = (u & ShortChangeNumMask) + 1;
                if (_coarse)
                {
                    _oldLength = num * oldLen;
                    _newLength = num * newLen;
                }
                else
                {
                    // Split a sequence of changes that was compressed into one unit.
                    _oldLength = oldLen;
                    _newLength = newLen;
                    if (num > 1)
                    {
                        _remaining = 1;  // This is the last of two or more changes.
                    }
                    UpdatePreviousIndexes();
                    return true;
                }
            }
            else
            {
                if (u <= 0x7fff)
                {
                    // The change is encoded in u alone.
                    _oldLength = ReadLength((u >> 6) & 0x3f);
                    _newLength = ReadLength(u & 0x3f);
                }
                else
                {
                    // Back up to the head of the change, read the lengths,
                    // and reset the index to the head again.
                    while ((u = _array[--_index]) > 0x7fff) { }
                    int headIndex = _index++;
                    _oldLength = ReadLength((u >> 6) & 0x3f);
                    _newLength = ReadLength(u & 0x3f);
                    _index = headIndex;
                }
                if (!_coarse)
                {
                    UpdatePreviousIndexes();
                    return true;
                }
            }
            // Combine adjacent changes.
            while (_index > 0 && (u = _array[_index - 1]) > MaxUnchanged)
            {
                --_index;
                if (u <= MaxShortChange)
                {
                    int num = (u & ShortChangeNumMask) + 1;
                    _oldLength += (u >> 12) * num;
                    _newLength += ((u >> 9) & MaxShortChangeNewLength) * num;
                }
                else if (u <= 0x7fff)
                {
                    // Read the lengths, and reset the index to the head again.
                    int headIndex = _index++;
                    _oldLength += ReadLength((u >> 6) & 0x3f);
                    _newLength += ReadLength(u & 0x3f);
                    _index = headIndex;
                }
            }
            UpdatePreviousIndexes();
            return true;
        }

        private int FindIndex(int i, bool findSource, ref UErrorCode errorCode)
        {
            if (Icu.Failure(errorCode) || i < 0) { return -1; }
            int spanStart, spanLength;
            if (findSource)
            {
                // find source index
                spanStart = _srcIndex;
                spanLength = _oldLength;
            }
            else
            {
                // find destination index
                spanStart = _destIndex;
                spanLength = _newLength;
            }
            if (i < spanStart)
            {
                if (i >= (spanStart / 2))
                {
                    // Search backwards.
                    for (; ; )
                    {
                        // Always true because i>=0 and the first span starts at 0.
                        Previous(ref errorCode);
                        spanStart = findSource ? _srcIndex : _destIndex;
                        if (i >= spanStart)
                        {
                            // The index is in the current span.
                            return 0;
                        }
                        if (_remaining > 0)
                        {
                            // Is the index in one of the remaining compressed edits?
                            // spanStart is the start of the current span, first of the remaining ones.
                            spanLength = findSource ? _oldLength : _newLength;
                            int u = _array[_index];
                            int num = (u & ShortChangeNumMask) + 1 - _remaining;
                            int len = num * spanLength;
                            if (i >= (spanStart - len))
                            {
                                int n = ((spanStart - i - 1) / spanLength) + 1;
                                // 1 <= n <= num
                                _srcIndex -= n * _oldLength;
                                _replIndex -= n * _newLength;
                                _destIndex -= n * _newLength;
                                _remaining += n;
                                return 0;
                            }
                            // Skip all of these edits at once.
                            _srcIndex -= num * _oldLength;
                            _replIndex -= num * _newLength;
                            _destIndex -= num * _newLength;
                            _remaining = 0;
                        }
                    }
                }
                // Reset the iterator to the start.
                _dir = 0;
                _index = _remaining = _oldLength = _newLength = _srcIndex = _replIndex = _destIndex = 0;
            }
            else if (i < (spanStart + spanLength))
            {
                // The index is in the current span.
                return 0;
            }
            while (Next(false, ref errorCode))
            {
                if (findSource)
                {
                    spanStart = _srcIndex;
                    spanLength = _oldLength;
                }
                else
                {
                    spanStart = _destIndex;
                    spanLength = _newLength;
                }
                if (i < (spanStart + spanLength))
                {
                    // The index is in the current span.
                    return 0;
                }
                if (_remaining > 1)
                {
                    // Is the index in one of the remaining compressed edits?
                    // spanStart is the start of the current span, first of the remaining ones.
                    int len = _remaining * spanLength;
                    if (i < (spanStart + len))
                    {
                        int n = (i - spanStart) / spanLength;  // 1 <= n <= remaining - 1
                        _srcIndex += n * _oldLength;
                        _replIndex += n * _newLength;
                        _destIndex += n * _newLength;
                        _remaining -= n;
                        return 0;
                    }
                    // Make next() skip all of these edits at once.
                    _oldLength *= _remaining;
                    _newLength *= _remaining;
                    _remaining = 0;
                }
            }
            return 1;
        }
    }
}
