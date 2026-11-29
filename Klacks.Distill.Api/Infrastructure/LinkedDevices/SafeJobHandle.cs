// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Win32.SafeHandles;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// The handle of a Windows Job Object; releasing it closes the job, which (with kill-on-close) ends every process in it.
/// </summary>
internal sealed class SafeJobHandle() : SafeHandleZeroOrMinusOneIsInvalid(ownsHandle: true)
{
    protected override bool ReleaseHandle() => WindowsJobObjectNative.CloseHandle(handle);
}
