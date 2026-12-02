// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// How the start of a Discourse authorisation ended and, when it started, what the owner needs: the opaque attempt id, the user code
/// to compare in the forum, the activation link Distill built on the stored host, the seconds the attempt lives and the poll interval.
/// Its string form shows the result and the attempt id only, never the code or the link.
/// </summary>
/// <param name="Result">How the start ended</param>
/// <param name="AttemptId">The attempt id when started</param>
/// <param name="UserCode">The user code when started</param>
/// <param name="ActivationUrl">The activation link when started</param>
/// <param name="ExpiresInSeconds">Seconds until the attempt ends</param>
/// <param name="PollIntervalSeconds">Seconds between two polls of the UI</param>
/// <param name="RetryAfterSeconds">Seconds the forum asked to wait when rate limited</param>
public sealed record DiscourseAuthorisationStart(
    StartDiscourseAuthorisationResult Result,
    Guid? AttemptId = null,
    string? UserCode = null,
    string? ActivationUrl = null,
    int ExpiresInSeconds = 0,
    int PollIntervalSeconds = 0,
    int? RetryAfterSeconds = null)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Result)).Append(" = ").Append(Result)
            .Append(", ").Append(nameof(AttemptId)).Append(" = ").Append(AttemptId);
        return true;
    }
}
