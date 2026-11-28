// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Exceptions;

/// <summary>
/// A Telegram call that can authorize a new session timed out and had still not settled after the settle wait: it may authorize the
/// session after any log-out sent now, so a log-out can never be counted as confirmed. Fixed message, nothing of the call.
/// </summary>
public sealed class TelegramCallUnsettledException() : OperationCanceledException(UnsettledMessage)
{
    private const string UnsettledMessage = "A Telegram call that can sign in did not settle in time";
}
