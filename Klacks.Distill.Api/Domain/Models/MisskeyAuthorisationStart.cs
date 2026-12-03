// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// How the start of a Misskey authorisation ended and, when it started, what the owner needs: the opaque attempt id, the consent
/// address Distill built from the stored host, a fresh session and fixed values, the seconds the attempt lives and the poll interval.
/// The consent address holds the session, which is a capability until the token was fetched; its string form therefore shows the
/// result and the attempt id only.
/// </summary>
/// <param name="Result">How the start ended</param>
/// <param name="AttemptId">The attempt id when started</param>
/// <param name="AuthorizeUrl">The consent address when started</param>
/// <param name="ExpiresInSeconds">Seconds until the attempt ends</param>
/// <param name="PollIntervalSeconds">Seconds between two polls of the UI</param>
/// <param name="RetryAfterSeconds">Seconds the server asked to wait when rate limited</param>
public sealed record MisskeyAuthorisationStart(
    StartMisskeyAuthorisationResult Result,
    Guid? AttemptId = null,
    string? AuthorizeUrl = null,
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
