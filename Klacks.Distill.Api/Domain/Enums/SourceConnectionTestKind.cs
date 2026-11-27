// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Outcome of a mailbox connection test. Carries only the kind of failure, never a server reply. The last three concern Microsoft
/// accounts: a new sign-in is needed, the Microsoft sign-in is not configured, or Microsoft's sign-in service could not be reached.
/// The two Slack kinds: the token lacks a scope of the manifest, or Slack rate-limited the check.
/// </summary>
public enum SourceConnectionTestKind
{
    Connected = 0,
    AuthenticationFailed = 1,
    ServerUnreachable = 2,
    TlsFailed = 3,
    FolderNotFound = 4,
    Failed = 5,
    SignInRequired = 6,
    SignInNotConfigured = 7,
    SignInServiceUnreachable = 8,
    SlackMissingScope = 9,
    SlackRateLimited = 10,
}
