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


// C# port of mecari/semiotic/japanese_fraction_verbalization_test.cc.

using System.Text;
using Mecari.Semiotic;

namespace Mecari.Tests.Semiotic;

public sealed class JapaneseFractionVerbalizationTest
{
    private static List<string> VerbalizeFractionReadings(string intPart, string numerator, string denominator,
                                                          PronType pronType = PronType.Prons) =>
        Testing.ReadingsMatcher.Readings(JapaneseFractionVerbalization.VerbalizeFraction(
            Encoding.UTF8.GetBytes(intPart), Encoding.UTF8.GetBytes(numerator), Encoding.UTF8.GetBytes(denominator),
            pronType));

    [Fact]
    public void DoesFoo()
    {
        Assert.Equal(new[] { "ぜろ", "ぶん", "の", "ぜろ" }, VerbalizeFractionReadings("", "0", "0"));
        Assert.Equal(new[] { "ぜろ", "ぶん", "の", "いち" }, VerbalizeFractionReadings("", "1", "0"));
        Assert.Equal(new[] { "ぜろ", "ぶん", "の", "に" }, VerbalizeFractionReadings("", "2", "0"));
        Assert.Equal(new[] { "ぜろ", "ぶん", "の", "さん" }, VerbalizeFractionReadings("", "3", "0"));
        Assert.Equal(new[] { "ぜろ", "ぶん", "の", "よん" }, VerbalizeFractionReadings("", "4", "0"));
        Assert.Equal(new[] { "ぜろ", "ぶん", "の", "ご" }, VerbalizeFractionReadings("", "5", "0"));
        Assert.Equal(new[] { "ぜろ", "ぶん", "の", "ろく" }, VerbalizeFractionReadings("", "6", "0"));
        Assert.Equal(new[] { "ぜろ", "ぶん", "の", "なな" }, VerbalizeFractionReadings("", "7", "0"));
        Assert.Equal(new[] { "ぜろ", "ぶん", "の", "はち" }, VerbalizeFractionReadings("", "8", "0"));
        Assert.Equal(new[] { "ぜろ", "ぶん", "の", "きゅー" }, VerbalizeFractionReadings("", "9", "0"));
        Assert.Equal(new[] { "いち", "ぶん", "の", "ぜろ" }, VerbalizeFractionReadings("", "0", "1"));
        Assert.Equal(new[] { "いち", "ぶん", "の", "いち" }, VerbalizeFractionReadings("", "1", "1"));
        Assert.Equal(new[] { "いち", "ぶん", "の", "に" }, VerbalizeFractionReadings("", "2", "1"));
        Assert.Equal(new[] { "いち", "ぶん", "の", "さん" }, VerbalizeFractionReadings("", "3", "1"));
        Assert.Equal(new[] { "いち", "ぶん", "の", "よん" }, VerbalizeFractionReadings("", "4", "1"));
        Assert.Equal(new[] { "いち", "ぶん", "の", "ご" }, VerbalizeFractionReadings("", "5", "1"));
        Assert.Equal(new[] { "いち", "ぶん", "の", "ろく" }, VerbalizeFractionReadings("", "6", "1"));
        Assert.Equal(new[] { "いち", "ぶん", "の", "なな" }, VerbalizeFractionReadings("", "7", "1"));
        Assert.Equal(new[] { "いち", "ぶん", "の", "はち" }, VerbalizeFractionReadings("", "8", "1"));
        Assert.Equal(new[] { "いち", "ぶん", "の", "きゅー" }, VerbalizeFractionReadings("", "9", "1"));
        Assert.Equal(new[] { "に", "ぶん", "の", "ぜろ" }, VerbalizeFractionReadings("", "0", "2"));
        Assert.Equal(new[] { "に", "ぶん", "の", "いち" }, VerbalizeFractionReadings("", "1", "2"));
        Assert.Equal(new[] { "に", "ぶん", "の", "に" }, VerbalizeFractionReadings("", "2", "2"));
        Assert.Equal(new[] { "に", "ぶん", "の", "さん" }, VerbalizeFractionReadings("", "3", "2"));
        Assert.Equal(new[] { "に", "ぶん", "の", "よん" }, VerbalizeFractionReadings("", "4", "2"));
        Assert.Equal(new[] { "に", "ぶん", "の", "ご" }, VerbalizeFractionReadings("", "5", "2"));
        Assert.Equal(new[] { "に", "ぶん", "の", "ろく" }, VerbalizeFractionReadings("", "6", "2"));
        Assert.Equal(new[] { "に", "ぶん", "の", "なな" }, VerbalizeFractionReadings("", "7", "2"));
        Assert.Equal(new[] { "に", "ぶん", "の", "はち" }, VerbalizeFractionReadings("", "8", "2"));
        Assert.Equal(new[] { "に", "ぶん", "の", "きゅー" }, VerbalizeFractionReadings("", "9", "2"));
        Assert.Equal(new[] { "に", "ぶん", "の", "きゅう" }, VerbalizeFractionReadings("", "9", "2", PronType.Readings));
        Assert.Equal(new[] { "さん", "ぶん", "の", "ぜろ" }, VerbalizeFractionReadings("", "0", "3"));
        Assert.Equal(new[] { "さん", "ぶん", "の", "いち" }, VerbalizeFractionReadings("", "1", "3"));
        Assert.Equal(new[] { "さん", "ぶん", "の", "に" }, VerbalizeFractionReadings("", "2", "3"));
        Assert.Equal(new[] { "さん", "ぶん", "の", "さん" }, VerbalizeFractionReadings("", "3", "3"));
        Assert.Equal(new[] { "さん", "ぶん", "の", "よん" }, VerbalizeFractionReadings("", "4", "3"));
        Assert.Equal(new[] { "さん", "ぶん", "の", "ご" }, VerbalizeFractionReadings("", "5", "3"));
        Assert.Equal(new[] { "さん", "ぶん", "の", "ろく" }, VerbalizeFractionReadings("", "6", "3"));
        Assert.Equal(new[] { "さん", "ぶん", "の", "なな" }, VerbalizeFractionReadings("", "7", "3"));
        Assert.Equal(new[] { "さん", "ぶん", "の", "はち" }, VerbalizeFractionReadings("", "8", "3"));
        Assert.Equal(new[] { "さん", "ぶん", "の", "きゅー" }, VerbalizeFractionReadings("", "9", "3"));
        Assert.Equal(new[] { "よん", "ぶん", "の", "ぜろ" }, VerbalizeFractionReadings("", "0", "4"));
        Assert.Equal(new[] { "よん", "ぶん", "の", "いち" }, VerbalizeFractionReadings("", "1", "4"));
        Assert.Equal(new[] { "よん", "ぶん", "の", "に" }, VerbalizeFractionReadings("", "2", "4"));
        Assert.Equal(new[] { "よん", "ぶん", "の", "さん" }, VerbalizeFractionReadings("", "3", "4"));
        Assert.Equal(new[] { "よん", "ぶん", "の", "よん" }, VerbalizeFractionReadings("", "4", "4"));
        Assert.Equal(new[] { "よん", "ぶん", "の", "ご" }, VerbalizeFractionReadings("", "5", "4"));
        Assert.Equal(new[] { "よん", "ぶん", "の", "ろく" }, VerbalizeFractionReadings("", "6", "4"));
        Assert.Equal(new[] { "よん", "ぶん", "の", "なな" }, VerbalizeFractionReadings("", "7", "4"));
        Assert.Equal(new[] { "よん", "ぶん", "の", "はち" }, VerbalizeFractionReadings("", "8", "4"));
        Assert.Equal(new[] { "よん", "ぶん", "の", "きゅー" }, VerbalizeFractionReadings("", "9", "4"));
        Assert.Equal(new[] { "ご", "ぶん", "の", "ぜろ" }, VerbalizeFractionReadings("", "0", "5"));
        Assert.Equal(new[] { "ご", "ぶん", "の", "いち" }, VerbalizeFractionReadings("", "1", "5"));
        Assert.Equal(new[] { "ご", "ぶん", "の", "に" }, VerbalizeFractionReadings("", "2", "5"));
        Assert.Equal(new[] { "ご", "ぶん", "の", "さん" }, VerbalizeFractionReadings("", "3", "5"));
        Assert.Equal(new[] { "ご", "ぶん", "の", "よん" }, VerbalizeFractionReadings("", "4", "5"));
        Assert.Equal(new[] { "ご", "ぶん", "の", "ご" }, VerbalizeFractionReadings("", "5", "5"));
        Assert.Equal(new[] { "ご", "ぶん", "の", "ろく" }, VerbalizeFractionReadings("", "6", "5"));
        Assert.Equal(new[] { "ご", "ぶん", "の", "なな" }, VerbalizeFractionReadings("", "7", "5"));
        Assert.Equal(new[] { "ご", "ぶん", "の", "はち" }, VerbalizeFractionReadings("", "8", "5"));
        Assert.Equal(new[] { "ご", "ぶん", "の", "きゅー" }, VerbalizeFractionReadings("", "9", "5"));
        Assert.Equal(new[] { "ろく", "ぶん", "の", "ぜろ" }, VerbalizeFractionReadings("", "0", "6"));
        Assert.Equal(new[] { "ろく", "ぶん", "の", "いち" }, VerbalizeFractionReadings("", "1", "6"));
        Assert.Equal(new[] { "ろく", "ぶん", "の", "に" }, VerbalizeFractionReadings("", "2", "6"));
        Assert.Equal(new[] { "ろく", "ぶん", "の", "さん" }, VerbalizeFractionReadings("", "3", "6"));
        Assert.Equal(new[] { "ろく", "ぶん", "の", "よん" }, VerbalizeFractionReadings("", "4", "6"));
        Assert.Equal(new[] { "ろく", "ぶん", "の", "ご" }, VerbalizeFractionReadings("", "5", "6"));
        Assert.Equal(new[] { "ろく", "ぶん", "の", "ろく" }, VerbalizeFractionReadings("", "6", "6"));
        Assert.Equal(new[] { "ろく", "ぶん", "の", "なな" }, VerbalizeFractionReadings("", "7", "6"));
        Assert.Equal(new[] { "ろく", "ぶん", "の", "はち" }, VerbalizeFractionReadings("", "8", "6"));
        Assert.Equal(new[] { "ろく", "ぶん", "の", "きゅー" }, VerbalizeFractionReadings("", "9", "6"));
        Assert.Equal(new[] { "なな", "ぶん", "の", "ぜろ" }, VerbalizeFractionReadings("", "0", "7"));
        Assert.Equal(new[] { "なな", "ぶん", "の", "いち" }, VerbalizeFractionReadings("", "1", "7"));
        Assert.Equal(new[] { "なな", "ぶん", "の", "に" }, VerbalizeFractionReadings("", "2", "7"));
        Assert.Equal(new[] { "なな", "ぶん", "の", "さん" }, VerbalizeFractionReadings("", "3", "7"));
        Assert.Equal(new[] { "なな", "ぶん", "の", "よん" }, VerbalizeFractionReadings("", "4", "7"));
        Assert.Equal(new[] { "なな", "ぶん", "の", "ご" }, VerbalizeFractionReadings("", "5", "7"));
        Assert.Equal(new[] { "なな", "ぶん", "の", "ろく" }, VerbalizeFractionReadings("", "6", "7"));
        Assert.Equal(new[] { "なな", "ぶん", "の", "なな" }, VerbalizeFractionReadings("", "7", "7"));
        Assert.Equal(new[] { "なな", "ぶん", "の", "はち" }, VerbalizeFractionReadings("", "8", "7"));
        Assert.Equal(new[] { "なな", "ぶん", "の", "きゅー" }, VerbalizeFractionReadings("", "9", "7"));
        Assert.Equal(new[] { "はち", "ぶん", "の", "ぜろ" }, VerbalizeFractionReadings("", "0", "8"));
        Assert.Equal(new[] { "はち", "ぶん", "の", "いち" }, VerbalizeFractionReadings("", "1", "8"));
        Assert.Equal(new[] { "はち", "ぶん", "の", "に" }, VerbalizeFractionReadings("", "2", "8"));
        Assert.Equal(new[] { "はち", "ぶん", "の", "さん" }, VerbalizeFractionReadings("", "3", "8"));
        Assert.Equal(new[] { "はち", "ぶん", "の", "よん" }, VerbalizeFractionReadings("", "4", "8"));
        Assert.Equal(new[] { "はち", "ぶん", "の", "ご" }, VerbalizeFractionReadings("", "5", "8"));
        Assert.Equal(new[] { "はち", "ぶん", "の", "ろく" }, VerbalizeFractionReadings("", "6", "8"));
        Assert.Equal(new[] { "はち", "ぶん", "の", "なな" }, VerbalizeFractionReadings("", "7", "8"));
        Assert.Equal(new[] { "はち", "ぶん", "の", "はち" }, VerbalizeFractionReadings("", "8", "8"));
        Assert.Equal(new[] { "はち", "ぶん", "の", "きゅー" }, VerbalizeFractionReadings("", "9", "8"));
        Assert.Equal(new[] { "きゅー", "ぶん", "の", "ぜろ" }, VerbalizeFractionReadings("", "0", "9"));
        Assert.Equal(new[] { "きゅー", "ぶん", "の", "いち" }, VerbalizeFractionReadings("", "1", "9"));
        Assert.Equal(new[] { "きゅー", "ぶん", "の", "に" }, VerbalizeFractionReadings("", "2", "9"));
        Assert.Equal(new[] { "きゅー", "ぶん", "の", "さん" }, VerbalizeFractionReadings("", "3", "9"));
        Assert.Equal(new[] { "きゅー", "ぶん", "の", "よん" }, VerbalizeFractionReadings("", "4", "9"));
        Assert.Equal(new[] { "きゅー", "ぶん", "の", "ご" }, VerbalizeFractionReadings("", "5", "9"));
        Assert.Equal(new[] { "きゅー", "ぶん", "の", "ろく" }, VerbalizeFractionReadings("", "6", "9"));
        Assert.Equal(new[] { "きゅー", "ぶん", "の", "なな" }, VerbalizeFractionReadings("", "7", "9"));
        Assert.Equal(new[] { "きゅー", "ぶん", "の", "はち" }, VerbalizeFractionReadings("", "8", "9"));
        Assert.Equal(new[] { "きゅー", "ぶん", "の", "きゅー" }, VerbalizeFractionReadings("", "9", "9"));
        Assert.Equal(new[] { "ひゃく", "はち", "と", "ぜろ", "ぶん", "の", "なな" }, VerbalizeFractionReadings("108", "7", "0"));
        Assert.Equal(new[] { "ひゃく", "はち", "と", "に", "ぶん", "の", "に" }, VerbalizeFractionReadings("108", "2", "2"));
        Assert.Equal(new[] { "ひゃく", "はち", "と", "よん", "ぶん", "の", "きゅー" }, VerbalizeFractionReadings("108", "9", "4"));
        Assert.Equal(new[] { "ひゃく", "はち", "と", "ろく", "ぶん", "の", "よん" }, VerbalizeFractionReadings("108", "4", "6"));
        Assert.Equal(new[] { "じゅー", "と", "いち", "ぶん", "の", "はち" }, VerbalizeFractionReadings("10", "8", "1"));
        Assert.Equal(new[] { "じゅー", "と", "さん", "ぶん", "の", "さん" }, VerbalizeFractionReadings("10", "3", "3"));
        Assert.Equal(new[] { "じゅー", "と", "なな", "ぶん", "の", "ご" }, VerbalizeFractionReadings("10", "5", "7"));
        Assert.Equal(new[] { "じゅー", "と", "きゅー", "ぶん", "の", "ぜろ" }, VerbalizeFractionReadings("10", "0", "9"));
        Assert.Equal(new[] { "ひゃく", "じゅー", "きゅー", "と", "いち", "ぶん", "の", "なな" }, VerbalizeFractionReadings("119", "7", "1"));
        Assert.Equal(new[] { "ひゃく", "じゅー", "きゅー", "と", "さん", "ぶん", "の", "に" }, VerbalizeFractionReadings("119", "2", "3"));
        Assert.Equal(new[] { "ひゃく", "じゅー", "きゅー", "と", "ご", "ぶん", "の", "きゅー" }, VerbalizeFractionReadings("119", "9", "5"));
        Assert.Equal(new[] { "ひゃく", "じゅー", "きゅー", "と", "なな", "ぶん", "の", "よん" }, VerbalizeFractionReadings("119", "4", "7"));
        Assert.Equal(new[] { "じゅー", "いち", "と", "ぜろ", "ぶん", "の", "いち" }, VerbalizeFractionReadings("11", "1", "0"));
        Assert.Equal(new[] { "じゅー", "いち", "と", "に", "ぶん", "の", "はち" }, VerbalizeFractionReadings("11", "8", "2"));
        Assert.Equal(new[] { "じゅー", "いち", "と", "よん", "ぶん", "の", "さん" }, VerbalizeFractionReadings("11", "3", "4"));
        Assert.Equal(new[] { "じゅー", "いち", "と", "はち", "ぶん", "の", "ご" }, VerbalizeFractionReadings("11", "5", "8"));
        Assert.Equal(new[] { "じゅー", "に", "と", "いち", "ぶん", "の", "いち" }, VerbalizeFractionReadings("12", "1", "1"));
        Assert.Equal(new[] { "じゅー", "に", "と", "さん", "ぶん", "の", "はち" }, VerbalizeFractionReadings("12", "8", "3"));
        Assert.Equal(new[] { "じゅー", "に", "と", "ご", "ぶん", "の", "さん" }, VerbalizeFractionReadings("12", "3", "5"));
        Assert.Equal(new[] { "じゅー", "に", "と", "きゅー", "ぶん", "の", "ご" }, VerbalizeFractionReadings("12", "5", "9"));
        Assert.Equal(new[] { "じゅー", "さん", "と", "ぜろ", "ぶん", "の", "ろく" }, VerbalizeFractionReadings("13", "6", "0"));
        Assert.Equal(new[] { "じゅー", "さん", "と", "に", "ぶん", "の", "いち" }, VerbalizeFractionReadings("13", "1", "2"));
        Assert.Equal(new[] { "じゅー", "さん", "と", "よん", "ぶん", "の", "はち" }, VerbalizeFractionReadings("13", "8", "4"));
        Assert.Equal(new[] { "じゅー", "さん", "と", "ろく", "ぶん", "の", "さん" }, VerbalizeFractionReadings("13", "3", "6"));
        Assert.Equal(new[] { "じゅー", "よん", "と", "いち", "ぶん", "の", "ろく" }, VerbalizeFractionReadings("14", "6", "1"));
        Assert.Equal(new[] { "じゅー", "よん", "と", "さん", "ぶん", "の", "いち" }, VerbalizeFractionReadings("14", "1", "3"));
        Assert.Equal(new[] { "じゅー", "よん", "と", "ご", "ぶん", "の", "はち" }, VerbalizeFractionReadings("14", "8", "5"));
        Assert.Equal(new[] { "じゅー", "よん", "と", "なな", "ぶん", "の", "さん" }, VerbalizeFractionReadings("14", "3", "7"));
        Assert.Equal(new[] { "いち", "と", "ぜろ", "ぶん", "の", "ぜろ" }, VerbalizeFractionReadings("1", "0", "0"));
        Assert.Equal(new[] { "いち", "と", "に", "ぶん", "の", "なな" }, VerbalizeFractionReadings("1", "7", "2"));
        Assert.Equal(new[] { "いち", "と", "よん", "ぶん", "の", "に" }, VerbalizeFractionReadings("1", "2", "4"));
        Assert.Equal(new[] { "いち", "と", "ろく", "ぶん", "の", "きゅー" }, VerbalizeFractionReadings("1", "9", "6"));
        Assert.Equal(new[] { "いち", "と", "はち", "ぶん", "の", "よん" }, VerbalizeFractionReadings("1", "4", "8"));
        Assert.Equal(new[] { "に", "じゅー", "と", "に", "ぶん", "の", "ろく" }, VerbalizeFractionReadings("20", "6", "2"));
        Assert.Equal(new[] { "に", "じゅー", "と", "よん", "ぶん", "の", "いち" }, VerbalizeFractionReadings("20", "1", "4"));
        Assert.Equal(new[] { "に", "じゅー", "と", "ろく", "ぶん", "の", "はち" }, VerbalizeFractionReadings("20", "8", "6"));
        Assert.Equal(new[] { "に", "じゅー", "と", "はち", "ぶん", "の", "さん" }, VerbalizeFractionReadings("20", "3", "8"));
        Assert.Equal(new[] { "に", "と", "いち", "ぶん", "の", "ぜろ" }, VerbalizeFractionReadings("2", "0", "1"));
        Assert.Equal(new[] { "に", "と", "さん", "ぶん", "の", "なな" }, VerbalizeFractionReadings("2", "7", "3"));
        Assert.Equal(new[] { "に", "と", "ご", "ぶん", "の", "に" }, VerbalizeFractionReadings("2", "2", "5"));
        Assert.Equal(new[] { "に", "と", "なな", "ぶん", "の", "きゅー" }, VerbalizeFractionReadings("2", "9", "7"));
        Assert.Equal(new[] { "に", "と", "きゅー", "ぶん", "の", "よん" }, VerbalizeFractionReadings("2", "4", "9"));
        Assert.Equal(new[] { "さん", "じゅー", "いち", "と", "さん", "ぶん", "の", "ろく" }, VerbalizeFractionReadings("31", "6", "3"));
        Assert.Equal(new[] { "さん", "じゅー", "いち", "と", "ご", "ぶん", "の", "いち" }, VerbalizeFractionReadings("31", "1", "5"));
        Assert.Equal(new[] { "さん", "じゅー", "いち", "と", "なな", "ぶん", "の", "はち" }, VerbalizeFractionReadings("31", "8", "7"));
        Assert.Equal(new[] { "さん", "じゅー", "いち", "と", "きゅー", "ぶん", "の", "さん" }, VerbalizeFractionReadings("31", "3", "9"));
        Assert.Equal(new[] { "さん", "と", "ぜろ", "ぶん", "の", "ご" }, VerbalizeFractionReadings("3", "5", "0"));
        Assert.Equal(new[] { "さん", "と", "に", "ぶん", "の", "ぜろ" }, VerbalizeFractionReadings("3", "0", "2"));
        Assert.Equal(new[] { "さん", "と", "よん", "ぶん", "の", "なな" }, VerbalizeFractionReadings("3", "7", "4"));
        Assert.Equal(new[] { "さん", "と", "ろく", "ぶん", "の", "に" }, VerbalizeFractionReadings("3", "2", "6"));
        Assert.Equal(new[] { "さん", "と", "はち", "ぶん", "の", "きゅー" }, VerbalizeFractionReadings("3", "9", "8"));
        Assert.Equal(new[] { "よん", "じゅー", "に", "と", "ぜろ", "ぶん", "の", "よん" }, VerbalizeFractionReadings("42", "4", "0"));
        Assert.Equal(new[] { "よん", "じゅー", "に", "と", "よん", "ぶん", "の", "ろく" }, VerbalizeFractionReadings("42", "6", "4"));
        Assert.Equal(new[] { "よん", "じゅー", "に", "と", "ろく", "ぶん", "の", "いち" }, VerbalizeFractionReadings("42", "1", "6"));
        Assert.Equal(new[] { "よん", "じゅー", "に", "と", "はち", "ぶん", "の", "はち" }, VerbalizeFractionReadings("42", "8", "8"));
        Assert.Equal(new[] { "よん", "と", "いち", "ぶん", "の", "ご" }, VerbalizeFractionReadings("4", "5", "1"));
        Assert.Equal(new[] { "よん", "と", "さん", "ぶん", "の", "ぜろ" }, VerbalizeFractionReadings("4", "0", "3"));
        Assert.Equal(new[] { "よん", "と", "ご", "ぶん", "の", "なな" }, VerbalizeFractionReadings("4", "7", "5"));
        Assert.Equal(new[] { "よん", "と", "なな", "ぶん", "の", "に" }, VerbalizeFractionReadings("4", "2", "7"));
        Assert.Equal(new[] { "よん", "と", "きゅー", "ぶん", "の", "きゅー" }, VerbalizeFractionReadings("4", "9", "9"));
        Assert.Equal(new[] { "ご", "じゅー", "さん", "と", "いち", "ぶん", "の", "よん" }, VerbalizeFractionReadings("53", "4", "1"));
        Assert.Equal(new[] { "ご", "じゅー", "さん", "と", "ご", "ぶん", "の", "ろく" }, VerbalizeFractionReadings("53", "6", "5"));
        Assert.Equal(new[] { "ご", "じゅー", "さん", "と", "なな", "ぶん", "の", "いち" }, VerbalizeFractionReadings("53", "1", "7"));
        Assert.Equal(new[] { "ご", "じゅー", "さん", "と", "きゅー", "ぶん", "の", "はち" }, VerbalizeFractionReadings("53", "8", "9"));
        Assert.Equal(new[] { "ご", "と", "に", "ぶん", "の", "ご" }, VerbalizeFractionReadings("5", "5", "2"));
        Assert.Equal(new[] { "ご", "と", "よん", "ぶん", "の", "ぜろ" }, VerbalizeFractionReadings("5", "0", "4"));
        Assert.Equal(new[] { "ご", "と", "ろく", "ぶん", "の", "なな" }, VerbalizeFractionReadings("5", "7", "6"));
        Assert.Equal(new[] { "ご", "と", "はち", "ぶん", "の", "に" }, VerbalizeFractionReadings("5", "2", "8"));
        Assert.Equal(new[] { "ろく", "じゅー", "よん", "と", "ぜろ", "ぶん", "の", "きゅー" }, VerbalizeFractionReadings("64", "9", "0"));
        Assert.Equal(new[] { "ろく", "じゅー", "よん", "と", "に", "ぶん", "の", "よん" }, VerbalizeFractionReadings("64", "4", "2"));
        Assert.Equal(new[] { "ろく", "じゅー", "よん", "と", "ろく", "ぶん", "の", "ろく" }, VerbalizeFractionReadings("64", "6", "6"));
        Assert.Equal(new[] { "ろく", "じゅー", "よん", "と", "はち", "ぶん", "の", "いち" }, VerbalizeFractionReadings("64", "1", "8"));
        Assert.Equal(new[] { "ろく", "と", "さん", "ぶん", "の", "ご" }, VerbalizeFractionReadings("6", "5", "3"));
        Assert.Equal(new[] { "ろく", "と", "ご", "ぶん", "の", "ぜろ" }, VerbalizeFractionReadings("6", "0", "5"));
        Assert.Equal(new[] { "ろく", "と", "なな", "ぶん", "の", "なな" }, VerbalizeFractionReadings("6", "7", "7"));
        Assert.Equal(new[] { "ろく", "と", "きゅー", "ぶん", "の", "に" }, VerbalizeFractionReadings("6", "2", "9"));
        Assert.Equal(new[] { "なな", "じゅー", "ご", "と", "いち", "ぶん", "の", "きゅー" }, VerbalizeFractionReadings("75", "9", "1"));
        Assert.Equal(new[] { "なな", "じゅー", "ご", "と", "さん", "ぶん", "の", "よん" }, VerbalizeFractionReadings("75", "4", "3"));
        Assert.Equal(new[] { "なな", "じゅー", "ご", "と", "なな", "ぶん", "の", "ろく" }, VerbalizeFractionReadings("75", "6", "7"));
        Assert.Equal(new[] { "なな", "じゅー", "ご", "と", "きゅー", "ぶん", "の", "いち" }, VerbalizeFractionReadings("75", "1", "9"));
        Assert.Equal(new[] { "なな", "と", "ぜろ", "ぶん", "の", "さん" }, VerbalizeFractionReadings("7", "3", "0"));
        Assert.Equal(new[] { "なな", "と", "よん", "ぶん", "の", "ご" }, VerbalizeFractionReadings("7", "5", "4"));
        Assert.Equal(new[] { "なな", "と", "ろく", "ぶん", "の", "ぜろ" }, VerbalizeFractionReadings("7", "0", "6"));
        Assert.Equal(new[] { "なな", "と", "はち", "ぶん", "の", "なな" }, VerbalizeFractionReadings("7", "7", "8"));
        Assert.Equal(new[] { "はち", "じゅー", "ろく", "と", "ぜろ", "ぶん", "の", "に" }, VerbalizeFractionReadings("86", "2", "0"));
        Assert.Equal(new[] { "はち", "じゅー", "ろく", "と", "に", "ぶん", "の", "きゅー" }, VerbalizeFractionReadings("86", "9", "2"));
        Assert.Equal(new[] { "はち", "じゅー", "ろく", "と", "よん", "ぶん", "の", "よん" }, VerbalizeFractionReadings("86", "4", "4"));
        Assert.Equal(new[] { "はち", "じゅー", "ろく", "と", "はち", "ぶん", "の", "ろく" }, VerbalizeFractionReadings("86", "6", "8"));
        Assert.Equal(new[] { "はち", "と", "いち", "ぶん", "の", "さん" }, VerbalizeFractionReadings("8", "3", "1"));
        Assert.Equal(new[] { "はち", "と", "ご", "ぶん", "の", "ご" }, VerbalizeFractionReadings("8", "5", "5"));
        Assert.Equal(new[] { "はち", "と", "なな", "ぶん", "の", "ぜろ" }, VerbalizeFractionReadings("8", "0", "7"));
        Assert.Equal(new[] { "はち", "と", "きゅー", "ぶん", "の", "なな" }, VerbalizeFractionReadings("8", "7", "9"));
        Assert.Equal(new[] { "きゅー", "じゅー", "なな", "と", "いち", "ぶん", "の", "に" }, VerbalizeFractionReadings("97", "2", "1"));
        Assert.Equal(new[] { "きゅー", "じゅー", "なな", "と", "さん", "ぶん", "の", "きゅー" }, VerbalizeFractionReadings("97", "9", "3"));
        Assert.Equal(new[] { "きゅー", "じゅー", "なな", "と", "ご", "ぶん", "の", "よん" }, VerbalizeFractionReadings("97", "4", "5"));
        Assert.Equal(new[] { "きゅー", "じゅー", "なな", "と", "きゅー", "ぶん", "の", "ろく" }, VerbalizeFractionReadings("97", "6", "9"));
        Assert.Equal(new[] { "きゅー", "と", "ぜろ", "ぶん", "の", "はち" }, VerbalizeFractionReadings("9", "8", "0"));
        Assert.Equal(new[] { "きゅー", "と", "に", "ぶん", "の", "さん" }, VerbalizeFractionReadings("9", "3", "2"));
        Assert.Equal(new[] { "きゅー", "と", "ろく", "ぶん", "の", "ご" }, VerbalizeFractionReadings("9", "5", "6"));
        Assert.Equal(new[] { "きゅー", "と", "はち", "ぶん", "の", "ぜろ" }, VerbalizeFractionReadings("9", "0", "8"));
    }

}
