// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.LinkedDevices;

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// Says "protected" for the fake helper executable and its build folder only (both are writable by the test user, like every build
/// output) and asks the real inspector for every other path (decision P11). Used where a test runs the real executable through the
/// real verifier.
/// </summary>
/// <param name="real">The inspector of the current platform</param>
internal sealed class TestBuildOutputWriteAccessInspector(IFileWriteAccessInspector real) : IFileWriteAccessInspector
{
    public bool IsWritable(string path)
    {
        var full = Path.GetFullPath(path);
        var executable = Path.GetFullPath(FakeHelperExecutable.Path);
        return !string.Equals(full, executable, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(full, Path.GetDirectoryName(executable), StringComparison.OrdinalIgnoreCase)
            && real.IsWritable(path);
    }
}
