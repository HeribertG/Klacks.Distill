// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// A Discourse authorisation whose key was collected, decrypted, protected and whose owner was identified: everything the handler
/// needs to store the account or the renewed key. The key is only ever held protected. Its string form shows the attempt id and the
/// renewed account id only.
/// </summary>
/// <param name="AttemptId">The attempt id</param>
/// <param name="Host">The normalised forum host</param>
/// <param name="ClientId">The client id the key was requested for</param>
/// <param name="ForumTitle">The cleaned forum title from the probe; may be empty</param>
/// <param name="ProtectedKey">The user API key, protected</param>
/// <param name="Identity">Who the key belongs to</param>
/// <param name="Options">What the owner chose for a new account</param>
/// <param name="RenewAccountId">The account whose key is renewed, or null for a new account</param>
public sealed record DiscourseAuthorisedAttempt(
    Guid AttemptId,
    string Host,
    string ClientId,
    string ForumTitle,
    string ProtectedKey,
    DiscourseIdentity Identity,
    DiscourseAuthorisationOptions Options,
    Guid? RenewAccountId)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(AttemptId)).Append(" = ").Append(AttemptId)
            .Append(", ").Append(nameof(RenewAccountId)).Append(" = ").Append(RenewAccountId);
        return true;
    }
}
