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


// C# port of mecari/util_test.cc.

using System.Text;

namespace Mecari.Tests;

public class UtilTest
{
    private static string StripTrailing(string s) =>
        Encoding.UTF8.GetString(Util.StripTrailingWhitespace(Encoding.UTF8.GetBytes(s)));

    private static string StripLeading(string s) =>
        Encoding.UTF8.GetString(Util.StripLeadingWhitespace(Encoding.UTF8.GetBytes(s)));

    [Fact]
    public void IsMultipleScriptsTest()
    {
        Assert.True(Util.IsMultipleScripts("kΩ"));
        Assert.False(Util.IsMultipleScripts("CO2"));
        Assert.False(Util.IsMultipleScripts("m²"));
        Assert.True(Util.IsMultipleScripts("これはtest"));
        Assert.False(Util.IsMultipleScripts("No"));
        Assert.False(Util.IsMultipleScripts("hello"));
        Assert.False(Util.IsMultipleScripts("mr."));
        Assert.False(Util.IsMultipleScripts("don't"));
    }

    [Fact]
    public void IsCaseSensitiveTest()
    {
        Assert.True(Util.IsCaseSensitive("これはtest"));
        Assert.True(Util.IsCaseSensitive("No"));
        Assert.False(Util.IsCaseSensitive("これは"));
        Assert.False(Util.IsCaseSensitive("123"));
    }

    [Fact]
    public void IsAllCaps()
    {
        Assert.True(Util.IsAllCaps("ABC"));
        Assert.True(Util.IsAllCaps("РЖД"));
        Assert.False(Util.IsAllCaps("Abc"));
        Assert.False(Util.IsAllCaps("abc"));
        Assert.False(Util.IsAllCaps("123"));
    }

    [Fact]
    public void StripTrailingWhitespace()
    {
        Assert.Equal("a", StripTrailing("a  "));
        Assert.Equal("a", StripTrailing("a"));
        Assert.Equal("", StripTrailing(" "));
        Assert.Equal("", StripTrailing("\r"));
    }

    [Fact]
    public void StripLeadingWhitespace()
    {
        Assert.Equal("a", StripLeading("  a"));
        Assert.Equal("a", StripLeading("a"));
        Assert.Equal("", StripLeading(" "));
        Assert.Equal("", StripLeading("\r"));
    }

    [Fact]
    public void IsWhitespace()
    {
        Assert.True(Util.IsWhitespace(' '));
        Assert.True(Util.IsWhitespace('\t'));
        Assert.True(Util.IsWhitespace('\n'));
        Assert.True(Util.IsWhitespace('\v'));
        Assert.True(Util.IsWhitespace('\f'));
        Assert.True(Util.IsWhitespace('\r'));
        Assert.True(Util.IsWhitespace('\u3000'));
        Assert.True(Util.IsWhitespace('\u00A0'));
        Assert.True(Util.IsWhitespace('\u0085'));
        Assert.True(Util.IsWhitespace('\u2028'));
        Assert.True(Util.IsWhitespace('\u2029'));

        Assert.False(Util.IsWhitespace('a'));
        Assert.False(Util.IsWhitespace('0'));
        Assert.False(Util.IsWhitespace('\a'));
        Assert.False(Util.IsWhitespace('\b'));
        Assert.False(Util.IsWhitespace('\u200B'));
    }
}
