// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Result of the first-start setup. The string form never prints the session id.
/// </summary>
/// <param name="Result">Created, or refused because an owner exists or the setup code is wrong or blocked</param>
/// <param name="SessionToken">The id of the first session for the cookie, only when created (null in the rare case that the owner was
/// removed again before the session could be opened; the owner then signs in)</param>
/// <param name="RetryAfter">How long the setup code stays blocked; only for <see cref="SetupOwnerResult.SetupCodeBlocked"/></param>
/// <param name="RecoveryCodes">The first recovery codes in clear, only for a setup of the internet mode (shown once)</param>
public sealed record SetupOwnerOutcome(
    SetupOwnerResult Result, string? SessionToken, TimeSpan? RetryAfter = null, IReadOnlyList<string>? RecoveryCodes = null)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Result)).Append(" = ").Append(Result).Append(", ");
        builder.Append(nameof(RetryAfter)).Append(" = ").Append(RetryAfter);
        return true;
    }
}
