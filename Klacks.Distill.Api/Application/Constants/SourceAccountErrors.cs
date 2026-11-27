// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Values a pass writes to <c>LastError</c> of an account that was not read because its credential could not be produced. The
/// owner scripts show a hint for each. An unreadable stored password keeps the earlier value, the type name
/// <c>CryptographicException</c>. For Slack accounts a pass also writes <c>SlackRateLimited</c> and <c>SlackSearchUnavailable</c>
/// (warnings: the next pass tries again), <c>SlackMissingScope</c> and <c>SlackUnavailable</c>.
/// </summary>
public static class SourceAccountErrors
{
    public const string SignInRequired = "SignInRequired";
    public const string SignInNotConfigured = "MicrosoftSignInNotConfigured";
    public const string SignInServiceUnreachable = "MicrosoftSignInUnreachable";
    public const string SlackRateLimited = "SlackRateLimited";
    public const string SlackMissingScope = "SlackMissingScope";
    public const string SlackSearchUnavailable = "SlackSearchUnavailable";
    public const string SlackUnavailable = "SlackUnavailable";
}
