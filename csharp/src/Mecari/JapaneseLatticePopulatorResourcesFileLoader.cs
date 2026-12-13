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

// C# port of mecari/japanese_lattice_populator_resources_file_loader.h/.cc.

namespace Mecari;

public static class JapaneseLatticePopulatorResourcesFileLoader
{
    // Loads the populator resources from a model file (`.xz` files are
    // decompressed). Throws `StatusException` on errors.
    public static OwnedJapaneseLatticePopulatorResources LoadJapaneseLatticePopulatorResourcesFromModelFile(
        string filename)
    {
        byte[] buf = Filesystem.GetBinaryContents(filename);
        if (filename.EndsWith(".xz", StringComparison.Ordinal))
        {
            buf = Xz.XzDecompress(buf);
        }

        return JapaneseLatticePopulatorResourcesLoader.LoadJapaneseLatticePopulatorResourcesFromModelData(buf);
    }
}
