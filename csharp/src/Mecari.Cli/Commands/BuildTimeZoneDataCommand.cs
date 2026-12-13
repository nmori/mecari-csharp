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

// C# port of mecari/semiotic/time_zone_data/build_time_zone_data_main.cc
// (logic: Mecari.Semiotic.BuildTimeZoneDataMain).

using Mecari.Semiotic;

namespace Mecari.Cli.Commands;

public static class BuildTimeZoneDataCommand
{
    public static Command Create() => new(
        "build_time_zone_data", "mecari/semiotic/time_zone_data/build_time_zone_data_main.cc",
        "Builds the time zone data (TimeZoneDataBuffer FlatBuffer).",
        (f, ctx) =>
        {
            var timeZones = f.String("time_zones", "", "Paths to files with time zone symbols.");
            var timeZoneProns = f.String("time_zone_prons", "",
                "Paths to files with mappings from time zone symbols to pronunciations.");
            var output = f.String("output", "", "Output path for the TimeZoneDataBuffer.");
            return _ =>
            {
                BuildTimeZoneDataMain.Run(new BuildTimeZoneDataMain.Options
                {
                    TimeZones = timeZones,
                    TimeZoneProns = timeZoneProns,
                    Output = output,
                });
                return 0;
            };
        });
}
