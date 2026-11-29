// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// The result of checking a helper binary together with the open, read-only handle of a usable one (shared for reading only, so on
/// Windows the file cannot be written, deleted or renamed, nor a folder above it renamed, while the handle is open). The caller keeps
/// it until the process has started and then disposes it.
/// </summary>
/// <param name="check">The verdict of the check</param>
/// <param name="handle">The open file of a usable binary, otherwise null</param>
public sealed class HelperBinaryPin(HelperBinaryCheck check, FileStream? handle) : IDisposable
{
    public HelperBinaryCheck Check { get; } = check;

    public void Dispose() => handle?.Dispose();
}
