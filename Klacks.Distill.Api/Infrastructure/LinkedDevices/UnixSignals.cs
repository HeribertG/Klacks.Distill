// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// SIGTERM to a helper's process group (the helper made itself the group leader with <c>setpgid(0, 0)</c>, contract section 1), and
/// to the process alone when no such group exists. libc's <c>kill</c>.
/// </summary>
[UnsupportedOSPlatform("windows")]
internal static class UnixSignals
{
    private const int SigTerm = 15;
    private const string LibC = "libc";

    internal static void Terminate(int processId)
    {
        if (Kill(-processId, SigTerm) != 0)
        {
            Kill(processId, SigTerm);
        }
    }

    [DllImport(LibC, EntryPoint = "kill", SetLastError = true)]
    private static extern int Kill(int processId, int signal);
}
