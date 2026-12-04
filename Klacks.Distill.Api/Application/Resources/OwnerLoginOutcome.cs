// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Result of an owner sign-in. The string form never prints the session id.
/// </summary>
/// <param name="Result">Signed in, wrong password, locked or setup required</param>
/// <param name="SessionToken">The id of the new session for the cookie, only when signed in</param>
/// <param name="RetryAfter">Remaining lock time, only when locked</param>
public sealed record OwnerLoginOutcome(OwnerLoginResult Result, string? SessionToken, TimeSpan? RetryAfter)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Result)).Append(" = ").Append(Result).Append(", ");
        builder.Append(nameof(RetryAfter)).Append(" = ").Append(RetryAfter);
        return true;
    }
}
