// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Replaces the access token of a Mastodon account after checking that it belongs to the same account on the stored instance. Its
/// string form shows the account id only, never the token.
/// </summary>
/// <param name="AccountId">Id of the Mastodon account</param>
/// <param name="AccessToken">The new token as pasted; a secret, never logged or returned</param>
public sealed record RenewMastodonTokenCommand(Guid AccountId, string AccessToken) : IRequest<RenewMastodonTokenOutcome>
{
    private const string Assignment = " = ";

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(AccountId)).Append(Assignment).Append(AccountId);
        return true;
    }
}
