// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// Who a Mastodon access token belongs to, from the account check of the instance. Every member is cleaned; the id passed
/// <see cref="Services.MastodonId"/>. Its string form shows the account id only, never the account name or the display name.
/// </summary>
/// <param name="AccountId">The owner's own account id on that instance</param>
/// <param name="Acct">The owner's account name as the instance gives it: <c>user</c> for a local account</param>
/// <param name="DisplayName">The owner's display name; may be empty</param>
public sealed record MastodonIdentity(string AccountId, string Acct, string DisplayName)
{
    private const string Assignment = " = ";

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(AccountId)).Append(Assignment).Append(AccountId);
        return true;
    }
}
