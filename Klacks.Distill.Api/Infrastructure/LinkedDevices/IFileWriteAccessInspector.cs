// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Whether Distill's own account, any of its groups, or everyone could change a file or folder (design D8): such a helper binary is
/// refused, because whoever can write it could make Distill run his code.
/// </summary>
public interface IFileWriteAccessInspector
{
    bool IsWritable(string path);
}
