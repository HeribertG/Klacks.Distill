// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// The Unix check: a path counts as writable when group or others may write it (mode bits), or when the current account may write it
/// now (<c>access(path, W_OK)</c>). Limit, stated plainly: a file the service account OWNS but has made read-only is reported as not
/// writable, although its owner could change the mode; the add-on's install script must therefore make root the owner (the README of
/// the add-on says so). Root may write anything, so Distill must not run as root.
/// </summary>
[UnsupportedOSPlatform("windows")]
public sealed class UnixFileWriteAccessInspector : IFileWriteAccessInspector
{
    private const int WriteOk = 2;
    private const string LibC = "libc";

    public bool IsWritable(string path)
    {
        var mode = File.GetUnixFileMode(path);
        return (mode & (UnixFileMode.GroupWrite | UnixFileMode.OtherWrite)) != 0 || Access(path, WriteOk) == 0;
    }

    [DllImport(LibC, EntryPoint = "access", SetLastError = true, CharSet = CharSet.Ansi)]
    private static extern int Access(string path, int mode);
}
