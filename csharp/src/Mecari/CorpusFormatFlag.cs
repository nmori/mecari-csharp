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


// C# port of mecari/corpus_format_flag.h/.cc.

using Mecari.Deps.Abseil;

namespace Mecari;

public enum CorpusFormat
{
    Ltsv,
    Mcorpus,
}

public static class CorpusFormatFlag
{
    public static CorpusFormat CorpusFormatFromFlag(string format)
    {
        if (format == "mcorpus") return CorpusFormat.Mcorpus;
        if (format == "ltsv") return CorpusFormat.Ltsv;
        throw Status.InvalidArgument($"Invalid format: {format}");
    }

    public static CorpusFormat CorpusFormatFromFlags(string flagName, string path, string format)
    {
        if (format == "detect")
        {
            if (path.EndsWith(".mcorpus", StringComparison.Ordinal)) return CorpusFormat.Mcorpus;
            if (path.EndsWith(".ltsv", StringComparison.Ordinal) || path.EndsWith(".ltsv.xz", StringComparison.Ordinal))
            {
                return CorpusFormat.Ltsv;
            }
            throw Status.InvalidArgument(
                $"Failed to infer format from --{flagName}, pass --{flagName}_format explicitly");
        }
        if (format == "mcorpus") return CorpusFormat.Mcorpus;
        if (format == "ltsv") return CorpusFormat.Ltsv;
        throw Status.InvalidArgument($"Invalid --{flagName}_format");
    }

    /// <summary>
    /// C++ <c>GetCorpusFormatFromFlagsOrDie</c>: in C# the error propagates as a
    /// <see cref="StatusException"/> (the CLI reports it and exits).
    /// </summary>
    public static CorpusFormat GetCorpusFormatFromFlagsOrDie(string flagName, string path, string format) =>
        CorpusFormatFromFlags(flagName, path, format);
}
