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

// C# port of gloop/util/coding/shrunk-array_unittest.cc (the gloop
// ShrunkArray writer and reader are ported in Subako.Nlp.Hamlex.ShrunkArray).
// Only `UnalignedLittleEndianReader` is ported, so the C++ `PerReader`
// parameterization is replaced by always storing the shrunk array at an
// unaligned (odd) byte offset. The benchmarks are not ported.

using System.Buffers.Binary;
using Subako.Nlp.Hamlex;

namespace Subako.Nlp.Tests.Hamlex;

public class ShrunkArrayTest
{
    private readonly ulong[] _decodeKey = new ulong[2];
    private readonly List<ulong> _shrunkVector = [];
    private ShrunkArray.UnalignedLittleEndianReader _reader = new();
    private ReadOnlyMemory<byte> _shrunkArray;

    // Stores `vector` as little-endian bytes at an odd offset.
    private static ReadOnlyMemory<byte> Copy(IReadOnlyList<ulong> vector)
    {
        var buffer = new byte[vector.Count * 8 + 1];
        for (int i = 0; i < vector.Count; ++i)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(buffer.AsSpan(1 + i * 8), vector[i]);
        }
        return buffer.AsMemory(1);
    }

    private void CopyAndBind(int outSize)
    {
        Assert.Equal(outSize, _shrunkVector.Count);
        _shrunkArray = Copy(_shrunkVector);
        _reader.Bind(_shrunkArray, _decodeKey[0], _decodeKey[1]);
    }

    // When verifying the shrunk array, we read it both backwards and forwards
    // to exercise both the serial and non-serial code paths.
    private void ShrinkAndVerify(ulong[] input, int outSize)
    {
        ShrunkArray.Write(input, 3, _decodeKey, _shrunkVector);
        CopyAndBind(outSize);
        VerifyAll(_reader, input);
    }

    private static void VerifyAll(ShrunkArray.UnalignedLittleEndianReader reader, ulong[] input)
    {
        for (int i = -input.Length + 1; i < input.Length; ++i)
        {
            Assert.Equal(input[Math.Abs(i)], reader.Get(Math.Abs(i)));
        }
    }

    [Fact]
    public void Rebind()
    {
        ulong[] in1 = [0xFFFF, 42, 0, 999, 0, 0xFFFF, 999, 42];
        ulong[] in2 = [0x0123456789ABCDEF, 0xFEDCBA9876543210];

        var shrunkVector1 = new List<ulong>();
        var shrunkVector2 = new List<ulong>();
        var decodeKey1 = new ulong[2];
        var decodeKey2 = new ulong[2];

        ShrunkArray.Write(in1, 3, decodeKey1, shrunkVector1);
        Assert.Single(shrunkVector1);
        ReadOnlyMemory<byte> shrunkArray1 = Copy(shrunkVector1);

        ShrunkArray.Write(in2, 3, decodeKey2, shrunkVector2);
        Assert.Equal(2, shrunkVector2.Count);
        ReadOnlyMemory<byte> shrunkArray2 = Copy(shrunkVector2);

        _reader.Bind(shrunkArray1, decodeKey1[0], decodeKey1[1]);
        VerifyAll(_reader, in1);
        _reader.Bind(shrunkArray2, decodeKey2[0], decodeKey2[1]);
        VerifyAll(_reader, in2);
        _reader.Bind(shrunkArray1, decodeKey1[0], decodeKey1[1]);
        VerifyAll(_reader, in1);
        _reader.Bind(shrunkArray2, decodeKey2[0], decodeKey2[1]);
        VerifyAll(_reader, in2);

        Assert.Equal(in1[5], _reader.Get(shrunkArray1, decodeKey1[0], decodeKey1[1], 5));
        Assert.Equal(in2[1], _reader.Get(shrunkArray2, decodeKey2[0], decodeKey2[1], 1));
        Assert.Equal(in1[3], _reader.Get(shrunkArray1, decodeKey1[0], decodeKey1[1], 3));
        Assert.Equal(in2[0], _reader.Get(shrunkArray2, decodeKey2[0], decodeKey2[1], 0));
    }

    [Fact]
    public void SharedVector()
    {
        ulong[] in1 = [0xFFFF, 42, 0, 999, 0, 0xFFFF, 999, 42];
        ulong[] in2 = [0x0123456789ABCDEF, 0xFEDCBA9876543210];

        var decodeKey1 = new ulong[2];
        var decodeKey2 = new ulong[2];
        _shrunkVector.Add(0);
        ShrunkArray.Write(in1, 3, decodeKey1, _shrunkVector);
        _shrunkVector.Add(1);
        ShrunkArray.Write(in2, 3, decodeKey2, _shrunkVector);
        _shrunkVector.Add(2);
        Assert.Equal(1 + 2 + 3, _shrunkVector.Count);
        _shrunkArray = Copy(_shrunkVector);
        _reader.Bind(_shrunkArray, decodeKey1[0], decodeKey1[1]);
        VerifyAll(_reader, in1);
        _reader.Bind(_shrunkArray, decodeKey2[0], decodeKey2[1]);
        VerifyAll(_reader, in2);
    }

    [Fact]
    public void Complexity()
    {
        var input = new ulong[128];
        for (int i = 0; i < 32; ++i) input[i] = (ulong)(64 + i % 16);
        for (int i = 32; i < 128; ++i) input[i] = 99;

        _shrunkVector.Clear();
        ShrunkArray.Write(input, 3, _decodeKey, _shrunkVector);
        Assert.Equal(9, _shrunkVector.Count);
        _shrunkArray = Copy(_shrunkVector);
        _reader.Bind(_shrunkArray, _decodeKey[0], _decodeKey[1]);
        VerifyAll(_reader, input);

        // Save that reader for testing Bind1() below.
        var savedReader = _reader;
        _reader = new ShrunkArray.UnalignedLittleEndianReader();

        _shrunkVector.Clear();
        ShrunkArray.Write(input, 2, _decodeKey, _shrunkVector);
        Assert.Equal(12, _shrunkVector.Count);
        _shrunkArray = Copy(_shrunkVector);
        _reader.Bind(_shrunkArray, _decodeKey[0], _decodeKey[1]);
        VerifyAll(_reader, input);

        _shrunkVector.Clear();
        ShrunkArray.Write(input, 1, _decodeKey, _shrunkVector);
        Assert.Equal(14, _shrunkVector.Count);
        _shrunkArray = Copy(_shrunkVector);
        _reader.Bind(_shrunkArray, _decodeKey[0], _decodeKey[1]);
        VerifyAll(_reader, input);

        // Test Bind1(), and try to distract it with remnants of the complexity
        // 3 reader, and with garbage in decode_key_[1], all of which is
        // supposed to be ignored. (Bind1() does not take decode_key_[1] here.)
        Assert.Equal(0ul, _decodeKey[1]);
        savedReader.Bind1(_shrunkArray, _decodeKey[0]);
        VerifyAll(savedReader, input);
    }

    [Fact]
    public void SharedGet()
    {
        // We copy the input data from the FourFreqsFourWidthsA test, because we
        // know it yields a shrunk array with multiple profiles, and hence with
        // an index, which is where the caching in Get() comes into play.
        ulong[] input = FourFreqsFourWidthsAIn;
        ShrunkArray.Write(input, 3, _decodeKey, _shrunkVector);
        CopyAndBind(72);

        const int kNumThreads = 10;
        var verified = new bool[kNumThreads];
        var threads = new Thread[kNumThreads];
        for (int t = 0; t < kNumThreads; ++t)
        {
            int thread = t;
            threads[t] = new Thread(() =>
            {
                for (int j = 0; j < 1000; ++j)
                {
                    for (int i = -input.Length + 1; i < input.Length; ++i)
                    {
                        if (_reader.SharedGet(Math.Abs(i)) != input[Math.Abs(i)])
                        {
                            verified[thread] = false;
                            return;
                        }
                    }
                }
                verified[thread] = true;
            });
            threads[t].Start();
        }
        for (int t = 0; t < kNumThreads; ++t)
        {
            threads[t].Join();
            Assert.True(verified[t]);
        }
    }

    [Fact]
    public void InvalidKeys()
    {
        // We need a dummy shrunk array to bind to.
        ReadOnlyMemory<byte> dummyArray = new byte[8];

        // 1. width_main_[3] > 64 in Bind
        Assert.Contains("width_main_",
                        Assert.ThrowsAny<Exception>(() => _reader.Bind(dummyArray, 65, 0)).Message);

        // 2. width_main_[3] > 64 in Bind1
        Assert.Contains("width_main_", Assert.ThrowsAny<Exception>(() => _reader.Bind1(dummyArray, 65)).Message);

        // 3. index_present = true, but offset_lex_[0] not 64-bit aligned
        Assert.Contains("offset_lex_",
                        Assert.ThrowsAny<Exception>(() => _reader.Bind(dummyArray, 1ul << 13, 1ul << 63)).Message);

        // 4. Bind1 with non-zero lexicon width in dk0
        Assert.Contains("dk0 >> 7", Assert.ThrowsAny<Exception>(() => _reader.Bind1(dummyArray, 1ul << 7)).Message);
    }

    [Fact]
    public void Empty()
    {
        ShrinkAndVerify(EmptyIn, 0);
    }

    [Fact]
    public void OneZero()
    {
        ShrinkAndVerify(OneZeroIn, 0);
    }

    [Fact]
    public void OneNonzero()
    {
        ShrinkAndVerify(OneNonzeroIn, 1);
    }

    [Fact]
    public void MaxSpan()
    {
        ShrinkAndVerify(MaxSpanIn, 2);
    }

    [Fact]
    public void TwoPositionsTwoWidths()
    {
        ShrinkAndVerify(TwoPositionsTwoWidthsIn, 1);
    }

    [Fact]
    public void TwoPositionsOneWidth()
    {
        ShrinkAndVerify(TwoPositionsOneWidthIn, 1);
    }

    [Fact]
    public void TwoPositionsOneValue()
    {
        ShrinkAndVerify(TwoPositionsOneValueIn, 1);
    }

    [Fact]
    public void NoRepetitionOneWidth()
    {
        ShrinkAndVerify(NoRepetitionOneWidthIn, 7);
    }

    [Fact]
    public void NoRepetitionTwoWidths()
    {
        ShrinkAndVerify(NoRepetitionTwoWidthsIn, 12);
    }

    [Fact]
    public void NoRepetitionFourWidths()
    {
        ShrinkAndVerify(NoRepetitionFourWidthsIn, 12);
    }

    [Fact]
    public void ManyUniqueOneRepeatedOneWidth()
    {
        ShrinkAndVerify(ManyUniqueOneRepeatedOneWidthIn, 14);
    }

    [Fact]
    public void ManyUniqueFourRepeatedFourWidths()
    {
        ShrinkAndVerify(ManyUniqueFourRepeatedFourWidthsIn, 20);
    }

    [Fact]
    public void NoneUniqueOneFrequentOneWidth()
    {
        ShrinkAndVerify(NoneUniqueOneFrequentOneWidthIn, 9);
    }

    [Fact]
    public void NoneUniqueOneVeryFrequentOneWidth()
    {
        ShrinkAndVerify(NoneUniqueOneVeryFrequentOneWidthIn, 10);
    }

    [Fact]
    public void FourFreqsFourWidthsA()
    {
        ShrinkAndVerify(FourFreqsFourWidthsAIn, 72);
    }

    [Fact]
    public void FourFreqsFourWidthsB()
    {
        ShrinkAndVerify(FourFreqsFourWidthsBIn, 66);
    }

    [Fact]
    public void ManySmallManyRepeatedManyUniqueThreeWidths()
    {
        ShrinkAndVerify(ManySmallManyRepeatedManyUniqueThreeWidthsIn, 63);
    }

    [Fact]
    public void ManyRepeatedMostlyZeros()
    {
        ShrinkAndVerify(ManyRepeatedMostlyZerosIn, 15);
    }

    private static readonly ulong[] EmptyIn =
    [

    ];

    private static readonly ulong[] OneZeroIn =
    [
        0,
    ];

    private static readonly ulong[] OneNonzeroIn =
    [
        99999,
    ];

    private static readonly ulong[] MaxSpanIn =
    [
        0, 18446744073709551615,
    ];

    private static readonly ulong[] TwoPositionsTwoWidthsIn =
    [
        3999777000, 5,
    ];

    private static readonly ulong[] TwoPositionsOneWidthIn =
    [
        999777, 999555,
    ];

    private static readonly ulong[] TwoPositionsOneValueIn =
    [
        9999, 9999,
    ];

    private static readonly ulong[] NoRepetitionOneWidthIn =
    [
        5000, 5001, 5002, 5003, 5004, 5005, 5006, 5007,
        5008, 5009, 5010, 5011, 5012, 5013, 5014, 5015,
        5016, 5017, 5018, 5019, 5020, 5021, 5022, 5023,
        5024, 5025, 5026, 5027, 5028, 5029,
    ];

    private static readonly ulong[] NoRepetitionTwoWidthsIn =
    [
        100, 101, 102, 103, 104, 105, 106, 107,
        108, 109, 110, 111, 112, 113, 114, 999777000,
        999777001, 999777002, 999777003, 999777004, 999777005, 999777006, 999777007, 999777008,
        999777009, 999777010, 999777011, 999777012, 999777013, 999777014,
    ];

    private static readonly ulong[] NoRepetitionFourWidthsIn =
    [
        0, 1, 2, 3, 4, 5, 6, 7,
        1000, 1001, 1002, 1003, 1004, 1005, 1006, 1007,
        999000, 999001, 999002, 999003, 999004, 999005, 999006, 999007,
        999777555000, 999777555001, 999777555002, 999777555003, 999777555004, 999777555005, 999777555006, 999777555007,
    ];

    private static readonly ulong[] ManyUniqueOneRepeatedOneWidthIn =
    [
        444000, 444001, 444002, 444003, 444004, 444005, 444006, 444007,
        444008, 444009, 444010, 444011, 444012, 444013, 444014, 444015,
        444016, 444017, 444018, 444019, 444020, 444021, 444022, 444023,
        444024, 444025, 444026, 444027, 444028, 444029, 444030, 444031,
        499999, 499999, 499999, 499999, 499999, 499999, 499999, 499999,
        499999, 499999, 499999, 499999, 499999, 499999, 499999, 499999,
    ];

    private static readonly ulong[] ManyUniqueFourRepeatedFourWidthsIn =
    [
        50, 50, 50, 50, 50, 50, 50, 50,
        51, 52, 53, 54, 55, 56, 57, 58,
        555000, 555000, 555000, 555000, 555000, 555000, 555000, 555000,
        555001, 555002, 555003, 555004, 555005, 555006, 555007, 555008,
        555444000, 555444000, 555444000, 555444000, 555444000, 555444000, 555444000, 555444000,
        555444001, 555444002, 555444003, 555444004, 555444005, 555444006, 555444007, 555444008,
        555444333000, 555444333000, 555444333000, 555444333000, 555444333000, 555444333000, 555444333000, 555444333001,
        555444333002, 555444333003, 555444333004, 555444333005, 555444333006, 555444333007, 555444333008,
    ];

    private static readonly ulong[] NoneUniqueOneFrequentOneWidthIn =
    [
        444000, 444001, 444002, 444003, 444004, 444005, 444006, 444007,
        444008, 444009, 444010, 444011, 444012, 444013, 444014, 444015,
        444000, 444001, 444002, 444003, 444004, 444005, 444006, 444007,
        444008, 444009, 444010, 444011, 444012, 444013, 444014, 444015,
        499999, 499999, 499999, 499999, 499999, 499999, 499999, 499999,
    ];

    private static readonly ulong[] NoneUniqueOneVeryFrequentOneWidthIn =
    [
        444000, 444001, 444002, 444003, 444004, 444005, 444006, 444007,
        444008, 444009, 444010, 444011, 444012, 444013, 444014, 444015,
        444000, 444001, 444002, 444003, 444004, 444005, 444006, 444007,
        444008, 444009, 444010, 444011, 444012, 444013, 444014, 444015,
        499999, 499999, 499999, 499999, 499999, 499999, 499999, 499999,
        499999, 499999, 499999, 499999, 499999, 499999, 499999, 499999,
        499999, 499999, 499999, 499999, 499999, 499999, 499999, 499999,
    ];

    private static readonly ulong[] FourFreqsFourWidthsAIn =
    [
        128, 128, 129, 129, 130, 130, 131, 131,
        132, 132, 133, 133, 134, 134, 135, 135,
        136, 136, 137, 137, 138, 138, 139, 139,
        140, 140, 141, 141, 142, 142, 143, 143,
        22144, 22144, 22145, 22145, 22146, 22146, 22147, 22147,
        22148, 22148, 22149, 22149, 22150, 22150, 22151, 22151,
        22152, 22152, 22153, 22153, 22154, 22154, 22155, 22155,
        22156, 22156, 22157, 22157, 22158, 22158, 22159, 22159,
        2777160, 2777160, 2777161, 2777161, 2777162, 2777162, 2777163, 2777163,
        2777164, 2777164, 2777165, 2777165, 2777166, 2777166, 2777167, 2777167,
        2777168, 2777168, 2777169, 2777169, 2777170, 2777170, 2777171, 2777171,
        2777172, 2777172, 2777173, 2777173, 2777174, 2777174, 2777175, 2777175,
        444777176, 444777176, 444777177, 444777177, 444777178, 444777178, 444777179, 444777179,
        444777180, 444777180, 444777181, 444777181, 444777182, 444777182, 444777183, 444777183,
        444777184, 444777184, 444777185, 444777185, 444777186, 444777186, 444777187, 444777187,
        444777188, 444777188, 444777189, 444777189, 444777190, 444777190, 444777191, 444777191,
        224, 224, 224, 224, 224, 224, 224, 224,
        225, 225, 225, 225, 225, 225, 225, 225,
        226, 226, 226, 226, 226, 226, 226, 226,
        227, 227, 227, 227, 227, 227, 227, 227,
        22228, 22228, 22228, 22228, 22228, 22228, 22228, 22228,
        22229, 22229, 22229, 22229, 22229, 22229, 22229, 22229,
        22230, 22230, 22230, 22230, 22230, 22230, 22230, 22230,
        22231, 22231, 22231, 22231, 22231, 22231, 22231, 22231,
        2777232, 2777232, 2777232, 2777232, 2777232, 2777232, 2777232, 2777232,
        2777233, 2777233, 2777233, 2777233, 2777233, 2777233, 2777233, 2777233,
        2777234, 2777234, 2777234, 2777234, 2777234, 2777234, 2777234, 2777234,
        2777235, 2777235, 2777235, 2777235, 2777235, 2777235, 2777235, 2777235,
        444777236, 444777236, 444777236, 444777236, 444777236, 444777236, 444777236, 444777236,
        444777237, 444777237, 444777237, 444777237, 444777237, 444777237, 444777237, 444777237,
        444777238, 444777238, 444777238, 444777238, 444777238, 444777238, 444777238, 444777238,
        444777239, 444777239, 444777239, 444777239, 444777239, 444777239, 444777239, 444777239,
        248, 248, 248, 248, 248, 248, 248, 248,
        248, 248, 248, 248, 248, 248, 248, 248,
        248, 248, 248, 248, 248, 248, 248, 248,
        248, 248, 248, 248, 248, 248, 248, 248,
        22249, 22249, 22249, 22249, 22249, 22249, 22249, 22249,
        22249, 22249, 22249, 22249, 22249, 22249, 22249, 22249,
        22249, 22249, 22249, 22249, 22249, 22249, 22249, 22249,
        22249, 22249, 22249, 22249, 22249, 22249, 22249, 22249,
        2777250, 2777250, 2777250, 2777250, 2777250, 2777250, 2777250, 2777250,
        2777250, 2777250, 2777250, 2777250, 2777250, 2777250, 2777250, 2777250,
        2777250, 2777250, 2777250, 2777250, 2777250, 2777250, 2777250, 2777250,
        2777250, 2777250, 2777250, 2777250, 2777250, 2777250, 2777250, 2777250,
        444777251, 444777251, 444777251, 444777251, 444777251, 444777251, 444777251, 444777251,
        444777251, 444777251, 444777251, 444777251, 444777251, 444777251, 444777251, 444777251,
        444777251, 444777251, 444777251, 444777251, 444777251, 444777251, 444777251, 444777251,
        444777251, 444777251, 444777251, 444777251, 444777251, 444777251, 444777251, 444777251,
        254, 254, 254, 254, 254, 254, 254, 254,
        254, 254, 254, 254, 254, 254, 254, 254,
        254, 254, 254, 254, 254, 254, 254, 254,
        254, 254, 254, 254, 254, 254, 254, 254,
        254, 254, 254, 254, 254, 254, 254, 254,
        254, 254, 254, 254, 254, 254, 254, 254,
        254, 254, 254, 254, 254, 254, 254, 254,
        254, 254, 254, 254, 254, 254, 254, 254,
        254, 254, 254, 254, 254, 254, 254, 254,
        254, 254, 254, 254, 254, 254, 254, 254,
        254, 254, 254, 254, 254, 254, 254, 254,
        254, 254, 254, 254, 254, 254, 254, 254,
        254, 254, 254, 254, 254, 254, 254, 254,
        254, 254, 254, 254, 254, 254, 254, 254,
        254, 254, 254, 254, 254, 254, 254, 254,
        254, 254, 254, 254, 254, 254, 254, 254,
    ];

    private static readonly ulong[] FourFreqsFourWidthsBIn =
    [
        192, 192, 192, 192, 193, 193, 193, 193,
        194, 194, 194, 194, 195, 195, 195, 195,
        196, 196, 196, 196, 197, 197, 197, 197,
        198, 198, 198, 198, 199, 199, 199, 199,
        22200, 22200, 22200, 22200, 22201, 22201, 22201, 22201,
        22202, 22202, 22202, 22202, 22203, 22203, 22203, 22203,
        22204, 22204, 22204, 22204, 22205, 22205, 22205, 22205,
        22206, 22206, 22206, 22206, 22207, 22207, 22207, 22207,
        2777208, 2777208, 2777208, 2777208, 2777209, 2777209, 2777209, 2777209,
        2777210, 2777210, 2777210, 2777210, 2777211, 2777211, 2777211, 2777211,
        2777212, 2777212, 2777212, 2777212, 2777213, 2777213, 2777213, 2777213,
        2777214, 2777214, 2777214, 2777214, 2777215, 2777215, 2777215, 2777215,
        444777216, 444777216, 444777216, 444777216, 444777217, 444777217, 444777217, 444777217,
        444777218, 444777218, 444777218, 444777218, 444777219, 444777219, 444777219, 444777219,
        444777220, 444777220, 444777220, 444777220, 444777221, 444777221, 444777221, 444777221,
        444777222, 444777222, 444777222, 444777222, 444777223, 444777223, 444777223, 444777223,
        224, 224, 224, 224, 224, 224, 224, 224,
        225, 225, 225, 225, 225, 225, 225, 225,
        226, 226, 226, 226, 226, 226, 226, 226,
        227, 227, 227, 227, 227, 227, 227, 227,
        22228, 22228, 22228, 22228, 22228, 22228, 22228, 22228,
        22229, 22229, 22229, 22229, 22229, 22229, 22229, 22229,
        22230, 22230, 22230, 22230, 22230, 22230, 22230, 22230,
        22231, 22231, 22231, 22231, 22231, 22231, 22231, 22231,
        2777232, 2777232, 2777232, 2777232, 2777232, 2777232, 2777232, 2777232,
        2777233, 2777233, 2777233, 2777233, 2777233, 2777233, 2777233, 2777233,
        2777234, 2777234, 2777234, 2777234, 2777234, 2777234, 2777234, 2777234,
        2777235, 2777235, 2777235, 2777235, 2777235, 2777235, 2777235, 2777235,
        444777236, 444777236, 444777236, 444777236, 444777236, 444777236, 444777236, 444777236,
        444777237, 444777237, 444777237, 444777237, 444777237, 444777237, 444777237, 444777237,
        444777238, 444777238, 444777238, 444777238, 444777238, 444777238, 444777238, 444777238,
        444777239, 444777239, 444777239, 444777239, 444777239, 444777239, 444777239, 444777239,
        240, 240, 240, 240, 240, 240, 240, 240,
        240, 240, 240, 240, 240, 240, 240, 240,
        241, 241, 241, 241, 241, 241, 241, 241,
        241, 241, 241, 241, 241, 241, 241, 241,
        22242, 22242, 22242, 22242, 22242, 22242, 22242, 22242,
        22242, 22242, 22242, 22242, 22242, 22242, 22242, 22242,
        22243, 22243, 22243, 22243, 22243, 22243, 22243, 22243,
        22243, 22243, 22243, 22243, 22243, 22243, 22243, 22243,
        2777244, 2777244, 2777244, 2777244, 2777244, 2777244, 2777244, 2777244,
        2777244, 2777244, 2777244, 2777244, 2777244, 2777244, 2777244, 2777244,
        2777245, 2777245, 2777245, 2777245, 2777245, 2777245, 2777245, 2777245,
        2777245, 2777245, 2777245, 2777245, 2777245, 2777245, 2777245, 2777245,
        444777246, 444777246, 444777246, 444777246, 444777246, 444777246, 444777246, 444777246,
        444777246, 444777246, 444777246, 444777246, 444777246, 444777246, 444777246, 444777246,
        444777247, 444777247, 444777247, 444777247, 444777247, 444777247, 444777247, 444777247,
        444777247, 444777247, 444777247, 444777247, 444777247, 444777247, 444777247, 444777247,
        248, 248, 248, 248, 248, 248, 248, 248,
        248, 248, 248, 248, 248, 248, 248, 248,
        248, 248, 248, 248, 248, 248, 248, 248,
        248, 248, 248, 248, 248, 248, 248, 248,
        22249, 22249, 22249, 22249, 22249, 22249, 22249, 22249,
        22249, 22249, 22249, 22249, 22249, 22249, 22249, 22249,
        22249, 22249, 22249, 22249, 22249, 22249, 22249, 22249,
        22249, 22249, 22249, 22249, 22249, 22249, 22249, 22249,
        2777250, 2777250, 2777250, 2777250, 2777250, 2777250, 2777250, 2777250,
        2777250, 2777250, 2777250, 2777250, 2777250, 2777250, 2777250, 2777250,
        2777250, 2777250, 2777250, 2777250, 2777250, 2777250, 2777250, 2777250,
        2777250, 2777250, 2777250, 2777250, 2777250, 2777250, 2777250, 2777250,
        444777251, 444777251, 444777251, 444777251, 444777251, 444777251, 444777251, 444777251,
        444777251, 444777251, 444777251, 444777251, 444777251, 444777251, 444777251, 444777251,
        444777251, 444777251, 444777251, 444777251, 444777251, 444777251, 444777251, 444777251,
        444777251, 444777251, 444777251, 444777251, 444777251, 444777251, 444777251, 444777251,
    ];

    private static readonly ulong[] ManySmallManyRepeatedManyUniqueThreeWidthsIn =
    [
        0, 1, 2, 3, 4, 5, 6, 7,
        8, 9, 10, 11, 12, 13, 14, 15,
        16, 17, 18, 19, 20, 21, 22, 23,
        24, 25, 26, 27, 28, 29, 0, 1,
        2, 3, 4, 5, 6, 7, 8, 9,
        10, 11, 12, 13, 14, 15, 16, 17,
        18, 19, 20, 21, 22, 23, 24, 25,
        26, 27, 28, 29, 99000, 99001, 99002, 99003,
        99004, 99005, 99006, 99007, 99008, 99009, 99010, 99011,
        99012, 99013, 99014, 99015, 99016, 99017, 99018, 99019,
        99020, 99021, 99022, 99023, 99024, 99025, 99026, 99027,
        99028, 99029, 99030, 99031, 99032, 99033, 99034, 99035,
        99036, 99037, 99038, 99039, 99040, 99041, 99042, 99043,
        99044, 99045, 99046, 99047, 99048, 99049, 999777000, 999777001,
        999777002, 999777003, 999777004, 999777005, 999777006, 999777007, 999777008, 999777009,
        999777010, 999777011, 999777012, 999777013, 999777014, 999777015, 999777016, 999777017,
        999777018, 999777019, 77000, 77001, 77002, 77003, 77004, 77005,
        77006, 77007, 77008, 77009, 77010, 77011, 77012, 77013,
        77014, 77015, 77016, 77017, 77018, 77019, 77020, 77021,
        77022, 77023, 77024, 77025, 77026, 77027, 77028, 77029,
        77030, 77031, 77032, 77033, 77034, 77035, 77036, 77037,
        77038, 77039, 77040, 77041, 77042, 77043, 77044, 77045,
        77046, 77047, 77048, 77049, 77000, 77001, 77002, 77003,
        77004, 77005, 77006, 77007, 77008, 77009, 77010, 77011,
        77012, 77013, 77014, 77015, 77016, 77017, 77018, 77019,
        77020, 77021, 77022, 77023, 77024, 77025, 77026, 77027,
        77028, 77029, 77030, 77031, 77032, 77033, 77034, 77035,
        77036, 77037, 77038, 77039, 77040, 77041, 77042, 77043,
        77044, 77045, 77046, 77047, 77048, 77049,
    ];

    private static readonly ulong[] ManyRepeatedMostlyZerosIn =
    [
        0, 0, 1000, 0, 0, 1001, 0, 0,
        1002, 0, 0, 1003, 0, 0, 1004, 0,
        0, 1005, 0, 0, 1006, 0, 0, 1007,
        0, 0, 1008, 0, 0, 1009, 0, 0,
        1010, 0, 0, 1011, 0, 0, 1012, 0,
        0, 1013, 0, 0, 1014, 0, 0, 1015,
        0, 0, 1016, 0, 0, 1017, 0, 0,
        1018, 0, 0, 1019, 0, 0, 1000, 0,
        0, 1001, 0, 0, 1002, 0, 0, 1003,
        0, 0, 1004, 0, 0, 1005, 0, 0,
        1006, 0, 0, 1007, 0, 0, 1008, 0,
        0, 1009, 0, 0, 1010, 0, 0, 1011,
        0, 0, 1012, 0, 0, 1013, 0, 0,
        1014, 0, 0, 1015, 0, 0, 1016, 0,
        0, 1017, 0, 0, 1018, 0, 0, 1019,
        0, 0, 1000, 0, 0, 1001, 0, 0,
        1002, 0, 0, 1003, 0, 0, 1004, 0,
        0, 1005, 0, 0, 1006, 0, 0, 1007,
        0, 0, 1008, 0, 0, 1009, 0, 0,
        1010, 0, 0, 1011, 0, 0, 1012, 0,
        0, 1013, 0, 0, 1014, 0, 0, 1015,
        0, 0, 1016, 0, 0, 1017, 0, 0,
        1018, 0, 0, 1019,
    ];
}
