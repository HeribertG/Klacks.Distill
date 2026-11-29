// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Why a helper of a network cannot run: no path or checksum configured, a relative path, no file, a file or folder others can
/// write, a checksum that differs, no <c>hello</c> in time, a <c>hello</c> for another network, or an unsupported contract major.
/// The first three mean "missing", the others "rejected".
/// </summary>
public enum HelperUnavailableReason
{
    NotConfigured = 0,
    PathNotAbsolute = 1,
    FileMissing = 2,
    Writable = 3,
    HashMismatch = 4,
    NoHello = 5,
    WrongNetwork = 6,
    UnsupportedContract = 7,
}
