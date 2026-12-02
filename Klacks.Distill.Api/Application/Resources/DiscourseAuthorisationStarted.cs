// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer to a started Discourse authorisation: the opaque attempt id, the user code the owner compares in the forum, the
/// activation link Distill built on the stored forum host, the seconds the attempt lives and the seconds between two polls. Its string
/// form shows the attempt id only, never the code or the link.
/// </summary>
/// <param name="AuthorisationId">The attempt id</param>
/// <param name="UserCode">The user code</param>
/// <param name="ActivationUrl">The activation link on the forum host</param>
/// <param name="ExpiresInSeconds">Seconds until the attempt ends</param>
/// <param name="PollIntervalSeconds">Seconds between two polls of the UI</param>
public sealed record DiscourseAuthorisationStarted(
    Guid AuthorisationId, string UserCode, string ActivationUrl, int ExpiresInSeconds, int PollIntervalSeconds)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(AuthorisationId)).Append(" = ").Append(AuthorisationId);
        return true;
    }
}
