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


// C# port of the flag handling of
// mecari/semiotic/time_zone_data/build_time_zone_data_main.cc (the build
// logic is `TimeZoneDataBuilder.Build`). The command-line front end is
// `mecari-cli build_time_zone_data`.

using Mecari.Deps.Abseil;

namespace Mecari.Semiotic;

public static class BuildTimeZoneDataMain
{
    /// <summary>
    /// Command-line flags (absl flag names in the comments). Each value is a
    /// comma-separated list of file paths (C++ <c>io::GetFilenames</c>).
    /// </summary>
    public sealed record Options
    {
        /// <summary><c>--time_zones</c>: Paths to files with time zone symbols.</summary>
        public string TimeZones { get; init; } = "";

        /// <summary><c>--time_zone_prons</c>: Paths to files with mappings from time zone symbols to pronunciations.</summary>
        public string TimeZoneProns { get; init; } = "";

        /// <summary><c>--output</c>: Output path for the TimeZoneDataBuffer.</summary>
        public string Output { get; init; } = "";
    }

    private static List<ReadOnlyMemory<byte>> LoadFiles(string pathsPatterns) =>
        [.. Io.GetFilenames(pathsPatterns).Select(path => (ReadOnlyMemory<byte>)Filesystem.GetBinaryContents(path))];

    /// <summary>Builds the <c>TimeZoneDataBuffer</c> from the files named by the flags.</summary>
    public static byte[] Build(Options options) =>
        TimeZoneDataBuilder.Build(LoadFiles(options.TimeZones), LoadFiles(options.TimeZoneProns));

    /// <summary>C++ <c>Run()</c>. Throws <see cref="StatusException"/>.</summary>
    public static void Run(Options options)
    {
        if (options.Output.Length == 0) throw Status.InvalidArgument("--output_path is required");
        Filesystem.SetContents(options.Output, Build(options));
    }
}
