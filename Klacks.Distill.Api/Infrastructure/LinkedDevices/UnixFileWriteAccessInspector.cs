// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// The Unix check: a path counts as writable when group or others may write it (mode bits), or when the current account may write it
/// now (<c>access(path, W_OK)</c>). Limit, stated plainly: a file the service account OWNS but has made read-only is reported as not
/// writable, although its owner could change the mode; the add-on's install script must therefore make root the owner (the README of
/// the add-on says so). Root may write anything, so Distill must not run as root. A folder above the helper counts as replaceable
/// unless it is owned by root or by the current account and neither group nor others may write it (the rule of sshd's StrictModes);
/// its owner is read with <c>statx</c> (Linux 4.11 and glibc 2.28 or later); when that call is missing or fails the folder counts as
/// replaceable, so the helper is refused rather than trusted.
/// </summary>
[UnsupportedOSPlatform("windows")]
public sealed class UnixFileWriteAccessInspector : IFileWriteAccessInspector
{
    private const int WriteOk = 2;
    private const string LibC = "libc";
    private const int AtCurrentWorkingDirectory = -100;
    private const int AtSymlinkNoFollow = 0x100;
    private const uint StatxUid = 0x8;
    private const int StatxBufferBytes = 256;
    private const int StatxMaskOffset = 0;
    private const int StatxUidOffset = 20;
    private const uint RootUid = 0;

    public bool IsWritable(string path)
    {
        var mode = File.GetUnixFileMode(path);
        return (mode & (UnixFileMode.GroupWrite | UnixFileMode.OtherWrite)) != 0 || Access(path, WriteOk) == 0;
    }

    public bool IsReplaceable(string folder)
    {
        if ((File.GetUnixFileMode(folder) & (UnixFileMode.GroupWrite | UnixFileMode.OtherWrite)) != 0)
        {
            return true;
        }

        var buffer = new byte[StatxBufferBytes];
        try
        {
            if (Statx(AtCurrentWorkingDirectory, folder, AtSymlinkNoFollow, StatxUid, buffer) != 0
                || (BitConverter.ToUInt32(buffer, StatxMaskOffset) & StatxUid) == 0)
            {
                return true;
            }

            var owner = BitConverter.ToUInt32(buffer, StatxUidOffset);
            return owner != RootUid && owner != GetEffectiveUserId();
        }
        catch (EntryPointNotFoundException)
        {
            return true;
        }
    }

    [DllImport(LibC, EntryPoint = "access", SetLastError = true, CharSet = CharSet.Ansi)]
    private static extern int Access(string path, int mode);

    [DllImport(LibC, EntryPoint = "statx", SetLastError = true, CharSet = CharSet.Ansi)]
    private static extern int Statx(int directoryFd, string path, int flags, uint mask, byte[] buffer);

    [DllImport(LibC, EntryPoint = "geteuid")]
    private static extern uint GetEffectiveUserId();
}
