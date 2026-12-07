// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Why the guide shows a kind as "not available here": its helper is not installed (no path or checksum, a relative path, no file) or
/// it is installed but refused (writable, checksum differs, no hello, wrong network, unsupported contract). Not stored.
/// </summary>
public enum ChannelUnavailableReason
{
    HelperMissing,
    HelperRejected,
}
