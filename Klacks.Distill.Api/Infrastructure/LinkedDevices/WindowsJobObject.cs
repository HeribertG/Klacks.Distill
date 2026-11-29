// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// A Windows Job Object with kill-on-close (design D6): a process assigned to it ends when the job's last handle closes, which
/// happens when Distill disposes it or when Distill itself ends for any reason. Assignment happens right after the start (decision
/// P10); a child the helper started before that would escape, and the contract forbids helpers to start children.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsJobObject : IDisposable
{
    private readonly SafeJobHandle _handle;

    internal WindowsJobObject()
    {
        _handle = WindowsJobObjectNative.CreateJobObjectW(IntPtr.Zero, null);
        if (_handle.IsInvalid)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        var information = new JobObjectExtendedLimitInformation
        {
            BasicLimitInformation = new JobObjectBasicLimitInformation { LimitFlags = WindowsJobObjectNative.KillOnJobClose },
        };
        if (!WindowsJobObjectNative.SetInformationJobObject(
                _handle, WindowsJobObjectNative.ExtendedLimitInformationClass, ref information,
                (uint)Marshal.SizeOf<JobObjectExtendedLimitInformation>()))
        {
            var error = Marshal.GetLastWin32Error();
            _handle.Dispose();
            throw new Win32Exception(error);
        }
    }

    internal void Assign(Process process)
    {
        if (!WindowsJobObjectNative.AssignProcessToJobObject(_handle, process.Handle))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    public void Dispose() => _handle.Dispose();
}
