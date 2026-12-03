// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// A Misskey authorisation whose token was fetched, protected and proven to read notifications: everything the handler needs to store
/// the account or the renewed token. The token is only ever held protected. Its string form shows the attempt id and the renewed
/// account id only.
/// </summary>
/// <param name="AttemptId">The attempt id</param>
/// <param name="Host">The normalised server host</param>
/// <param name="ServerName">The cleaned server name from the probe; may be empty</param>
/// <param name="ProtectedToken">The access token, protected</param>
/// <param name="Identity">Who the token belongs to, from the check answer</param>
/// <param name="Options">What the owner chose for a new account</param>
/// <param name="RenewAccountId">The account whose token is renewed, or null for a new account</param>
public sealed record MisskeyAuthorisedAttempt(
    Guid AttemptId,
    string Host,
    string ServerName,
    string ProtectedToken,
    MisskeyIdentity Identity,
    MisskeyAuthorisationOptions Options,
    Guid? RenewAccountId)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(AttemptId)).Append(" = ").Append(AttemptId)
            .Append(", ").Append(nameof(RenewAccountId)).Append(" = ").Append(RenewAccountId);
        return true;
    }
}
