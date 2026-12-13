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

using Mecari.Cli.Commands;
using Mecari.Cli.Flags;

namespace Mecari.Cli.Tests;

public class FlagSetTests
{
    private sealed class TestFlags
    {
        public readonly FlagSet Set = new() { CurrentGroup = "test.cc" };
        public readonly Flag<string> Model;
        public readonly Flag<bool> Normalize;
        public readonly Flag<bool> Verbose;
        public readonly Flag<int> Count;
        public readonly Flag<int> Size;
        public readonly Flag<float> Ratio;
        public readonly Flag<double> R;
        public readonly Flag<PronType> PronType;

        public TestFlags()
        {
            Model = Set.String("model", "", "model file");
            Normalize = Set.Bool("normalize_input", true, "normalize");
            Verbose = Set.Bool("verbose", false, "verbose");
            Count = Set.Int32("count", 13, "count");
            Size = Set.Size("size", 1, "size");
            Ratio = Set.Float("ratio", 0.1f, "ratio");
            R = Set.Double("r", 0.5, "r");
            PronType = CommonFlags.PronTypeFlag(Set);
        }
    }

    [Fact]
    public void Defaults()
    {
        var f = new TestFlags();
        ParseResult r = f.Set.Parse([]);
        Assert.True(r.Ok);
        Assert.Equal("", f.Model.Value);
        Assert.True(f.Normalize.Value);
        Assert.Equal(13, f.Count.Value);
        Assert.Equal(0.1f, f.Ratio.Value);
        Assert.Equal(PronType.Prons, f.PronType.Value);
        Assert.False(f.Model.IsSpecified);
    }

    [Fact]
    public void ValueForms()
    {
        var f = new TestFlags();
        ParseResult r = f.Set.Parse(["--model=a=b.bin", "-count", "42", "--ratio=0.25", "-r=1e-3", "--size", "0x10",
                                     "--pron_type=readings", "pos1", "--", "--count=1"]);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        Assert.Equal("a=b.bin", f.Model.Value);
        Assert.True(f.Model.IsSpecified);
        Assert.Equal(42, f.Count.Value);
        Assert.Equal(0.25f, f.Ratio.Value);
        Assert.Equal(1e-3, f.R.Value);
        Assert.Equal(16, f.Size.Value);
        Assert.Equal(PronType.Readings, f.PronType.Value);
        Assert.Equal(["pos1", "--count=1"], r.Positional);
    }

    [Fact]
    public void EmptyStringValue()
    {
        var f = new TestFlags();
        Assert.True(f.Set.Parse(["--model="]).Ok);
        Assert.Equal("", f.Model.Value);
        Assert.True(f.Model.IsSpecified);
    }

    [Theory]
    [InlineData("--verbose", true)]
    [InlineData("--noverbose", false)]
    [InlineData("--verbose=true", true)]
    [InlineData("--verbose=false", false)]
    [InlineData("--verbose=1", true)]
    [InlineData("--verbose=0", false)]
    [InlineData("--verbose=YES", true)]
    [InlineData("--verbose=n", false)]
    [InlineData("-verbose", true)]
    public void BoolForms(string arg, bool expected)
    {
        var f = new TestFlags();
        Assert.True(f.Set.Parse([arg]).Ok);
        Assert.Equal(expected, f.Verbose.Value);
    }

    [Fact]
    public void BoolDoesNotConsumeNextArgument()
    {
        var f = new TestFlags();
        ParseResult r = f.Set.Parse(["--nonormalize_input", "false"]);
        Assert.True(r.Ok);
        Assert.False(f.Normalize.Value);
        Assert.Equal(["false"], r.Positional);
    }

    [Fact]
    public void Errors()
    {
        var f = new TestFlags();
        ParseResult r = f.Set.Parse(["--unknown=1", "--count=abc", "--nomodel", "--noverbose=true",
                                     "--size=-1", "--pron_type=foo", "--verbose=maybe", "--model"]);
        Assert.Equal(
        [
            "Illegal value 'abc' specified for flag 'count'",
            "Negative form is not valid for the flag 'model'",
            "Negative form with assignment is not valid for the boolean flag 'verbose'",
            "Illegal value '-1' specified for flag 'size'",
            "Illegal value 'foo' specified for flag 'pron_type'; Invalid boundary type",
            "Illegal value 'maybe' specified for flag 'verbose'",
            "Missing the value for the flag 'model'",
            "Unknown command line flag 'unknown'",
        ], r.Errors);
    }

    [Fact]
    public void Undefok()
    {
        var f = new TestFlags();
        ParseResult r = f.Set.Parse(["--foo=1", "--bar", "--undefok=foo,bar"]);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
    }

    [Fact]
    public void Flagfile()
    {
        string dir = CliRunner.TempDir("flagfile");
        string inner = Path.Combine(dir, "inner.flags");
        File.WriteAllText(inner, "--count=7\n");
        string outer = Path.Combine(dir, "outer.flags");
        File.WriteAllText(outer, $"# comment\r\n  --model=m.bin  \r\n\r\n--noverbose\r\n--flagfile={inner}\r\n");
        var f = new TestFlags();
        ParseResult r = f.Set.Parse(["--verbose", $"--flagfile={outer}", "--ratio=0.5"]);
        Assert.True(r.Ok, string.Join("\n", r.Errors));
        Assert.Equal("m.bin", f.Model.Value);
        Assert.False(f.Verbose.Value);
        Assert.Equal(7, f.Count.Value);
        Assert.Equal(0.5f, f.Ratio.Value);

        Assert.Equal(["Can't open flagfile " + Path.Combine(dir, "missing")],
                     new TestFlags().Set.Parse([$"--flagfile={Path.Combine(dir, "missing")}"]).Errors);
    }

    [Fact]
    public void HelpModes()
    {
        Assert.Equal(HelpMode.Short, new TestFlags().Set.Parse(["--help"]).Help);
        Assert.Equal(HelpMode.Full, new TestFlags().Set.Parse(["--helpfull"]).Help);
        Assert.Equal(HelpMode.Version, new TestFlags().Set.Parse(["--version"]).Help);
    }

    [Fact]
    public void HelpOutput()
    {
        var f = new TestFlags();
        f.Set.AddLoggingFlags();
        var sw = new StringWriter();
        f.Set.WriteHelp(sw, "usage", HelpMode.Short);
        string help = sw.ToString();
        Assert.Contains("  Flags from test.cc:", help);
        Assert.Contains("    --model (model file); default: \"\";", help);
        Assert.Contains("    --normalize_input (normalize); default: true;", help);
        Assert.Contains("    --pron_type (Pronunciation type: prons, readings, or tenji); default: prons;", help);
        Assert.Contains("    --ratio (ratio); default: 0.1;", help);
        Assert.DoesNotContain("logtostderr", help);
        // Sorted by name.
        Assert.True(help.IndexOf("--count", StringComparison.Ordinal) < help.IndexOf("--model", StringComparison.Ordinal));

        sw = new StringWriter();
        f.Set.WriteHelp(sw, "usage", HelpMode.Full);
        Assert.Contains("--logtostderr", sw.ToString());
        Assert.Contains("--flagfile", sw.ToString());
    }

    [Fact]
    public void DuplicateDefinitionThrows()
    {
        var set = new FlagSet();
        set.String("a", "", "");
        Assert.Throws<InvalidOperationException>(() => set.Bool("a", false, ""));
    }
}
