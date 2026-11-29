// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Whether Distill's own account, any of its groups, or everyone could change a file or folder (design D8): such a helper binary is
/// refused, because whoever can write it could make Distill run his code. <see cref="IsWritable"/> is asked for the binary and the
/// folder that holds it; <see cref="IsReplaceable"/> for every folder above it (and above every link on the way), where only the
/// rights count that let someone rename, delete or re-permission an existing entry and put another one in its place.
/// </summary>
public interface IFileWriteAccessInspector
{
    bool IsWritable(string path);

    bool IsReplaceable(string folder);
}
