// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Outcome of a mailbox connection test. Carries only the kind of failure, never a server reply.
/// </summary>
public enum SourceConnectionTestKind
{
    Connected = 0,
    AuthenticationFailed = 1,
    ServerUnreachable = 2,
    TlsFailed = 3,
    FolderNotFound = 4,
    Failed = 5,
}
