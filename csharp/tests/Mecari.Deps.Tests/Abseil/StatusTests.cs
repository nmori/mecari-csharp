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

using Mecari.Deps.Abseil;
using Mecari.Deps.Testing;

namespace Mecari.Deps.Tests.Abseil;

public class StatusTest
{
    [Fact]
    public void ToStringUsesCanonicalCodeName()
    {
        var e = Assert.Throws<StatusException>(void () => throw Status.InvalidArgument("bad"));
        Assert.Equal(StatusCode.InvalidArgument, e.Code);
        Assert.Equal("INVALID_ARGUMENT: bad", e.ToString());
    }

    [Fact]
    public void RetCheckThrowsInternal()
    {
        var e = Assert.Throws<StatusException>(() => Status.RetCheck(1 + 1 == 3));
        Assert.Equal(StatusCode.Internal, e.Code);
    }

    [Fact]
    public void RepoRootIsFound()
    {
        Assert.True(File.Exists(Path.Combine(RepoPaths.Root, "MODULE.bazel")));
    }
}
