// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.LinkedDevices;

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// An inspector a test sets per path: every path in <see cref="WritablePaths"/> counts as writable, every other one as protected.
/// </summary>
internal sealed class PermissiveFileWriteAccessInspector : IFileWriteAccessInspector
{
    internal HashSet<string> WritablePaths { get; } = new(StringComparer.OrdinalIgnoreCase);

    public bool IsWritable(string path) => WritablePaths.Contains(Path.GetFullPath(path));
}
