// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.LinkedDevices;

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// An inspector a test sets per path: every path in <see cref="WritablePaths"/> counts as writable and every folder in
/// <see cref="ReplaceablePaths"/> as replaceable, every other one as protected. <see cref="Checks"/> counts the questions asked.
/// </summary>
internal sealed class PermissiveFileWriteAccessInspector : IFileWriteAccessInspector
{
    private int _checks;

    internal HashSet<string> WritablePaths { get; } = new(StringComparer.OrdinalIgnoreCase);

    internal HashSet<string> ReplaceablePaths { get; } = new(StringComparer.OrdinalIgnoreCase);

    internal int Checks => Volatile.Read(ref _checks);

    public bool IsWritable(string path)
    {
        Interlocked.Increment(ref _checks);
        return WritablePaths.Contains(Path.GetFullPath(path));
    }

    public bool IsReplaceable(string folder)
    {
        Interlocked.Increment(ref _checks);
        return ReplaceablePaths.Contains(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)));
    }
}
