// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Outcome of a source connection test. Carries only the kind of failure, never a server reply. <see cref="SignInRequired"/> means
/// the stored secret must be renewed: a new Microsoft sign-in, or a new Slack token. <see cref="SignInNotConfigured"/> and
/// <see cref="SignInServiceUnreachable"/> concern Microsoft accounts only: the Microsoft sign-in is not configured, or Microsoft's
/// sign-in service could not be reached. The two Slack kinds: the token lacks a scope of the manifest, or Slack rate-limited the check.
/// The two Telegram kinds: Telegram asked to wait, or could not be reached.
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
    TelegramFloodWait = 11,
    TelegramUnreachable = 12,
}
