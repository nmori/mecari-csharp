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


// C# port of mecari/analyzer_diagnostics.h.

using System.Runtime.CompilerServices;

namespace Mecari;

public sealed class AnalyzerDiagnostics
{
    /// <summary>A section is a list of diagnostic messages logically group together.</summary>
    public sealed class Section
    {
        public string Title { get; set; } = "";

        /// <summary>A diagnostic message with the source location that added it.</summary>
        public sealed class Message
        {
            public string Text { get; set; } = "";

            public string SourceFile { get; init; } = "";

            public int SourceLine { get; init; }
        }

        public List<Message> Messages { get; } = [];

        /// <summary>Adds a message and returns it (its <c>Text</c> may be appended to later).</summary>
        public Message AddMessage(string message = "", [CallerFilePath] string sourceFile = "",
                                  [CallerLineNumber] int sourceLine = 0)
        {
            var m = new Message { Text = message, SourceFile = sourceFile, SourceLine = sourceLine };
            Messages.Add(m);
            return m;
        }
    }

    public List<Section> Sections { get; } = [];
}
