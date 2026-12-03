// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer to a started Misskey authorisation: the opaque attempt id, the consent address Distill built on the stored server host
/// (it holds the MiAuth session), the seconds the attempt lives and the seconds between two polls. Its string form shows the attempt
/// id only, never the address.
/// </summary>
/// <param name="AuthorisationId">The attempt id</param>
/// <param name="AuthorizeUrl">The consent address on the server host</param>
/// <param name="ExpiresInSeconds">Seconds until the attempt ends</param>
/// <param name="PollIntervalSeconds">Seconds between two polls of the UI</param>
public sealed record MisskeyAuthorisationStarted(Guid AuthorisationId, string AuthorizeUrl, int ExpiresInSeconds, int PollIntervalSeconds)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(AuthorisationId)).Append(" = ").Append(AuthorisationId);
        return true;
    }
}
