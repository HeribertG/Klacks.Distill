// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// Limits of the routes that take a secret in their body (Slack token, mailbox password, LLM provider key).
/// <see cref="MaxBodyBytes"/>: the largest legitimate body (a mailbox: name, host, user name and an 800-character password, every
/// character JSON-escaped as six bytes) stays near 10 KB, so a bigger body is refused with 413 before it is read.
/// <see cref="MaxRetryAfterSeconds"/>: the most a Retry-After handed on to the browser may ask it to wait.
/// </summary>
public static class SecretRequestLimits
{
    public const int MaxBodyBytes = 16 * 1024;
    public const int MaxRetryAfterSeconds = 3600;
}
