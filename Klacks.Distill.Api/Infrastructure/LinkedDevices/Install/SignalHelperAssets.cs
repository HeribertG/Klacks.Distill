// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;

/// <summary>
/// Which release asset of the Signal helper fits a machine: Linux or Windows on x64 or Arm64; null for every other system or
/// architecture (macOS has no Signal helper build).
/// </summary>
public static class SignalHelperAssets
{
    /// <summary>
    /// The asset of the machine Distill runs on.
    /// </summary>
    public static string? ForCurrentMachine() =>
        For(OperatingSystem.IsWindows(), OperatingSystem.IsLinux(), RuntimeInformation.OSArchitecture);

    /// <param name="windows">True on Windows</param>
    /// <param name="linux">True on Linux</param>
    /// <param name="architecture">The architecture of the operating system</param>
    public static string? For(bool windows, bool linux, Architecture architecture) =>
        (windows, linux, architecture) switch
        {
            (true, _, Architecture.X64) => SignalHelperInstallDefaults.WindowsAmd64Asset,
            (true, _, Architecture.Arm64) => SignalHelperInstallDefaults.WindowsArm64Asset,
            (_, true, Architecture.X64) => SignalHelperInstallDefaults.LinuxAmd64Asset,
            (_, true, Architecture.Arm64) => SignalHelperInstallDefaults.LinuxArm64Asset,
            _ => null,
        };
}
