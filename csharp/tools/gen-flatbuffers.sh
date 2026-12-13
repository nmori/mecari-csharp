#!/usr/bin/env bash
# Regenerates the C# FlatBuffers accessors from the .fbs schemas.
# Requires flatc 25.2.10 (matching the Google.FlatBuffers NuGet runtime):
#   FLATC=/path/to/flatc tools/gen-flatbuffers.sh
set -euo pipefail
cd "$(dirname "$0")/.."
FLATC="${FLATC:-.ref/tools/flatc.exe}"
REPO="$(cd ../origin && pwd)"  # upstream Mecari sources (git submodule)
gen() {  # <out_dir> <schema files...>
  local out="$1"; shift
  rm -rf "$out"; mkdir -p "$out"
  "$FLATC" --csharp --gen-object-api --gen-onefile --cs-global-alias \
    -I "$REPO" -I schemas -o "$out" "$@"
}
gen src/Subako.Nlp/Generated/Fbs $(find schemas/subako_nlp -name '*.fbs' | sort)
gen src/Mecari/Generated/Fbs $(cd "$REPO" && find mecari -name '*.fbs' | sort | sed "s#^#$REPO/#")
