// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// The four kernel32 functions of a Job Object (documented Win32 API: CreateJobObjectW, SetInformationJobObject with
/// JobObjectExtendedLimitInformation, AssignProcessToJobObject, CloseHandle).
/// </summary>
internal static class WindowsJobObjectNative
{
    internal const int ExtendedLimitInformationClass = 9;
    internal const uint KillOnJobClose = 0x2000;

    private const string Kernel32 = "kernel32.dll";

    [DllImport(Kernel32, SetLastError = true, CharSet = CharSet.Unicode)]
    internal static extern SafeJobHandle CreateJobObjectW(IntPtr attributes, string? name);

    [DllImport(Kernel32, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetInformationJobObject(
        SafeJobHandle job, int informationClass, ref JobObjectExtendedLimitInformation information, uint length);

    [DllImport(Kernel32, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool AssignProcessToJobObject(SafeJobHandle job, IntPtr process);

    [DllImport(Kernel32, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool CloseHandle(IntPtr handle);
}
