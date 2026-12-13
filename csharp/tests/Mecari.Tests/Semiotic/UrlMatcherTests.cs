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

// C# port of mecari/semiotic/url_matcher_test.cc.

using Mecari.Semiotic;

namespace Mecari.Tests.Semiotic;

public sealed class UrlMatcherTest
{
    private static List<string> FindUrls(string str)
    {
        Text text = Text.FromUTF8(str);
        List<UrlSpan> results = UrlMatcher.FindUrls(text);
        var resultsAsStrings = new List<string>(results.Count);
        foreach (UrlSpan result in results) resultsAsStrings.Add(result.DebugString(text));
        return resultsAsStrings;
    }

    [Fact]
    public void SchemeConfidentTld()
    {
        Assert.Equal(new[] { "URL_SCHEME(https://)", "URL_DOMAIN(google.com)", "URL_PATH_QUERY_FRAGMENT(/)" }, FindUrls("https://google.com/"));
    }

    [Fact]
    public void SchemeNonConfidentTld()
    {
        Assert.Equal(new[] { "URL_SCHEME(https://)", "URL_DOMAIN(google.unk)", "URL_PATH_QUERY_FRAGMENT(/)" }, FindUrls("https://google.unk/"));
    }

    [Fact]
    public void SchemeNoTld()
    {
        Assert.Equal(new[] { "URL_SCHEME(http://)", "URL_DOMAIN(google)", "URL_PATH_QUERY_FRAGMENT(/)" }, FindUrls("http://google/"));
    }

    [Fact]
    public void ConfidentTld()
    {
        Assert.Equal(new[] { "URL_DOMAIN(google.com)" }, FindUrls("google.com"));
        Assert.Equal(new[] { "URL_DOMAIN(GOOGLE.COM)" }, FindUrls("GOOGLE.COM"));
    }

    [Fact]
    public void ConfidentTldPath()
    {
        Assert.Equal(new[] { "URL_DOMAIN(google.com)", "URL_PATH_QUERY_FRAGMENT(/ncr)" }, FindUrls("google.com/ncr"));
    }

    [Fact]
    public void ConfidentTldTrailingDot()
    {
        Assert.Equal(new[] { "URL_DOMAIN(google.com)" }, FindUrls("google.com."));
    }

    [Fact]
    public void ConfidentTldPathTrailingDot()
    {
        Assert.Equal(new[] { "URL_DOMAIN(google.com)", "URL_PATH_QUERY_FRAGMENT(/ncr)" }, FindUrls("google.com/ncr."));
    }

    [Fact]
    public void NoSchemeNonConfidentTld()
    {
        Assert.Empty(FindUrls("google.unk"));
    }

    [Fact]
    public void MultipleTest()
    {
        Assert.Equal(new[] { "URL_DOMAIN(google.com)", "URL_SCHEME(https://)", "URL_DOMAIN(google.co.jp)", "URL_PATH_QUERY_FRAGMENT(/?hello=1)" }, FindUrls("Some URLs: google.com https://google.co.jp/?hello=1"));
    }

    [Fact]
    public void User()
    {
        Assert.Equal(new[] { "URL_USER(user@)", "URL_DOMAIN(example.com)" }, FindUrls("user@example.com"));
    }

    [Fact]
    public void UserWithAlias()
    {
        Assert.Equal(new[] { "URL_USER(user+alias@)", "URL_DOMAIN(example.com)" }, FindUrls("user+alias@example.com"));
    }

    [Fact]
    public void PortThreeDigits()
    {
        Assert.Equal(new[] { "URL_DOMAIN(google.com)", "URL_PORT(:443)" }, FindUrls("google.com:443"));
    }

    [Fact]
    public void PortFiveDigits()
    {
        Assert.Equal(new[] { "URL_DOMAIN(google.com)", "URL_PORT(:10000)" }, FindUrls("google.com:10000"));
    }

    [Fact]
    public void NonPortSixDigits()
    {
        Assert.Equal(new[] { "URL_DOMAIN(google.com)" }, FindUrls("google.com:100000"));
    }

    [Fact]
    public void IpV4()
    {
        Assert.Equal(new[] { "URL_IP(192.168.0.1)" }, FindUrls("192.168.0.1"));
    }

    [Fact]
    public void NotIpV4()
    {
        Assert.Empty(FindUrls("192.168.0.1.100"));
        Assert.Empty(FindUrls("192.168.0.1.100.1"));
    }

    [Fact]
    public void IpV6Full()
    {
        Assert.Equal(new[] { "URL_IP(2001:0db8:85a3:0000:0000:8a2e:0370:7334)" }, FindUrls("2001:0db8:85a3:0000:0000:8a2e:0370:7334"));
    }

    [Fact]
    public void IpV6Shorthand()
    {
        Assert.Equal(new[] { "URL_IP(::)" }, FindUrls("::"));
        Assert.Equal(new[] { "URL_IP(::1)" }, FindUrls("::1"));
        Assert.Equal(new[] { "URL_IP(2a01:0fb8:3c4d:0015::122f:1a2b)" }, FindUrls("2a01:0fb8:3c4d:0015::122f:1a2b"));
        Assert.Equal(new[] { "URL_IP(2a01:da8:3c4d:15:0:d224:3eee::)" }, FindUrls("2a01:da8:3c4d:15:0:d224:3eee::"));
    }

    [Fact]
    public void NotIpV6()
    {
        Assert.Empty(FindUrls("2a01:0fb8:3c4d:0015::122f:1a2b:1a2b:1a2b"));
        Assert.Empty(FindUrls("2a01:0fb8:3c4d:0015:122f:1a2b:1a2b:1a2b:1a2b"));
    }

    [Fact]
    public void MacAddr()
    {
        Assert.Equal(new[] { "URL_MAC(00:0a:85:9a:63:16)" }, FindUrls("00:0a:85:9a:63:16"));
    }
}
